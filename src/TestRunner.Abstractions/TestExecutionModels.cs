namespace TestRunner.Abstractions;

public enum TestRunStatus
{
    Pending,
    Running,
    Passed,
    Failed,
    Skipped,
    Error
}

public enum TestStepKind
{
    Unknown,
    CallTemplate,
    ExecCheck,
    MySql,
    Check,
    Echo,
    SetProperty,
    IfPropertyNotEqual
}

public sealed record TestStepInfo(
    TestStepKind Kind,
    IReadOnlyDictionary<string, string> Attributes,
    IReadOnlyList<TestStepInfo> Children);

public sealed record TestScriptInfo(
    string Name,
    string SourcePath,
    string TestDirectory,
    IReadOnlyDictionary<string, string> Parameters,
    IReadOnlyList<TestStepInfo> Steps,
    TestScriptInfo? OnStartTerminal,
    TestScriptInfo? OnStopTerminal);

public sealed record TestExecutionRequest(TestScriptInfo Test);

public sealed record TestExecutionResult(
    TestRunStatus Status,
    string Message,
    TimeSpan Duration);
