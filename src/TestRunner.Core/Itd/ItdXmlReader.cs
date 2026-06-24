using System.Text;
using System.Xml.Linq;

namespace TestRunner.Core.Itd;

internal static class ItdXmlReader
{
    static ItdXmlReader()
    {
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
    }
    private static readonly Dictionary<string, ItdStepKind> StepKinds = new(StringComparer.OrdinalIgnoreCase)
    {
        ["call_template"] = ItdStepKind.CallTemplate,
        ["exec_check"] = ItdStepKind.ExecCheck,
        ["mysql"] = ItdStepKind.MySql,
        ["check"] = ItdStepKind.Check,
        ["echo"] = ItdStepKind.Echo,
        ["set_property"] = ItdStepKind.SetProperty,
        ["if_property_not_equal"] = ItdStepKind.IfPropertyNotEqual
    };

    public static ItdDocument Load(string path)
    {
        using var stream = OpenDocumentStream(path);
        var document = XDocument.Load(stream, LoadOptions.SetLineInfo);
        var root = document.Root ?? throw new InvalidDataException($"ITD file has no root element: {path}");

        return root.Name.LocalName switch
        {
            "package" => LoadPackage(path, root),
            "declarations" => LoadDeclarations(path, root),
            "test_script" => LoadStandaloneTestScript(path, root),
            _ => throw new NotSupportedException($"Unsupported ITD root element <{root.Name.LocalName}> in {path}")
        };
    }

    private static ItdDocument LoadDeclarations(string path, XElement root)
    {
        var context = new ItdContext { SourcePath = path };
        ReadSafeParams(root, context);
        ReadTemplates(root, context, path);

        return new ItdDocument(
            ItdDocumentKind.Declarations,
            path,
            null,
            new ItdDeclarationsContent(path, context),
            null);
    }

    private static ItdDocument LoadStandaloneTestScript(string path, XElement root)
    {
        var context = new ItdContext { SourcePath = path };
        ReadSafeParams(root, context);
        var script = ReadTestScript(root, path, ReadName(root) ?? Path.GetFileNameWithoutExtension(path));

        return new ItdDocument(
            ItdDocumentKind.TestScript,
            path,
            null,
            null,
            script with { SourcePath = path },
            context);
    }

    private static ItdDocument LoadPackage(string path, XElement root)
    {
        var context = new ItdContext { SourcePath = path };
        ReadSafeParams(root, context);
        ReadParams(root, context);
        context.OnStartTerminal = ReadOptionalHook(root, "on_start_terminal", path);
        context.OnStopTerminal = ReadOptionalHook(root, "on_stop_terminal", path);

        var entries = ReadTestsSection(root.Element("tests"), path);
        var package = new ItdPackageContent(
            ReadName(root) ?? Path.GetFileNameWithoutExtension(path),
            path,
            context,
            ReadDeclarationIncludes(root),
            entries);

        return new ItdDocument(ItdDocumentKind.Package, path, package, null, null);
    }

    private static ItdScript? ReadOptionalHook(XElement root, string elementName, string sourcePath)
    {
        var hook = root.Element(elementName);
        if (hook is null)
        {
            return null;
        }

        var steps = ReadSteps(hook);
        if (steps.Count == 0)
        {
            return null;
        }

        return new ItdScript($"{elementName}", sourcePath, steps);
    }

    private static IReadOnlyList<ItdPackageEntry> ReadTestsSection(XElement? testsElement, string sourcePath)
    {
        if (testsElement is null)
        {
            return Array.Empty<ItdPackageEntry>();
        }

        var entries = new List<ItdPackageEntry>();

        foreach (var child in testsElement.Elements())
        {
            switch (child.Name.LocalName)
            {
                case "link":
                    var linkPath = child.Value.Trim();
                    if (!string.IsNullOrWhiteSpace(linkPath))
                    {
                        entries.Add(new ItdLinkEntry(linkPath));
                    }

                    break;

                case "package":
                    entries.Add(new ItdInlinePackageEntry(ReadInlinePackage(child, sourcePath)));
                    break;

                case "test_script":
                {
                    var localContext = new ItdContext { SourcePath = sourcePath };
                    ReadSafeParams(child, localContext);
                    entries.Add(new ItdInlineTestEntry(
                        ReadTestScript(child, sourcePath, ReadName(child) ?? "test"),
                        localContext.SafeParams.ToDictionary(
                            item => item.Key,
                            item => item.Value,
                            StringComparer.OrdinalIgnoreCase)));
                    break;
                }

                case "exec_check":
                    entries.Add(new ItdInlineTestEntry(
                        new ItdScript(
                            ReadName(child) ?? "exec_check",
                            sourcePath,
                            [ReadStep(child, ItdStepKind.ExecCheck)]),
                        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)));
                    break;
            }
        }

