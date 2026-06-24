using TestRunner.Abstractions;

namespace TestRunner.Core.Modules;

public sealed class StubTestExecutorModule : ITestExecutorModule
{
    public string Id => "stub";

    public string DisplayName => "Stub executor";

    public bool CanExecute(TestScriptInfo test) => false;

    public Task<TestExecutionResult> ExecuteAsync(
        TestExecutionRequest request,
        ITestRunReporter reporter,
        CancellationToken cancellationToken)
    {
        reporter.WriteLine($"Test '{request.Test.Name}' is not executable yet.");
        reporter.WriteLine($"Source: {request.Test.SourcePath}");
        reporter.WriteLine($"Steps: {request.Test.Steps.Count}");

        foreach (var step in request.Test.Steps)
        {
            reporter.WriteLine($"  - {step.Kind}");
        }

        return Task.FromResult(new TestExecutionResult(
            TestRunStatus.Skipped,
            "Execution modules for API, UI and unit tests are not implemented yet.",
            TimeSpan.Zero));
    }
}
