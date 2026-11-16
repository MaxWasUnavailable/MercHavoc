using System;
using System.Collections;
using MercHavoc.Core.Squads;
using UnityEngine;
using UnityEngine.SceneManagement;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.Squads;

/// <summary>
///     One drop pod, run in its scene: once called, a copy of the game's pod strike comes down on a spot as a support
///     strike does (target indicator, falling shell, impact, pod), with the pod scaled to its cargo and emptied of its
///     turret or drone; once the pod has opened, its cargo is let out. The pod brings no side of its own: it is on the
///     Default layer with no collider and deals no damage.
/// </summary>
internal sealed class PodDrop : MonoBehaviour
{
    private PodStrike _pods = null!;
    private Action _onOut = null!;
    private Action? _whileInPod;
    private ILogger _logger = null!;
    private Vector2 _spot;
    private float _cargoSize;
    private float _callIn;
    private float _inPod;
    private GameObject? _templates;
    private GameObject? _strike;
    private bool _out;

    /// <summary>
    ///     Starts a drop on <paramref name="spot" /> in <paramref name="scene" /> for cargo of
    ///     <paramref name="cargoSize" />: its pod is called in <paramref name="callIn" /> seconds and opens
    ///     <paramref name="inPod" /> seconds later, when <paramref name="onOut" /> runs; <paramref name="whileInPod" />
    ///     runs every frame until then. A drop cut short (its scene unloaded) still runs <paramref name="onOut" />.
    /// </summary>
    public static void Begin(Scene scene, Vector2 spot, float cargoSize, PodStrike pods, float callIn, float inPod, Action onOut, ILogger logger,
        Action? whileInPod = null)
    {
        var host = new GameObject("MercHavoc drop pod");
        SceneManager.MoveGameObjectToScene(host, scene);
        var drop = host.AddComponent<PodDrop>();
        drop._pods = pods;
        drop._onOut = onOut;
        drop._whileInPod = whileInPod;
        drop._logger = logger;
        drop._spot = spot;
        drop._cargoSize = cargoSize;
        drop._callIn = callIn;
        drop._inPod = inPod;
        drop.StartCoroutine(drop.Run());
    }

    private void LateUpdate()
    {
        if (!_out)
            _whileInPod?.Invoke();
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

            var scale = DropPlan.PodScale(_cargoSize, _pods.PodSize());
            var pod = Instantiate(_pods.Pod.gameObject, _templates.transform);
            pod.transform.localScale = Vector3.Scale(pod.transform.localScale, new Vector3(scale, scale, 1f));
            var handler = pod.GetComponent<DropPodHandler>();
            if (handler._content != null)
                DestroyImmediate(handler._content);
            handler._content = null;
            // The pod checks its spot for colliders before it opens; the cargo may stand there already.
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
            _logger.Error("Could not call a drop pod; its cargo comes out at once", e);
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
            _onOut();
        }
        catch (Exception e)
        {
            _logger.Error("Could not let the cargo out of a drop pod", e);
        }

        if (_strike != null)
            Destroy(_strike);
        Destroy(gameObject);
    }

    private void OnDestroy()
    {
        if (!_out)
            Out();
    }
}
