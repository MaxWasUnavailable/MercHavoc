using System;
using System.Collections.Generic;
using System.IO;
using MercHavoc.Core.Contracts;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace MercHavoc.Core.Pilots;

/// <summary>
///     A content file read as JSON, which names problems by their line. Comments are allowed and unknown fields are
///     errors, so a misspelt field doesn't silently fall back to a default.
/// </summary>
internal sealed class ContentLines
{
    private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings { MissingMemberHandling = MissingMemberHandling.Error });

    private readonly JObject _root;
    private readonly List<string> _errors = [];

    private ContentLines(JObject root) => _root = root;

    /// <summary>The problems reported, each with its line.</summary>
    public IReadOnlyList<string> Errors => _errors;

    /// <summary>
    ///     Reads <paramref name="json" /> as a <typeparamref name="T" /> of <paramref name="schemaVersion" /> and has
    ///     <paramref name="convert" /> turn it into content, reporting its problems. The content is null if there are any.
    /// </summary>
    public static (TContent? Content, IReadOnlyList<string> Errors) Read<T, TContent>(string json, int schemaVersion, Func<T, ContentLines, TContent> convert)
        where T : ContentDto where TContent : class
    {
        try
        {
            using var reader = new JsonTextReader(new StringReader(json)) { DateParseHandling = DateParseHandling.None };
            var lines = new ContentLines(JObject.Load(reader));
            var file = lines._root.ToObject<T>(Serializer)!;
            if (file.SchemaVersion != schemaVersion)
                return (null, [$"unsupported schemaVersion {file.SchemaVersion}; expected {schemaVersion}"]);
            var content = convert(file, lines);
            return lines._errors.Count > 0 ? (null, lines._errors) : (content, []);
        }
        catch (JsonException e)
        {
            return (null, [ContractFile.OneLine(e)]);
        }
        catch (OverflowException)
        {
            return (null, ["a number is too large"]);
        }
    }

    /// <summary>The end of the path of the value under <paramref name="key" /> in an object whose keys content names.</summary>
    public static string KeyPath(string key) => $"['{key.Replace(@"\", @"\\").Replace("'", @"\'")}']";

    /// <summary>
    ///     Reads <paramref name="json" /> as a <typeparamref name="T" /> of <paramref name="schemaVersion" /> whose entries are
    ///     checked one by one afterwards, so that one with a problem can be left out on its own. The file is null if it can't
    ///     be read as one.
    /// </summary>
    public static (T? File, ContentLines? Lines, IReadOnlyList<string> Errors) Open<T>(string json, int schemaVersion) where T : ContentDto
    {
        var (file, errors) = Read<T, Tuple<T, ContentLines>>(json, schemaVersion, Tuple.Create);
        return (file?.Item1, file?.Item2, errors);
    }

    /// <summary>
    ///     Reports <paramref name="problem" /> of the value at <paramref name="path" />, such as <c>hire.fees[1]</c>, at its
    ///     line, or at the line of what should contain it if it is left out.
    /// </summary>
    public void Report(string path, string problem) => _errors.Add($"line {LineOf(path)}: {path} {problem}");

    /// <summary>Reports <paramref name="problem" /> of the value at <paramref name="path" /> unless <paramref name="valid" />.</summary>
    public void Require(bool valid, string path, string problem)
    {
        if (!valid)
            Report(path, problem);
    }

    /// <summary>The object <paramref name="json" /> at <paramref name="path" /> as a <paramref name="type" />, or null if it isn't one, which is reported.</summary>
    public object? To(JObject json, Type type, string path)
    {
        try
        {
            return json.ToObject(type, Serializer);
        }
        catch (JsonException e)
        {
            Report(path, ContractFile.OneLine(e));
        }
        catch (OverflowException)
        {
            Report(path, "has a number that is too large");
        }

        return null;
    }

    private int LineOf(string path)
    {
        while (path != "")
        {
            if (_root.SelectToken(path) is IJsonLineInfo token)
                return token.LineNumber;
            path = path.Substring(0, Math.Max(0, Math.Max(path.LastIndexOf('.'), path.LastIndexOf('['))));
        }

        return ((IJsonLineInfo)_root).LineNumber;
    }
}

/// <summary>What the JSON of every content file read as <see cref="ContentLines" /> has. Field names match case-insensitively.</summary>
internal abstract class ContentDto
{
    public int SchemaVersion { get; set; }
}
