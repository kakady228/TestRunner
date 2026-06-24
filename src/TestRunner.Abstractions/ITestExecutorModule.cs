namespace TestRunner.Abstractions;

public interface ITestExecutorModule
{
    string Id { get; }

    string DisplayName { get; }

    bool CanExecute(TestScriptInfo test);

    Task<TestExecutionResult> ExecuteAsync(
        TestExecutionRequest request,
        ITestRunReporter reporter,
        CancellationToken cancellationToken);
}
