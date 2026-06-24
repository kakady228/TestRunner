using System.Diagnostics;
using TestRunner.Abstractions;
using TestRunner.Core.Execution;

namespace TestRunner.Core.Modules;

public sealed class ApiTestExecutorModule : ITestExecutorModule
{
    private readonly ApiHttpClient _httpClient;

    public ApiTestExecutorModule()
        : this(new ApiHttpClient())
    {
    }

    internal ApiTestExecutorModule(ApiHttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public string Id => "api";

    public string DisplayName => "API tests";

    public bool CanExecute(TestScriptInfo test)
    {
        return test.Steps.Any(IsApiExecCheckStep);
    }

    public async Task<TestExecutionResult> ExecuteAsync(
        TestExecutionRequest request,
        ITestRunReporter reporter,
        CancellationToken cancellationToken)
    {
        var test = request.Test;
        var stopwatch = Stopwatch.StartNew();

        foreach (var step in test.Steps)
        {
            cancellationToken.ThrowIfCancellationRequested();

            switch (step.Kind)
            {
                case TestStepKind.ExecCheck:
                {
                    var stepResult = await ExecuteExecCheckAsync(test, step, reporter, cancellationToken);
                    if (stepResult.Status != TestRunStatus.Passed)
                    {
                        stopwatch.Stop();
                        return stepResult with { Duration = stopwatch.Elapsed };
                    }

                    break;
                }

                case TestStepKind.CallTemplate:
                    reporter.WriteLine($"Skip template: {step.Attributes.GetValueOrDefault("name")}");
                    break;

                default:
                    stopwatch.Stop();
                    return new TestExecutionResult(
                        TestRunStatus.Skipped,
                        $"Unsupported step for API module: {step.Kind}",
                        stopwatch.Elapsed);
            }
        }

        stopwatch.Stop();
        return new TestExecutionResult(TestRunStatus.Passed, "All API checks passed.", stopwatch.Elapsed);
    }

    private async Task<TestExecutionResult> ExecuteExecCheckAsync(
        TestScriptInfo test,
        TestStepInfo step,
        ITestRunReporter reporter,
        CancellationToken cancellationToken)
    {
        var cmd = Expand(step.Attributes.GetValueOrDefault("cmd") ?? string.Empty, test.Parameters);
        var outputName = Expand(step.Attributes.GetValueOrDefault("out") ?? string.Empty, test.Parameters);

        if (string.IsNullOrWhiteSpace(cmd) || string.IsNullOrWhiteSpace(outputName))
        {
            return new TestExecutionResult(
                TestRunStatus.Error,
                "exec_check requires cmd and out.",
                TimeSpan.Zero);
        }

        var curlRequest = CurlCommandParser.Parse(cmd, test.TestDirectory);
        reporter.WriteLine($"URL: {curlRequest.Url}");

        var responseBody = await _httpClient.ExecuteAsync(curlRequest, test.TestDirectory, cancellationToken);
        WriteResponsePreview(reporter, responseBody);

        var (resultPath, etalonPath) = ResultFilePaths.FromOutput(test.TestDirectory, outputName);
        Directory.CreateDirectory(Path.GetDirectoryName(resultPath)!);
        await File.WriteAllTextAsync(resultPath, responseBody, cancellationToken);
        reporter.WriteLine($"Result file: {resultPath}");

        if (!File.Exists(etalonPath))
        {
            return new TestExecutionResult(
                TestRunStatus.Failed,
                $"Etalon file not found: {etalonPath}",
                TimeSpan.Zero);
        }

        var etalonText = await File.ReadAllTextAsync(etalonPath, cancellationToken);
        if (!TextEtalonComparer.AreEqual(etalonText, responseBody, out var diffSummary))
        {
            reporter.WriteLine(diffSummary);
            return new TestExecutionResult(
                TestRunStatus.Failed,
                $"Result differs from etalon: {etalonPath}",
                TimeSpan.Zero);
        }

        reporter.WriteLine($"Matched etalon: {etalonPath}");
        return new TestExecutionResult(TestRunStatus.Passed, "Response matches etalon.", TimeSpan.Zero);
    }

    private static bool IsApiExecCheckStep(TestStepInfo step)
    {
        if (step.Kind != TestStepKind.ExecCheck)
        {
            return false;
        }

        var cmd = step.Attributes.GetValueOrDefault("cmd") ?? string.Empty;
        return cmd.Contains("--url=", StringComparison.OrdinalIgnoreCase)
            || cmd.Contains("curl-test", StringComparison.OrdinalIgnoreCase);
    }

    private static string Expand(string value, IReadOnlyDictionary<string, string> parameters)
    {
        return Itd.ItdParameterResolver.Expand(value, parameters);
    }

    private static void WriteResponsePreview(ITestRunReporter reporter, string responseBody)
    {
        reporter.WriteLine("Response:");
        const int maxLines = 40;
        using var reader = new StringReader(responseBody);
        var lineCount = 0;

        while (reader.ReadLine() is { } line)
        {
            lineCount++;
            if (lineCount > maxLines)
            {
                reporter.WriteLine("... (response truncated)");
                break;
            }

            reporter.WriteLine(line);
        }

        if (lineCount == 0)
        {
            reporter.WriteLine("(empty response)");
        }
    }
}
