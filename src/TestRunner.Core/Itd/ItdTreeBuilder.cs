using TestRunner.Abstractions;
using TestRunner.Abstractions.Hub;

namespace TestRunner.Core.Itd;

internal sealed class ItdTreeBuilder
{
    private readonly Dictionary<string, ItdDocument> _documentCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _linkStack = new(StringComparer.OrdinalIgnoreCase);

    public TestTreeNode Load(string rootPath)
    {
        _documentCache.Clear();
        _linkStack.Clear();

        var document = LoadDocument(Path.GetFullPath(rootPath));
        return BuildRootNode(document);
    }

    private TestTreeNode BuildRootNode(ItdDocument document)
    {
        return document.Kind switch
        {
            ItdDocumentKind.Package => BuildPackageNode(document.Package!),
            ItdDocumentKind.TestScript => BuildTestNode(
                document.TestScript!,
                document.ScriptContext ?? new ItdContext { SourcePath = document.SourcePath }),
            ItdDocumentKind.Declarations => throw new InvalidOperationException(
                $"Root ITD file must be a package or test script, not declarations: {document.SourcePath}"),
            _ => throw new NotSupportedException($"Unsupported document kind: {document.Kind}")
        };
    }

    private TestTreeNode.Package BuildPackageNode(ItdPackageContent package)
    {
        var context = package.Context.CloneFor(package.SourcePath);
        ApplyIncludes(context, package);

        var children = new List<TestTreeNode>();
        foreach (var entry in package.Entries)
        {
            children.Add(BuildEntryNode(entry, context));
        }

        return new TestTreeNode.Package(package.Name, package.SourcePath, children);
    }

    private TestTreeNode BuildEntryNode(ItdPackageEntry entry, ItdContext parentContext)
    {
        return entry switch
        {
            ItdLinkEntry link => BuildLinkedNode(link, parentContext),
            ItdInlinePackageEntry inlinePackage => BuildInlinePackageNode(inlinePackage.Package, parentContext),
            ItdInlineTestEntry inlineTest => BuildTestNode(inlineTest.Script, parentContext, inlineTest.LocalSafeParams),
            _ => throw new NotSupportedException($"Unsupported package entry: {entry.GetType().Name}")
        };
    }

    private TestTreeNode BuildLinkedNode(ItdLinkEntry link, ItdContext parentContext)
    {
        var linkedPath = ResolveRelativePath(parentContext.SourcePath, link.RelativePath);

        if (!_linkStack.Add(linkedPath))
        {
            throw new InvalidOperationException($"Cyclic ITD link detected: {linkedPath}");
        }

        try
        {
            var document = LoadDocument(linkedPath);
            var context = parentContext.CloneFor(linkedPath);

            return document.Kind switch
            {
                ItdDocumentKind.Package => BuildLinkedPackageNode(document.Package!, context),
                ItdDocumentKind.TestScript => BuildTestNode(
                    document.TestScript!,
                    context,
                    document.ScriptContext?.SafeParams),
                ItdDocumentKind.Declarations => throw new InvalidOperationException(
                    $"Linked ITD file cannot be declarations: {linkedPath}"),
                _ => throw new NotSupportedException($"Unsupported linked document kind: {document.Kind}")
            };
        }
        finally
        {
            _linkStack.Remove(linkedPath);
        }
    }

    private TestTreeNode BuildLinkedPackageNode(ItdPackageContent package, ItdContext parentContext)
    {
        var context = parentContext.CloneFor(package.SourcePath);
        MergeLocalContext(context, package.Context);
        ApplyIncludes(context, package);

        var children = new List<TestTreeNode>();
        foreach (var entry in package.Entries)
        {
            children.Add(BuildEntryNode(entry, context));
        }

        return new TestTreeNode.Package(package.Name, package.SourcePath, children);
    }

    private TestTreeNode BuildInlinePackageNode(ItdPackageContent package, ItdContext parentContext)
    {
        var context = parentContext.CloneFor(parentContext.SourcePath);
        MergeLocalContext(context, package.Context);

        var children = new List<TestTreeNode>();
        foreach (var entry in package.Entries)
        {
            children.Add(BuildEntryNode(entry, context));
        }

        return new TestTreeNode.Package(package.Name, parentContext.SourcePath, children);
    }

