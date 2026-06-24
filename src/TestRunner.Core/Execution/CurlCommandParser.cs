namespace TestRunner.Core.Execution;

internal sealed record CurlCommandRequest(
    string Url,
    string? PostBody,
    string? SessionFileToReadFrom,
    string? SessionFileToWriteTo);

internal static class CurlCommandParser
{
    public static CurlCommandRequest Parse(string commandLine, string testDirectory)
    {
        if (string.IsNullOrWhiteSpace(commandLine))
        {
            throw new InvalidOperationException("API command is empty.");
        }

        var arguments = SplitCommandLine(commandLine);
        string? url = null;
        string? postBody = null;
        string? sessionRead = null;
        string? sessionWrite = null;

        foreach (var argument in arguments)
        {
            if (argument.StartsWith("--url=", StringComparison.OrdinalIgnoreCase))
            {
                url = argument["--url=".Length..];
                continue;
            }

            if (argument.StartsWith("--post=", StringComparison.OrdinalIgnoreCase))
            {
                postBody = argument["--post=".Length..];
                continue;
            }

            if (argument.StartsWith("--post-from-file=", StringComparison.OrdinalIgnoreCase))
            {
                var filePath = argument["--post-from-file=".Length..];
                var fullPath = Path.GetFullPath(Path.Combine(testDirectory, filePath));
                postBody = File.ReadAllText(fullPath)
                    .Replace("\r\n", string.Empty, StringComparison.Ordinal)
                    .Replace("\n", string.Empty, StringComparison.Ordinal);
                continue;
            }

            if (argument.StartsWith("--session-file-to-read-from=", StringComparison.OrdinalIgnoreCase))
            {
                sessionRead = argument["--session-file-to-read-from=".Length..];
                continue;
            }

            if (argument.StartsWith("--session-file-to-write-to=", StringComparison.OrdinalIgnoreCase))
            {
                sessionWrite = argument["--session-file-to-write-to=".Length..];
            }
        }

        if (string.IsNullOrWhiteSpace(url))
        {
            throw new InvalidOperationException($"Cannot parse API command: {commandLine}");
        }

        return new CurlCommandRequest(
            url.Replace("%20", " ", StringComparison.Ordinal),
            postBody,
            sessionRead,
            sessionWrite);
    }

    internal static IReadOnlyList<string> SplitCommandLine(string commandLine)
    {
        var arguments = new List<string>();
        var current = new System.Text.StringBuilder();
        var inQuotes = false;

        for (var i = 0; i < commandLine.Length; i++)
        {
            var ch = commandLine[i];

            if (ch == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (char.IsWhiteSpace(ch) && !inQuotes)
            {
                if (current.Length > 0)
                {
                    arguments.Add(current.ToString());
                    current.Clear();
                }

                continue;
            }

            current.Append(ch);
        }

        if (current.Length > 0)
        {
            arguments.Add(current.ToString());
        }

        return arguments;
    }
}
