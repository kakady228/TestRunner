namespace TestRunner.Core.Execution;

internal static class ResultFilePaths
{
    public static (string ResultPath, string EtalonPath) FromOutput(string testDirectory, string outputRelativePath)
    {
        var outputFullPath = Path.GetFullPath(Path.Combine(testDirectory, outputRelativePath));
        var directory = Path.GetDirectoryName(outputFullPath)
            ?? throw new InvalidOperationException($"Cannot resolve directory for output path: {outputRelativePath}");

        var fileNameWithoutExtension = Path.GetFileNameWithoutExtension(outputFullPath);
        var extension = Path.GetExtension(outputFullPath);

        var resultPath = Path.Combine(directory, $"{fileNameWithoutExtension}.result{extension}");
        var etalonPath = Path.Combine(directory, $"{fileNameWithoutExtension}.etalon{extension}");
        return (resultPath, etalonPath);
    }
}
