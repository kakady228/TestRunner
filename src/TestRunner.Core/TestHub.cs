using System.Diagnostics;
using TestRunner.Abstractions;
using TestRunner.Abstractions.Hub;

namespace TestRunner.Core;

public sealed class TestHub : ITestHub
{
    private readonly IReadOnlyList<ITestExecutorModule> _modules;

    public TestHub(IEnumerable<ITestExecutorModule> modules)
    {
        _modules = modules.ToArray();
    }

    public Task<TestTreeNode> LoadTreeAsync(string rootItdPath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var builder = new Itd.ItdTreeBuilder();
        return Task.FromResult(builder.Load(rootItdPath));
    }

    public async Task<TestExecutionResult> RunTestAsync(
        TestScriptInfo test,
        ITestRunReporter reporter,
        CancellationToken cancellationToken = default)
    {
        var module = _modules.FirstOrDefault(item => item.CanExecute(test));
        if (module is null)
        {
            return new TestExecutionResult(
                TestRunStatus.Skipped,
                "No executor module registered for this test.",
                TimeSpan.Zero);
        }

        reporter.WriteLine($"Running with module: {module.DisplayName}");
        var stopwatch = Stopwatch.StartNew();

        try
        {
            var result = await module.ExecuteAsync(new TestExecutionRequest(test), reporter, cancellationToken);
            stopwatch.Stop();
            return result with { Duration = stopwatch.Elapsed };
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            reporter.WriteLine(ex.ToString());
            return new TestExecutionResult(TestRunStatus.Error, ex.Message, stopwatch.Elapsed);
        }
    }
}
