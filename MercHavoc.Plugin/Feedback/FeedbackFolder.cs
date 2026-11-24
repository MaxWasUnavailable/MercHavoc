using System;
using System.IO;
using System.Text;
using MercHavoc.Common.Logging;
using Application = UnityEngine.Application;

namespace MercHavoc.Plugin.Feedback;

/// <summary>The folder feedback reports are saved to.</summary>
/// <param name="path">Its path; it is created when it is needed.</param>
/// <param name="logger">The log failures go to.</param>
internal sealed class FeedbackFolder(string path, ILogger logger)
{
    /// <summary>The folder's name, next to the mod's configuration.</summary>
    public const string FolderName = "feedback";

    /// <summary>Saves <paramref name="report" /> as <paramref name="name" />, replacing a file of that name.</summary>
    /// <exception cref="InvalidOperationException">It couldn't be written.</exception>
    public void Save(string name, string report) => Try("Couldn't save; see the log.", () =>
    {
        Directory.CreateDirectory(path);
        File.WriteAllText(Path.Combine(path, name), report, new UTF8Encoding(false));
    });

    /// <summary>Shows the folder in the file manager.</summary>
    /// <exception cref="InvalidOperationException">It couldn't be created.</exception>
    public void Open() => Try("Couldn't create the folder; see the log.", () =>
    {
        Directory.CreateDirectory(path);
        Application.OpenURL(new Uri(path).AbsoluteUri);
    });

    private void Try(string failure, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            logger.Error($"Feedback folder {path}", e);
            throw new InvalidOperationException(failure, e);
        }
    }
}
