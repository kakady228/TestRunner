using TestRunner.Core.Execution;

namespace TestRunner.Core.Tests;

public class ResultFilePathsTests
{
    [Fact]
    public void FromOutput_builds_result_and_etalon_paths()
    {
        var testDirectory = Path.Combine(Path.GetTempPath(), "test-runner", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(testDirectory);

        var (resultPath, etalonPath) = ResultFilePaths.FromOutput(testDirectory, "etps.get.txt");

        Assert.EndsWith("etps.get.result.txt", resultPath, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("etps.get.etalon.txt", etalonPath, StringComparison.OrdinalIgnoreCase);
    }
}
