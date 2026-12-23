using System;
using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Contracts;
using UI.TacMap;
using UI.TacRadar;
using UnityEngine;
using UnityEngine.Localization;
using Object = UnityEngine.Object;

namespace MercHavoc.Plugin.Contracts;

/// <summary>The look of a mark that differs from its objective's.</summary>
/// <param name="task">What the player does there.</param>
/// <param name="required">False for a bonus.</param>
/// <param name="line">Its line in the tac map's list, shown once <see cref="MarkerTarget.List" /> is called; null for none.</param>
internal sealed class MarkLook(ObjectiveTask task, bool required, string? line = null)
{
    public ObjectiveTask Task { get; } = task;
    public bool Required { get; } = required;
    public string? Line { get; } = line;
}

/// <summary>
///     How objectives are marked: on the tac map, the radar and in the field the shape and the colour show the task
///     (<see cref="ObjectiveTask" />), and a bonus has the same mark, dimmer. The game's <c>ObjectiveTacMapMarker</c> makes an
///     objective's marks from its <c>ObjectiveTypeData</c>, one per target, so that carries the look (<see cref="Dress" />); a
///     <see cref="MarkerTarget" /> can have one of its own, put on once the game has made the marks (<see cref="Follow" />).
/// </summary>
[Feature(ContractObjectives.FeatureName)]
[RequiresMember(typeof(ObjectiveTacMapMarker), nameof(ObjectiveTacMapMarker._HudIndicatorPrefab))]
[RequiresMember(typeof(ObjectiveTacMapMarker), nameof(ObjectiveTacMapMarker._markers))]
[RequiresMember(typeof(ObjectiveTacMapMarker), nameof(ObjectiveTacMapMarker._radarMarkers))]
[RequiresMember(typeof(ObjectiveTacMapMarker), nameof(ObjectiveTacMapMarker._indicators))]
internal static class ObjectiveMarks
{
    // What a bonus keeps: of its colour on the tac map and the radar, of its opacity in the field.
    private const float Dim = 0.6f;
    private const float FieldDim = 0.4f;

    // In canvas units; 2 pixels a cell at 1440p.
    private const float RadarSize = 10.5f;

    // The name of the game's strike target.
    private const string StrikeSprite = "StrikeIndicator";

    private static readonly Dictionary<(ObjectiveTask Task, bool Required), TacRadarMarkerData> Radars = new();
    private static Sprite? _strike;

    /// <summary>The colour of the marks of <paramref name="task" /> on the tac map and the radar.</summary>
    public static Color Color(ObjectiveTask task, bool required)
    {
        Color color = task switch
        {
            ObjectiveTask.Defend => new Color32(14, 120, 184, 255),
            ObjectiveTask.Attack => new Color32(226, 58, 40, 255),
            ObjectiveTask.Move => new Color32(20, 166, 122, 255),
            _ => new Color32(232, 192, 40, 255)
        };
        return required ? color : new Color(color.r * Dim, color.g * Dim, color.b * Dim);
    }

    // The mark's material adds a multiple of the colour to the ground, so a bright one turns white. The red is the game's.
    private static Color FieldColor(ObjectiveTask task, bool required)
    {
        Color color = task switch
        {
            ObjectiveTask.Defend => new Color32(0, 32, 90, 255),
            ObjectiveTask.Attack => new Color32(255, 0, 0, 255),
            ObjectiveTask.Move => new Color32(0, 75, 25, 255),
            _ => new Color32(110, 75, 0, 255)
        };
        color.a = required ? 1f : FieldDim;
        return color;
    }

    /// <summary>
    ///     Gives <paramref name="type" />, a copy of one of the game's, the marks of <paramref name="task" />. In the field the
    ///     mark of an attack stays the type's own strike target. Without a task it only has its line in the tac map's list,
    ///     with nothing before it.
    /// </summary>
    public static void Dress(ObjectiveTypeData type, ObjectiveTask? task, bool required)
    {
        if (task is not { } what)
        {
            type.Texture = null;
            type.Color = UnityEngine.Color.clear;
            type.RadarMarkerData = null;
            return;
        }

        type.Texture = MarkPictures.Map(what);
        type.Color = Color(what, required);
        type.RadarMarkerData = Radar(what, required);
        type.IndicatorColor = FieldColor(what, required);
        if (what != ObjectiveTask.Attack)
            type.IndicatorSprite = MarkPictures.Field(what);
    }

