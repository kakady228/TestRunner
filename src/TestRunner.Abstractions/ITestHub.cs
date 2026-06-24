using TestRunner.Abstractions.Hub;

namespace TestRunner.Abstractions;

public interface ITestHub
{
    Task<TestTreeNode> LoadTreeAsync(string rootItdPath, CancellationToken cancellationToken = default);

    Task<TestExecutionResult> RunTestAsync(
        TestScriptInfo test,
        ITestRunReporter reporter,
        CancellationToken cancellationToken = default);
}
