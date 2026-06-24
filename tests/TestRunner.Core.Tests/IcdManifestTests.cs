using TestRunner.Core.Ui;

namespace TestRunner.Core.Tests;

public class IcdManifestTests
{
    [Fact]
    public void ValidateAgainstEtalon_accepts_matching_result_manifest()
    {
        var tempDirectory = CreateTempDirectory();
        var shotsDirectory = Path.Combine(tempDirectory, "shots");
        Directory.CreateDirectory(shotsDirectory);

        File.WriteAllBytes(Path.Combine(shotsDirectory, "page.result.png"), [1, 2, 3]);

        var etalonManifest = Path.Combine(tempDirectory, "test.etalon.icd");
        var resultManifest = Path.Combine(tempDirectory, "test.result.icd");

        IcdManifest.Write(etalonManifest, ["shots\\page.etalon.png"]);
        IcdManifest.Write(resultManifest, ["shots\\page.result.png"]);

        var valid = IcdManifest.ValidateAgainstEtalon(tempDirectory, resultManifest, etalonManifest, out var error);

        Assert.True(valid, error);
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "test-runner", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