    /// <summary>The radar marker of <paramref name="task" />; a required one stays at the radar's edge while out of its range.</summary>
    public static TacRadarMarkerData Radar(ObjectiveTask task, bool required)
    {
        if (Radars.TryGetValue((task, required), out var data))
            return data;
        data = ScriptableObject.CreateInstance<TacRadarMarkerData>();
        data.name = $"Mark {task}{(required ? "" : " bonus")}";
        data.hideFlags = HideFlags.HideAndDontSave;
        data.MarkerSprite = MarkPictures.Radar(task);
        data.MarkerColor = Color(task, required);
        data.AlwaysDisplay = required;
        data.Size = RadarSize;
        return Radars[(task, required)] = data;
    }

    /// <summary>A field mark of <paramref name="task" /> on <paramref name="parent" />, or null without one of the game's in the scene.</summary>
    public static GameObject? Field(Transform parent, ObjectiveTask task, bool required)
    {
        var prefab = IndicatorPrefab();
        if (prefab == null)
            return null;
        var mark = Object.Instantiate(prefab, parent);
        Dress(mark, task, required);
        return mark;
    }

    /// <summary>The prefab of the field marks of the loaded scene's objectives.</summary>
    public static GameObject? IndicatorPrefab() =>
        Object.FindObjectsByType<ObjectiveTacMapMarker>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Select(m => m._HudIndicatorPrefab)
            .FirstOrDefault(p => p != null);

    /// <summary>
    ///     Has the targets of <paramref name="objective" /> with a look of their own (<see cref="MarkerTarget.Look" />) marked so
    ///     when the objective is activated. Its <c>ObjectiveTacMapMarker</c> must be awake, so its marks are made first.
    /// </summary>
    public static void Follow(MissionObjective objective) => objective.OnEnableObjective.AddListener(() => DressTargets(objective));

    private static void DressTargets(MissionObjective objective)
    {
        try
        {
            var marks = objective.GetComponent<ObjectiveTacMapMarker>();
            if (marks == null)
                return;
            foreach (var target in objective.Targets.OfType<MarkerTarget>())
                if (target.Look is { } look)
                    Dress(marks, target, look);
        }
        catch (Exception e)
        {
            MercHavocPlugin.Log.Error($"Objective '{objective.MissionObjectiveData.name}': its further marks look like its own", e);
        }
    }

    private static void Dress(ObjectiveTacMapMarker marks, MarkerTarget target, MarkLook look)
    {
        if (marks._markers.TryGetValue(target, out var map))
        {
            map.MarkerTexture = MarkPictures.Map(look.Task);
            map.MarkerColor = Color(look.Task, look.Required);
            map.LocalizedName = new LocalizedString();
            map.MarkerName = look.Line ?? "";
            map.Type = TacMapMarker.MarkerType.Other;
            target.Map = map;
        }

        if (marks._radarMarkers.TryGetValue(target, out var radar))
            radar.MarkerData = Radar(look.Task, look.Required);
        if (marks._indicators.TryGetValue(target, out var field) && field != null)
            Dress(field, look.Task, look.Required);
    }

    private static void Dress(GameObject field, ObjectiveTask task, bool required)
    {
        var renderer = field.GetComponent<SpriteRenderer>();
        if (renderer == null)
            return;
        renderer.sprite = task == ObjectiveTask.Attack ? Strike() : MarkPictures.Field(task);
        renderer.color = FieldColor(task, required);
    }

    private static Sprite? Strike()
    {
        if (_strike == null)
            _strike = Resources.FindObjectsOfTypeAll<ObjectiveTypeData>().Select(t => t.IndicatorSprite).FirstOrDefault(s => s != null && s.name == StrikeSprite);
        return _strike;
    }
}
