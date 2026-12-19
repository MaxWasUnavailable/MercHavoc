using System;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;
using ILogger = MercHavoc.Common.Logging.ILogger;

namespace MercHavoc.Plugin.UI.Native;

/// <summary>
///     Build steps queued on a widget, run in order on the frames after they were queued, a few milliseconds a frame, while
///     the widget is active. They stop with the widget when it is destroyed. A step that throws is logged and dropped.
/// </summary>
internal sealed class FrameSlices : MonoBehaviour
{
    private const double BudgetMs = 6;

    private readonly Queue<Action> _steps = new();
    private ILogger _logger = null!;

    /// <summary>The queue of &lt;paramref name="host" /&gt;, added if it has none.</summary>
    public static FrameSlices On(GameObject host, ILogger logger)
    {
        var slices = host.GetComponent<FrameSlices>();
        if (slices == null)
            slices = host.AddComponent<FrameSlices>();
        slices._logger = logger;
        return slices;
    }

    /// <summary>Queues &lt;paramref name="step" /&gt;.</summary>
    public void Add(Action step) => _steps.Enqueue(step);

    private void Update()
    {
        var watch = Stopwatch.StartNew();
        while (_steps.Count > 0 && watch.Elapsed.TotalMilliseconds < BudgetMs)
        {
            var step = _steps.Dequeue();
            try
            {
                step();
            }
            catch (Exception e)
            {
                _logger.Error("A queued build step failed", e);
            }
        }
    }
}
