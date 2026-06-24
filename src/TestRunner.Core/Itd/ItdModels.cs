namespace TestRunner.Core.Itd;

internal sealed class ItdContext
{
    public required string SourcePath { get; init; }

    public string TestDirectory => Path.GetDirectoryName(SourcePath) ?? string.Empty;

    public Dictionary<string, string> SafeParams { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> Params { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, ItdTemplate> Templates { get; } = new(StringComparer.OrdinalIgnoreCase);

    public ItdScript? OnStartTerminal { get; set; }

    public ItdScript? OnStopTerminal { get; set; }

    public ItdContext CloneFor(string sourcePath)
    {
        var clone = new ItdContext
        {
            SourcePath = sourcePath
        };

        foreach (var pair in SafeParams)
        {
            clone.SafeParams[pair.Key] = pair.Value;
        }

        foreach (var pair in Params)
        {
            clone.Params[pair.Key] = pair.Value;
        }

        foreach (var pair in Templates)
        {
            clone.Templates[pair.Key] = pair.Value;
        }

        clone.OnStartTerminal = OnStartTerminal;
        clone.OnStopTerminal = OnStopTerminal;
        return clone;
    }

    public ItdContext MergeFrom(ItdContext other)
    {
        foreach (var pair in other.Templates)
        {
            Templates.TryAdd(pair.Key, pair.Value);
        }

        foreach (var pair in other.SafeParams)
        {
            SafeParams.TryAdd(pair.Key, pair.Value);
        }

        foreach (var pair in other.Params)
        {
            Params.TryAdd(pair.Key, pair.Value);
        }

        return this;
    }
}

internal sealed record ItdTemplate(string Name, ItdScript Script);

internal sealed record ItdScript(
    string Name,
    string SourcePath,
    IReadOnlyList<ItdStep> Steps);

internal enum ItdStepKind
{
    Unknown,
    CallTemplate,
    ExecCheck,
    MySql,
    Check,
    Echo,
    SetProperty,
    IfPropertyNotEqual
}

internal sealed record ItdStep(
    ItdStepKind Kind,
    IReadOnlyDictionary<string, string> Attributes,
    IReadOnlyList<ItdStep> Children);

internal sealed record ItdPackageContent(
    string Name,
    string SourcePath,
    ItdContext Context,
    IReadOnlyList<string> DeclarationIncludes,
    IReadOnlyList<ItdPackageEntry> Entries);

internal abstract record ItdPackageEntry;

internal sealed record ItdLinkEntry(string RelativePath) : ItdPackageEntry;

internal sealed record ItdInlinePackageEntry(ItdPackageContent Package) : ItdPackageEntry;

internal sealed record ItdInlineTestEntry(ItdScript Script, IReadOnlyDictionary<string, string> LocalSafeParams)
    : ItdPackageEntry;

internal sealed record ItdDeclarationsContent(
    string SourcePath,
    ItdContext Context);

internal enum ItdDocumentKind
{
    Package,
    Declarations,
    TestScript
}

internal sealed record ItdDocument(
    ItdDocumentKind Kind,
    string SourcePath,
    ItdPackageContent? Package,
    ItdDeclarationsContent? Declarations,
    ItdScript? TestScript,
    ItdContext? ScriptContext = null);
