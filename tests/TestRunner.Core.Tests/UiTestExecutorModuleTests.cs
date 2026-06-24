using TestRunner.Abstractions;
using TestRunner.Core.Modules;

namespace TestRunner.Core.Tests;

public class UiTestExecutorModuleTests
{
    [Fact]
    public void CanExecute_returns_true_for_wbt_ui_test()
    {
        var module = new UiTestExecutorModule();
        var test = new TestScriptInfo(
            "std-flog",
            @"C:\tests\std-flog\test.itd.xml",
            @"C:\tests\std-flog",
            new Dictionary<string, string>(),
            [
                new TestStepInfo(
                    TestStepKind.ExecCheck,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["cmd"] = "wbt.exe -b test.wbt.txt -il=test.result.icd -pe",
                        ["out"] = "out.txt"
                    },
                    []),
                new TestStepInfo(
                    TestStepKind.Check,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["file"] = "test.icd"
                    },
                    [])
            ],
            null,
            null);

        Assert.True(module.CanExecute(test));
    }
}
