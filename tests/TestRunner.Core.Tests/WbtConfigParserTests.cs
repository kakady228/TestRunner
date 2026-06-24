using TestRunner.Core.Ui;

namespace TestRunner.Core.Tests;

public class WbtConfigParserTests
{
    [Fact]
    public void Parse_reads_base_and_pre_url()
    {
        var tempDirectory = CreateTempDirectory();
        var configPath = Path.Combine(tempDirectory, "test.wbt.txt");
        File.WriteAllText(configPath, "{ BaseUrl:\"http://retp.test/retp/admin-ui.php\", PreUrl:\"?test-mode\" }");

        var config = WbtConfigParser.Parse(configPath);

        Assert.Equal("http://retp.test/retp/admin-ui.php", config.BaseUrl);
        Assert.Equal("?test-mode", config.PreUrl);
    }

    [Fact]
    public void BuildUrl_combines_default_base_with_relative_pre_url()
    {
        var url = WbtConfigParser.BuildUrl(null, "admin-ui.php?test-mode", "http://retp.test/retp/");

        Assert.Equal("http://retp.test/retp/admin-ui.php?test-mode", url);
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "test-runner", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
