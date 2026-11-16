using System;
using System.Collections;
using MercHavoc.Core.Squads;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     One unit's drop, run in the unit's scene: once called, a copy of the game's pod strike comes down on the unit's
///     spot as a support strike does (target indicator, falling shell, impact, pod), with the pod scaled to the unit
///     and emptied of its turret or drone; once the pod has opened, the unit is revealed and released.
/// </summary>
internal sealed class PodDrop : MonoBehaviour
{
    private PodCargo _cargo = null!;
    private PodStrike _pods = null!;
    private Action _onOut = null!;
    private ILogger _logger = null!;
    private Vector2 _spot;
    private float _callIn;
    private float _inPod;
    private GameObject? _templates;
    private GameObject? _strike;
    private bool _out;

    /// <summary>
    ///     Starts the drop of <paramref name="unit" />, hidden as <paramref name="cargo" />: its pod is called in
    ///     <paramref name="callIn" /> seconds and opens <paramref name="inPod" /> seconds later, when
    ///     <paramref name="onOut" /> runs.
    /// </summary>
    public static void Begin(GameObject unit, PodCargo cargo, PodStrike pods, float callIn, float inPod, Action onOut, ILogger logger)
    {
        var host = new GameObject("MercHavoc drop pod");
        SceneManager.MoveGameObjectToScene(host, unit.scene);
        var drop = host.AddComponent<PodDrop>();
        drop._cargo = cargo;
        drop._pods = pods;
        drop._onOut = onOut;
        drop._logger = logger;
        drop._spot = unit.GetComponentInChildren<Rigidbody2D>() is { } body && body != null ? body.position : (Vector2)unit.transform.position;
        drop._callIn = callIn;
        drop._inPod = inPod;
        drop.StartCoroutine(drop.Run());
    }

    private void LateUpdate()
    {
        if (!_out)
            _cargo.Hold();
    }

    private IEnumerator Run()
    {
        yield return new WaitForSeconds(_callIn);
        Call();
        yield return new WaitForSeconds(_inPod);
        Out();
    }

    // Copies the strike and its pod under an inactive holder, so nothing of them runs until the strike is released:
    // the strike instantiates the pod from the copy, which comes out active as the copy is active below the holder.
    private void Call()
    {
        try
        {
            _templates = new GameObject("MercHavoc drop pod templates");
            _templates.SetActive(false);
            _templates.transform.SetParent(transform, false);

            var scale = DropPlan.PodScale(_cargo.Size, _pods.PodSize());
            var pod = Instantiate(_pods.Pod.gameObject, _templates.transform);
            pod.transform.localScale = Vector3.Scale(pod.transform.localScale, new Vector3(scale, scale, 1f));
            var handler = pod.GetComponent<DropPodHandler>();
            if (handler._content != null)
                DestroyImmediate(handler._content);
            handler._content = null;
            // The pod checks its spot for colliders before it opens; the hidden unit stands there.
            handler._collisionLayers = 0;

            _strike = Instantiate(_pods.Strike.gameObject, _templates.transform);
            _strike.transform.position = _spot;
            var strike = _strike.GetComponent<StrikeHandler>();
            strike._strikePrefabs = [pod];
            strike._indicatorMaxSize *= scale;
            strike._indicatorMinSize *= scale;
            _strike.transform.SetParent(null, true);
        }
        catch (Exception e)
        {
            _logger.Error("Could not call a drop pod; the unit comes out at once", e);
            Out();
        }
    }

    private void Out()
    {
        if (_out)
            return;
        _out = true;
        StopAllCoroutines();
        try
        {
            _cargo.Reveal();
            _onOut();
        }
        catch (Exception e)
        {
            _logger.Error("Could not bring a unit out of its drop pod", e);
        }

        if (_strike != null)
            Destroy(_strike);
        Destroy(gameObject);
    }

    // A drop cut short (its scene unloaded) still gives the unit back.
    private void OnDestroy()
    {
        if (!_out)
            Out();
    }
}
