namespace TestRunner.Core.Execution;

internal static class TextEtalonComparer
{
    public static bool AreEqual(string expected, string actual, out string diffSummary)
    {
        var normalizedExpected = NormalizeLineEndings(expected);
        var normalizedActual = NormalizeLineEndings(actual);

        if (string.Equals(normalizedExpected, normalizedActual, StringComparison.Ordinal))
        {
            diffSummary = string.Empty;
            return true;
        }

        var expectedLines = normalizedExpected.Split('\n');
        var actualLines = normalizedActual.Split('\n');
        var maxLines = Math.Max(expectedLines.Length, actualLines.Length);
        var firstDiff = -1;

        for (var i = 0; i < maxLines; i++)
        {
            var expectedLine = i < expectedLines.Length ? expectedLines[i] : string.Empty;
            var actualLine = i < actualLines.Length ? actualLines[i] : string.Empty;

            if (!string.Equals(expectedLine, actualLine, StringComparison.Ordinal))
            {
                firstDiff = i + 1;
                diffSummary = $"First difference at line {firstDiff}.{Environment.NewLine}" +
                              $"Expected: {TrimForDisplay(expectedLine)}{Environment.NewLine}" +
                              $"Actual:   {TrimForDisplay(actualLine)}";
                return false;
            }
        }

        diffSummary = "Files differ.";
        return false;
    }

    public static string NormalizeLineEndings(string value)
    {
        return value
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Replace("\r", "\n", StringComparison.Ordinal)
            .Replace("\n", "\r\n", StringComparison.Ordinal);
    }

    private static string TrimForDisplay(string line)
    {
        const int maxLength = 200;
        return line.Length <= maxLength ? line : line[..maxLength] + "...";
    }
}
