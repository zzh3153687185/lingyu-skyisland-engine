using System;
using System.Collections.Generic;
using System.IO;

namespace AuraEngine.Development;

/// <summary>Explicit startup options. Normal player launches never create a developer session.</summary>
public sealed record DevelopmentOptions(bool Enabled, string? SessionDirectory, string NodeId, string VersionId, string? ContentMode)
{
    public static DevelopmentOptions Parse(string[] arguments)
    {
        Dictionary<string, string> values = new(StringComparer.Ordinal);
        bool enabled = false;
        for (int index = 0; index < arguments.Length; index++)
        {
            string argument = arguments[index];
            if (argument == "--development")
            {
                if (enabled) throw new ArgumentException(DevelopmentLocalization.Get("DuplicateArgument"));
                enabled = true;
                continue;
            }
            if (argument is not ("--dev-session" or "--dev-node" or "--dev-version" or "--content-mode"))
                throw new ArgumentException(string.Format(DevelopmentLocalization.Get("UnknownArgument"), argument));
            if (index + 1 >= arguments.Length || arguments[index + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException(string.Format(DevelopmentLocalization.Get("MissingValue"), argument));
            if (!values.TryAdd(argument, arguments[++index]))
                throw new ArgumentException(DevelopmentLocalization.Get("DuplicateArgument"));
        }
        if (!enabled && (values.ContainsKey("--dev-session") || values.ContainsKey("--dev-node") || values.ContainsKey("--dev-version")))
            throw new ArgumentException(DevelopmentLocalization.Get("DevelopmentRequired"));
        string? session = values.GetValueOrDefault("--dev-session");
        if (enabled)
        {
            if (string.IsNullOrWhiteSpace(session) || !Path.IsPathFullyQualified(session))
                throw new ArgumentException(DevelopmentLocalization.Get("AbsoluteSessionRequired"));
            session = Path.GetFullPath(session);
            if (Path.GetPathRoot(session)?.TrimEnd(Path.DirectorySeparatorChar) == session.TrimEnd(Path.DirectorySeparatorChar))
                throw new ArgumentException(DevelopmentLocalization.Get("SessionCannotBeRoot"));
        }
        string node = values.GetValueOrDefault("--dev-node", "main-menu");
        string version = values.GetValueOrDefault("--dev-version", "engine");
        string? mode = values.GetValueOrDefault("--content-mode");
        ValidateNodeIdentifier(node);
        ValidateIdentifier(version);
        if (mode is not null) ValidateIdentifier(mode);
        return new(enabled, session, node, version, mode);
    }

    internal static void ValidateIdentifier(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || identifier.Length > 64)
            throw new ArgumentException(DevelopmentLocalization.Get("InvalidIdentifier"));
        foreach (char character in identifier)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not ('-' or '_'))
                throw new ArgumentException(DevelopmentLocalization.Get("InvalidIdentifier"));
        }
    }

    internal static void ValidateNodeIdentifier(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || identifier.Length > 96)
            throw new ArgumentException(DevelopmentLocalization.Get("InvalidIdentifier"));
        foreach (string segment in identifier.Split('.')) ValidateIdentifier(segment);
    }
}
