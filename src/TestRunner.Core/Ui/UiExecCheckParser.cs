using System.Text.RegularExpressions;
using TestRunner.Core.Itd;

namespace TestRunner.Core.Ui;

internal static partial class UiExecCheckParser
{
    [GeneratedRegex(@"-b\s+(\S+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WbtPathPattern();

    [GeneratedRegex(@"-il=(\S+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IcdPathPattern();

    public static (string WbtConfigPath, string IcdOutputRelativePath) Parse(
        string command,
        IReadOnlyDictionary<string, string> parameters)
    {
        var expanded = ItdParameterResolver.Expand(command, parameters);
        var wbtMatch = WbtPathPattern().Match(expanded);
        if (!wbtMatch.Success)
        {
            throw new InvalidOperationException($"Cannot find WBT config path in command: {expanded}");
        }

        var icdMatch = IcdPathPattern().Match(expanded);
        var icdPath = icdMatch.Success ? icdMatch.Groups[1].Value : "test.result.icd";
        return (wbtMatch.Groups[1].Value, icdPath);
    }
}
