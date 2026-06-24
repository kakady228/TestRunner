namespace TestRunner.Core.Ui;

internal static class WbtScriptParser
{
    public static IReadOnlyList<WbtCommand> Parse(string scriptPath)
    {
        var commands = new List<WbtCommand>();

        foreach (var rawLine in File.ReadAllLines(scriptPath))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            commands.Add(ParseLine(line));
        }

        return commands;
    }

    private static WbtCommand ParseLine(string line)
    {
        var spaceIndex = line.IndexOf(' ');
        if (spaceIndex < 0)
        {
            return MapCommand(line, string.Empty);
        }

        var commandName = line[..spaceIndex];
        var argument = ParseArgument(line[(spaceIndex + 1)..].Trim());
        return MapCommand(commandName, argument);
    }

    private static string ParseArgument(string value)
    {
        if (value.Length >= 2 && value[0] == '"' && value[^1] == '"')
        {
            return value[1..^1];
        }

        return value;
    }

    private static WbtCommand MapCommand(string commandName, string argument)
    {
        var kind = commandName.ToLowerInvariant() switch
        {
            "execute_javascript_from_file" => WbtCommandKind.ExecuteJavaScriptFromFile,
            "jw" => WbtCommandKind.JavaScriptWait,
            "wait_click_text" => WbtCommandKind.WaitClickText,
            "wait_text" => WbtCommandKind.WaitText,
            "wait_text_disappeared" => WbtCommandKind.WaitTextDisappeared,
            "shot_check_png" => WbtCommandKind.ShotCheckPng,
            "shot_hide_class" => WbtCommandKind.ShotHideClass,
            "goto_wait" => WbtCommandKind.GotoWait,
            "sleep" => WbtCommandKind.Sleep,
            "exit" => WbtCommandKind.Exit,
            _ => throw new NotSupportedException($"Unsupported WBT command: {commandName}")
        };

        return new WbtCommand(kind, argument);
    }
}
