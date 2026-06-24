using System.Text;
using System.Xml.Linq;

namespace TestRunner.Core.Ui;

internal static class IcdManifest
{
    public static void Write(string path, IEnumerable<string> checkedFiles)
    {
        var root = new XElement(
            "ArrayOfChecking",
            new XAttribute(XNamespace.Xmlns + "xsi", "http://www.w3.org/2001/XMLSchema-instance"),
            new XAttribute(XNamespace.Xmlns + "xsd", "http://www.w3.org/2001/XMLSchema"));

        foreach (var file in checkedFiles)
        {
            root.Add(new XElement("Checking", new XElement("CheckedFile", file)));
        }

        var document = new XDocument(new XDeclaration("1.0", "utf-8", null), root);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        document.Save(path);
    }

    public static IReadOnlyList<string> ReadCheckedFiles(string path)
    {
        var document = XDocument.Load(path);
        return document.Descendants("CheckedFile")
            .Select(item => item.Value.Trim())
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToArray();
    }

    public static bool ValidateAgainstEtalon(
        string testDirectory,
        string resultManifestPath,
        string etalonManifestPath,
        out string error)
    {
        if (!File.Exists(resultManifestPath))
        {
            error = $"Result manifest not found: {resultManifestPath}";
            return false;
        }

        if (!File.Exists(etalonManifestPath))
        {
            error = $"Etalon manifest not found: {etalonManifestPath}";
            return false;
        }

        var resultFiles = ReadCheckedFiles(resultManifestPath);
        var etalonFiles = ReadCheckedFiles(etalonManifestPath);

        if (resultFiles.Count != etalonFiles.Count)
        {
            error = $"Manifest item count differs. Result: {resultFiles.Count}, etalon: {etalonFiles.Count}.";
            return false;
        }

        for (var i = 0; i < etalonFiles.Count; i++)
        {
            var expectedResult = ToResultPath(etalonFiles[i]);
            if (!PathsEqual(expectedResult, resultFiles[i]))
            {
                error = $"Manifest mismatch at item {i + 1}. Expected {expectedResult}, got {resultFiles[i]}.";
                return false;
            }

            var screenshotPath = Path.GetFullPath(Path.Combine(testDirectory, resultFiles[i]));
            if (!File.Exists(screenshotPath))
            {
                error = $"Screenshot result file not found: {screenshotPath}";
                return false;
            }
        }

        error = string.Empty;
        return true;
    }

    private static string ToResultPath(string etalonRelativePath)
    {
        var directory = Path.GetDirectoryName(etalonRelativePath) ?? string.Empty;
        var fileName = Path.GetFileName(etalonRelativePath);
        var resultFileName = fileName.Replace(".etalon.", ".result.", StringComparison.OrdinalIgnoreCase);
        return string.IsNullOrEmpty(directory) ? resultFileName : Path.Combine(directory, resultFileName);
    }

    private static bool PathsEqual(string left, string right)
    {
        return string.Equals(
            left.Replace('\\', '/'),
            right.Replace('\\', '/'),
            StringComparison.OrdinalIgnoreCase);
    }
}
