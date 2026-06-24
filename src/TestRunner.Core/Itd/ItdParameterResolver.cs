using System.Text.RegularExpressions;

namespace TestRunner.Core.Itd;

internal static partial class ItdParameterResolver
{
    [GeneratedRegex("%([^%]+)%", RegexOptions.CultureInvariant)]
    private static partial Regex ParameterPattern();

    public static IReadOnlyDictionary<string, string> BuildEffectiveParameters(ItdContext context)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["test_dir"] = EnsureTrailingDirectorySeparator(context.TestDirectory)
        };

        foreach (var pair in context.Params)
        {
            values[pair.Key] = pair.Value;
        }

        foreach (var pair in context.SafeParams)
        {
            values[pair.Key] = pair.Value;
        }

        ResolveAll(values);
        return values;
    }

    public static string Expand(string value, IReadOnlyDictionary<string, string> parameters)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        return ParameterPattern().Replace(value, match =>
        {
            var key = match.Groups[1].Value;
            return parameters.TryGetValue(key, out var resolved) ? resolved : match.Value;
        });
    }

    private static void ResolveAll(Dictionary<string, string> values)
    {
        for (var pass = 0; pass < values.Count + 2; pass++)
        {
            var changed = false;

            foreach (var key in values.Keys.ToArray())
            {
                var expanded = Expand(values[key], values);
                if (!string.Equals(expanded, values[key], StringComparison.Ordinal))
                {
                    values[key] = expanded;
                    changed = true;
                }
            }

            if (!changed)
            {
                break;
            }
        }
    }

    private static string EnsureTrailingDirectorySeparator(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        return path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar)
            ? path
            : path + Path.DirectorySeparatorChar;
    }
}
