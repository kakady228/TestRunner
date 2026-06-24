using System.Text.RegularExpressions;

namespace TestRunner.Core.Ui;

internal static partial class WbtConfigParser
{
    [GeneratedRegex(@"(\w+)\s*:\s*""([^""]*)""", RegexOptions.CultureInvariant)]
    private static partial Regex QuotedPropertyPattern();

    [GeneratedRegex(@"UseIni\s*:\s*(true|false)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex UseIniPattern();

    public static WbtConfig Parse(string wbtConfigPath)
    {
        var firstLine = File.ReadLines(wbtConfigPath).FirstOrDefault()?.Trim()
            ?? throw new InvalidOperationException($"WBT config is empty: {wbtConfigPath}");

        if (!firstLine.StartsWith('{') || !firstLine.EndsWith('}'))
        {
            throw new InvalidOperationException($"Unsupported WBT config format: {wbtConfigPath}");
        }

        string? baseUrl = null;
        string? preUrl = null;
        string? preCall = null;

        foreach (Match match in QuotedPropertyPattern().Matches(firstLine))
        {
            switch (match.Groups[1].Value)
            {
                case "BaseUrl":
                    baseUrl = match.Groups[2].Value;
                    break;
                case "PreUrl":
                    preUrl = match.Groups[2].Value;
                    break;
                case "PreCall":
                    preCall = match.Groups[2].Value;
                    break;
            }
        }

        var useIniMatch = UseIniPattern().Match(firstLine);
        var useIni = useIniMatch.Success
            && useIniMatch.Groups[1].Value.Equals("true", StringComparison.OrdinalIgnoreCase);

        return new WbtConfig(baseUrl, preUrl, preCall, useIni);
    }

    public static string BuildUrl(string? baseUrl, string? relativeOrAbsoluteUrl, string defaultBaseUrl)
    {
        if (string.IsNullOrWhiteSpace(relativeOrAbsoluteUrl))
        {
            return baseUrl ?? defaultBaseUrl;
        }

        if (relativeOrAbsoluteUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || relativeOrAbsoluteUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            return relativeOrAbsoluteUrl;
        }

        var root = baseUrl ?? defaultBaseUrl;
        if (!root.EndsWith('/'))
        {
            root += "/";
        }

        return root + relativeOrAbsoluteUrl.TrimStart('/');
    }
}