        return entries;
    }

    private static ItdPackageContent ReadInlinePackage(XElement packageElement, string parentPath)
    {
        var context = new ItdContext { SourcePath = parentPath };
        ReadSafeParams(packageElement, context);
        ReadParams(packageElement, context);
        context.OnStartTerminal = ReadOptionalHook(packageElement, "on_start_terminal", parentPath);
        context.OnStopTerminal = ReadOptionalHook(packageElement, "on_stop_terminal", parentPath);

        return new ItdPackageContent(
            ReadName(packageElement) ?? "package",
            parentPath,
            context,
            ReadDeclarationIncludes(packageElement),
            ReadTestsSection(packageElement.Element("tests"), parentPath));
    }

    private static ItdScript ReadTestScript(XElement scriptElement, string sourcePath, string defaultName)
    {
        var stepsContainer = scriptElement.Element("items") ?? scriptElement;
        return new ItdScript(ReadName(scriptElement) ?? defaultName, sourcePath, ReadSteps(stepsContainer));
    }

    private static IReadOnlyList<ItdStep> ReadSteps(XElement container)
    {
        var steps = new List<ItdStep>();

        foreach (var element in container.Elements())
        {
            if (StepKinds.TryGetValue(element.Name.LocalName, out var kind))
            {
                steps.Add(ReadStep(element, kind));
                continue;
            }

            if (element.Name.LocalName.Equals("items", StringComparison.OrdinalIgnoreCase))
            {
                steps.AddRange(ReadSteps(element));
            }
        }

        return steps;
    }

    private static ItdStep ReadStep(XElement element, ItdStepKind kind)
    {
        var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        switch (kind)
        {
            case ItdStepKind.CallTemplate:
                attributes["name"] = ReadChildValue(element, "name");
                break;

            case ItdStepKind.ExecCheck:
                attributes["cmd"] = ReadChildValue(element, "cmd");
                attributes["out"] = ReadChildValue(element, "out");
                break;

            case ItdStepKind.MySql:
                attributes["script"] = ReadChildValue(element, "script");
                attributes["query"] = ReadChildValue(element, "query");
                attributes["etalon"] = ReadChildValue(element, "etalon");
                break;

            case ItdStepKind.Check:
                attributes["file"] = element.Value.Trim();
                break;

            case ItdStepKind.Echo:
                attributes["text"] = element.Value.Trim();
                break;

            case ItdStepKind.SetProperty:
                attributes["name"] = ReadChildValue(element, "name");
                attributes["value"] = ReadChildValue(element, "value");
                break;

            case ItdStepKind.IfPropertyNotEqual:
                attributes["name"] = ReadChildValue(element, "name");
                attributes["value"] = ReadChildValue(element, "value");
                break;
        }

        var nestedItems = element.Element("items");
        var children = nestedItems is null ? Array.Empty<ItdStep>() : ReadSteps(nestedItems);
        return new ItdStep(kind, attributes, children);
    }

    private static void ReadSafeParams(XElement root, ItdContext context)
    {
        var safeParams = root.Element("safe_params");
        if (safeParams is null)
        {
            return;
        }

        foreach (var par in safeParams.Elements("par"))
        {
            var name = ReadChildValue(par, "name");
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            context.SafeParams[name] = ReadChildValue(par, "value");
        }
    }

    private static void ReadParams(XElement root, ItdContext context)
    {
        var parameters = root.Element("params");
        if (parameters is null)
        {
            return;
        }

        foreach (var par in parameters.Elements("par"))
        {
            var name = ReadChildValue(par, "name");
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            context.Params[name] = ReadChildValue(par, "value");
        }
    }

    private static void ReadTemplates(XElement root, ItdContext context, string sourcePath)
    {
        var templates = root.Element("test_templates");
        if (templates is null)
        {
            return;
        }

        foreach (var templateElement in templates.Elements("template"))
        {
            var name = ReadChildValue(templateElement, "name");
            if (string.IsNullOrWhiteSpace(name))
            {
                continue;
            }

            var testElement = templateElement.Element("test")?.Element("test_script");
            if (testElement is null)
            {
                continue;
            }

            var script = ReadTestScript(testElement, sourcePath, name);
            context.Templates[name] = new ItdTemplate(name, script);
        }
    }

    private static string? ReadName(XElement root)
    {
        return root.Element("spec")?.Element("sname")?.Value.Trim();
    }

    private static string ReadChildValue(XElement parent, string childName)
    {
        return parent.Element(childName)?.Value.Trim() ?? string.Empty;
    }

    private static IReadOnlyList<string> ReadDeclarationIncludes(XElement root)
    {
        var includeRoot = root.Element("include");
        if (includeRoot is null)
        {
            return Array.Empty<string>();
        }

        return includeRoot.Elements("declarations_from")
            .Select(item => item.Value.Trim())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToArray();
    }

    private static StreamReader OpenDocumentStream(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var encoding = DetectEncoding(bytes) ?? Encoding.UTF8;
        return new StreamReader(new MemoryStream(bytes), encoding);
    }

    private static Encoding? DetectEncoding(byte[] bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8;
        }

        var preamble = Encoding.GetEncoding(1251).GetPreamble();
        if (bytes.Length >= preamble.Length)
        {
            var matches = true;
            for (var i = 0; i < preamble.Length; i++)
            {
                if (bytes[i] != preamble[i])
                {
                    matches = false;
                    break;
                }
            }

            if (matches)
            {
                return Encoding.GetEncoding(1251);
            }
        }

        var text = Encoding.ASCII.GetString(bytes);
        var declarationIndex = text.IndexOf("encoding=", StringComparison.OrdinalIgnoreCase);
        if (declarationIndex >= 0)
        {
            var quote = text[declarationIndex + 9];
            var end = text.IndexOf(quote, declarationIndex + 10);
            if (end > declarationIndex)
            {
                var encodingName = text[(declarationIndex + 10)..end];
                return Encoding.GetEncoding(encodingName);
            }
        }

        return Encoding.GetEncoding(1251);
    }
}