    private TestTreeNode.Test BuildTestNode(
        ItdScript script,
        ItdContext parentContext,
        IReadOnlyDictionary<string, string>? localSafeParams = null)
    {
        var context = parentContext.CloneFor(script.SourcePath);

        if (localSafeParams is not null)
        {
            foreach (var pair in localSafeParams)
            {
                context.SafeParams[pair.Key] = pair.Value;
            }
        }

        var parameters = ItdParameterResolver.BuildEffectiveParameters(context);

        var testInfo = new TestScriptInfo(
            script.Name,
            script.SourcePath,
            context.TestDirectory,
            parameters,
            MapSteps(script.Steps),
            MapHook(context.OnStartTerminal, context),
            MapHook(context.OnStopTerminal, context));

        return new TestTreeNode.Test(script.Name, script.SourcePath, testInfo);
    }

    private void ApplyIncludes(ItdContext context, ItdPackageContent package)
    {
        foreach (var includePath in package.DeclarationIncludes)
        {
            var fullPath = ResolveRelativePath(package.SourcePath, includePath);
            var declarations = LoadDocument(fullPath);

            if (declarations.Kind != ItdDocumentKind.Declarations || declarations.Declarations is null)
            {
                throw new InvalidOperationException($"Expected declarations in {fullPath}");
            }

            context.MergeFrom(declarations.Declarations.Context);
        }
    }

    private static void MergeLocalContext(ItdContext target, ItdContext source)
    {
        foreach (var pair in source.SafeParams)
        {
            target.SafeParams[pair.Key] = pair.Value;
        }

        foreach (var pair in source.Params)
        {
            target.Params[pair.Key] = pair.Value;
        }

        foreach (var pair in source.Templates)
        {
            target.Templates[pair.Key] = pair.Value;
        }

        if (source.OnStartTerminal is not null)
        {
            target.OnStartTerminal = source.OnStartTerminal;
        }

        if (source.OnStopTerminal is not null)
        {
            target.OnStopTerminal = source.OnStopTerminal;
        }
    }

    private ItdDocument LoadDocument(string path)
    {
        var fullPath = Path.GetFullPath(path);

        if (_documentCache.TryGetValue(fullPath, out var cached))
        {
            return cached;
        }

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException($"ITD file not found: {fullPath}", fullPath);
        }

        var document = ItdXmlReader.Load(fullPath);
        _documentCache[fullPath] = document;
        return document;
    }

    private static string ResolveRelativePath(string basePath, string relativePath)
    {
        var baseDirectory = Path.GetDirectoryName(basePath)
            ?? throw new InvalidOperationException($"Cannot resolve directory for {basePath}");

        return Path.GetFullPath(Path.Combine(baseDirectory, relativePath));
    }

    private static TestScriptInfo? MapHook(ItdScript? script, ItdContext context)
    {
        if (script is null)
        {
            return null;
        }

        return new TestScriptInfo(
            script.Name,
            script.SourcePath,
            context.TestDirectory,
            ItdParameterResolver.BuildEffectiveParameters(context),
            MapSteps(script.Steps),
            null,
            null);
    }

    private static IReadOnlyList<TestStepInfo> MapSteps(IReadOnlyList<ItdStep> steps)
    {
        return steps.Select(step => new TestStepInfo(
            MapKind(step.Kind),
            step.Attributes,
            MapSteps(step.Children))).ToArray();
    }

    private static TestStepKind MapKind(ItdStepKind kind)
    {
        return kind switch
        {
            ItdStepKind.CallTemplate => TestStepKind.CallTemplate,
            ItdStepKind.ExecCheck => TestStepKind.ExecCheck,
            ItdStepKind.MySql => TestStepKind.MySql,
            ItdStepKind.Check => TestStepKind.Check,
            ItdStepKind.Echo => TestStepKind.Echo,
            ItdStepKind.SetProperty => TestStepKind.SetProperty,
            ItdStepKind.IfPropertyNotEqual => TestStepKind.IfPropertyNotEqual,
            _ => TestStepKind.Unknown
        };
    }
}
