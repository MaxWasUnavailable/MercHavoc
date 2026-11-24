using System.Collections.Generic;
using System.Linq;
using MercHavoc.Common.Requirements;
using MercHavoc.Core.Comms;
using UI.Dialogue;
using UnityEngine;
using UnityEngine.Localization;

namespace MercHavoc.Plugin.Comms;

/// <summary>
///     Shows comms lines in the game's comms box: a runtime <see cref="DialogueData" /> with a
///     <see cref="DialogueSpeakerData" /> per message goes to the scene's <see cref="DialogueManager" />, which types it and
///     takes the skip key as for a line of the game's. A speaker's portrait is its plain colour under a transparent sprite.
///     <c>LocalizedMessage</c> is an empty string reference, which the box reads before it takes the message's own text.
/// </summary>
[Feature(MissionComms.FeatureName)]
[RequiresMember(typeof(DialogueManager), nameof(DialogueManager._dialogueBox))]
[RequiresMember(typeof(DialogueManager), nameof(DialogueManager.PlayDialogue))]
[RequiresMember(typeof(DialogueBoxHandler), nameof(DialogueBoxHandler._dialogueObject))]
[RequiresMember(typeof(DialogueBoxHandler), nameof(DialogueBoxHandler.IsPlaying))]
[RequiresMember(typeof(DialogueBoxHandler), nameof(DialogueBoxHandler.NextLine))]
[RequiresMember(typeof(DialogueSpeakerData), nameof(DialogueSpeakerData.ThemeColor))]
internal static class CommsBox
{
    private static readonly List<DialogueSpeakerData> Speakers = [];
    private static DialogueManager? _manager;
    private static DialogueData? _line;
    private static Sprite? _portrait;

    /// <summary>True while the scene has a box.</summary>
    public static bool IsPresent => Box() != null;

    /// <summary>True while a line is in the box.</summary>
    public static bool IsBusy => Box() is { } box && box.IsPlaying;

    /// <summary>Puts <paramref name="line" /> in the box, which must be free; false without a box in the scene.</summary>
    public static bool Say(CommsSpoken line)
    {
        if (Box() == null)
            return false;
        if (_line == null)
        {
            _line = Create<DialogueData>();
            _line.QBehaviour = DialogueData.QueueBehaviour.None;
        }

        _line.DialogueMessages = line.Messages.Select((message, i) => new DialogueData.DialogueMessage
        {
            SpeakerData = Speaker(i, message), LocalizedMessage = new LocalizedString(), Message = message.Text
        }).ToList();
        _manager!.PlayDialogue(_line);
        return true;
    }

    /// <summary>Takes the line in the box, if there is one, off the screen.</summary>
    public static void Stop()
    {
        if (Box() is not { IsPlaying: true } box)
            return;
        box.StopAllCoroutines();
        box.CancelInvoke(nameof(DialogueBoxHandler.NextLine));
        box.IsPlaying = false;
        if (box._dialogueObject != null)
            box._dialogueObject.SetActive(false);
    }

    private static DialogueBoxHandler? Box()
    {
        if (_manager == null)
            _manager = Object.FindAnyObjectByType<DialogueManager>();
        if (_manager == null)
            return null;
        var box = _manager._dialogueBox;
        return box == null || !box.isActiveAndEnabled ? null : box;
    }

    private static DialogueSpeakerData Speaker(int index, SpokenMessage message)
    {
        if (index == Speakers.Count)
        {
            var created = Create<DialogueSpeakerData>();
            created.LocalizedName = new LocalizedString();
            created.Sprite = Portrait();
            Speakers.Add(created);
        }

        var speaker = Speakers[index];
        speaker.Name = message.Name;
        speaker.ThemeColor = ColorUtility.TryParseHtmlString(message.Color, out var color) ? color : Color.black;
        return speaker;
    }

    private static T Create<T>() where T : ScriptableObject
    {
        var created = ScriptableObject.CreateInstance<T>();
        created.name = "MercHavoc comms";
        created.hideFlags = HideFlags.HideAndDontSave;
        return created;
    }

    private static Sprite Portrait()
    {
        if (_portrait != null)
            return _portrait;
        var texture = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
        texture.SetPixel(0, 0, Color.clear);
        texture.Apply();
        _portrait = Sprite.Create(texture, new Rect(0f, 0f, 1f, 1f), new Vector2(0.5f, 0.5f));
        _portrait.hideFlags = HideFlags.HideAndDontSave;
        return _portrait;
    }
}
