using TestRunner.Core;
using TestRunner.Core.Modules;

namespace TestRunner.Core.Tests;

public class ItdTreeBuilderTests
{
    private readonly TestHub _hub = new([new StubTestExecutorModule()]);

    [Fact]
    public async Task LoadTreeAsync_builds_package_links_and_inline_tests()
    {
        var rootPath = GetTestDataPath("root", "tests.itd.xml");
        var tree = await _hub.LoadTreeAsync(rootPath);

        var package = Assert.IsType<Abstractions.Hub.TestTreeNode.Package>(tree);
        Assert.Equal("srv", package.Name);
        Assert.Equal(3, package.Children.Count);

        var uiPackage = Assert.IsType<Abstractions.Hub.TestTreeNode.Package>(package.Children[2]);
        Assert.Equal("ui-cases", uiPackage.Name);

        var uiTest = Assert.IsType<Abstractions.Hub.TestTreeNode.Test>(
            uiPackage.Children.Single(item => item.Name == "000test-ui"));
        Assert.Contains(uiTest.Script.Steps, step => step.Kind == Abstractions.TestStepKind.ExecCheck);
    }

    [Fact]
    public async Task LoadTreeAsync_resolves_parameters_with_test_dir()
    {
        var rootPath = GetTestDataPath("root", "api", "tests.itd.xml");
        var tree = await _hub.LoadTreeAsync(rootPath);
        var package = Assert.IsType<Abstractions.Hub.TestTreeNode.Package>(tree);
        var test = Assert.IsType<Abstractions.Hub.TestTreeNode.Test>(package.Children[0]);

        Assert.True(test.Script.Parameters.ContainsKey("test_dir"));
        Assert.Contains("api", test.Script.Parameters["test_dir"], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("curl-test.bat", test.Script.Parameters["test_exe"], StringComparison.OrdinalIgnoreCase);
    }

    private static string GetTestDataPath(params string[] parts)
    {
        var root = Path.Combine(AppContext.BaseDirectory, "TestData");
        return Path.GetFullPath(Path.Combine(root, Path.Combine(parts)));
    }
}
