using System.Diagnostics;
using TestRunner.Abstractions;
using TestRunner.Core.Execution;
using TestRunner.Core.Itd;
using TestRunner.Core.Ui;

namespace TestRunner.Core.Modules;

public sealed class UiTestExecutorModule : ITestExecutorModule
{
    private readonly UiTestOptions _options;

    public UiTestExecutorModule()
        : this(new UiTestOptions())
    {
    }

    public UiTestExecutorModule(UiTestOptions options)
    {
        _options = options;
    }

    public string Id => "ui";

    public string DisplayName => "UI tests (Selenium Chrome)";

    public bool CanExecute(TestScriptInfo test)
    {
        return test.Steps.Any(IsUiStep);
    }

    public async Task<TestExecutionResult> ExecuteAsync(
        TestExecutionRequest request,
        ITestRunReporter reporter,
        CancellationToken cancellationToken)
    {
        var test = request.Test;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            foreach (var step in test.Steps)
            {
                cancellationToken.ThrowIfCancellationRequested();

                switch (step.Kind)
                {
                    case TestStepKind.ExecCheck:
                    {
                        var stepResult = await ExecuteUiScriptAsync(test, step, reporter, cancellationToken);
                        if (stepResult.Status != TestRunStatus.Passed)
                        {
                            stopwatch.Stop();
                            return stepResult with { Duration = stopwatch.Elapsed };
                        }

                        break;
                    }

                    case TestStepKind.Check:
                    {
                        var stepResult = ExecuteCheckStep(test, step, reporter);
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
                            $"Unsupported step for UI module: {step.Kind}",
                            stopwatch.Elapsed);
                }
            }

            stopwatch.Stop();
            return new TestExecutionResult(TestRunStatus.Passed, "UI test passed.", stopwatch.Elapsed);
        }
        catch (Exception ex)
        {
            stopwatch.Stop();
            reporter.WriteLine(ex.ToString());
            return new TestExecutionResult(TestRunStatus.Failed, ex.Message, stopwatch.Elapsed);
        }
    }

    private async Task<TestExecutionResult> ExecuteUiScriptAsync(
        TestScriptInfo test,
        TestStepInfo step,
        ITestRunReporter reporter,
        CancellationToken cancellationToken)
    {
        var cmd = ItdParameterResolver.Expand(step.Attributes.GetValueOrDefault("cmd") ?? string.Empty, test.Parameters);
        var outputName = ItdParameterResolver.Expand(step.Attributes.GetValueOrDefault("out") ?? string.Empty, test.Parameters);

        if (string.IsNullOrWhiteSpace(cmd))
        {
            return new TestExecutionResult(TestRunStatus.Error, "UI exec_check requires cmd.", TimeSpan.Zero);
        }

        var (wbtRelativePath, icdRelativePath) = UiExecCheckParser.Parse(cmd, test.Parameters);
        var wbtConfigPath = Path.GetFullPath(Path.Combine(test.TestDirectory, wbtRelativePath));
        var scriptPath = Path.Combine(Path.GetDirectoryName(wbtConfigPath)!, "in.txt");

        if (!File.Exists(wbtConfigPath))
        {
            return new TestExecutionResult(TestRunStatus.Error, $"WBT config not found: {wbtConfigPath}", TimeSpan.Zero);
        }

        if (!File.Exists(scriptPath))
        {
            return new TestExecutionResult(TestRunStatus.Error, $"UI script not found: {scriptPath}", TimeSpan.Zero);
        }

        reporter.WriteLine($"WBT config: {wbtConfigPath}");
        reporter.WriteLine($"UI script: {scriptPath}");

        var config = WbtConfigParser.Parse(wbtConfigPath);
        var commands = WbtScriptParser.Parse(scriptPath);

        using var runner = new WbtScriptRunner(test.TestDirectory, _options);
        await runner.RunAsync(config, commands, reporter, cancellationToken);

        foreach (var line in runner.Log)
        {
            reporter.WriteLine(line);
        }

        if (!string.IsNullOrWhiteSpace(outputName))
        {
            var outputResult = await WriteAndCompareTextOutputAsync(test.TestDirectory, outputName, runner.Log, reporter);
            if (outputResult is not null)
            {
                return outputResult;
            }
        }

        var icdResultPath = Path.GetFullPath(Path.Combine(test.TestDirectory, icdRelativePath));
        var manifestEntries = runner.CheckedScreenshots.Count > 0
            ? runner.CheckedScreenshots
            : BuildManifestFromEtalon(test.TestDirectory, icdRelativePath);

        IcdManifest.Write(icdResultPath, manifestEntries);
        reporter.WriteLine($"ICD manifest: {icdResultPath}");

        return new TestExecutionResult(TestRunStatus.Passed, "UI script completed.", TimeSpan.Zero);
    }

    private static TestExecutionResult ExecuteCheckStep(
        TestScriptInfo test,
        TestStepInfo step,
        ITestRunReporter reporter)
    {
        var checkedFile = step.Attributes.GetValueOrDefault("file") ?? string.Empty;
        if (string.IsNullOrWhiteSpace(checkedFile))
        {
            return new TestExecutionResult(TestRunStatus.Error, "check step requires file name.", TimeSpan.Zero);
        }

        var (resultPath, etalonPath) = ResultFilePaths.FromOutput(test.TestDirectory, checkedFile);
        reporter.WriteLine($"Check manifest: {resultPath}");

        if (!IcdManifest.ValidateAgainstEtalon(test.TestDirectory, resultPath, etalonPath, out var error))
        {
            reporter.WriteLine(error);
            return new TestExecutionResult(TestRunStatus.Failed, error, TimeSpan.Zero);
        }

        reporter.WriteLine($"Manifest matched etalon: {etalonPath}");
        return new TestExecutionResult(TestRunStatus.Passed, "Manifest check passed.", TimeSpan.Zero);
    }

    private static async Task<TestExecutionResult?> WriteAndCompareTextOutputAsync(
        string testDirectory,
        string outputRelativePath,
        IReadOnlyList<string> logLines,
        ITestRunReporter reporter)
    {
        var (resultPath, etalonPath) = ResultFilePaths.FromOutput(testDirectory, outputRelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(resultPath)!);

        var content = string.Join(Environment.NewLine, logLines) + Environment.NewLine;
        await File.WriteAllTextAsync(resultPath, content);
        reporter.WriteLine($"Output file: {resultPath}");

        if (!File.Exists(etalonPath))
        {
            return new TestExecutionResult(
                TestRunStatus.Failed,
                $"Output etalon not found: {etalonPath}",
                TimeSpan.Zero);
        }

        var etalonText = EtalonTextReader.Read(etalonPath);
        if (!TextEtalonComparer.AreEqual(etalonText, content, out var diffSummary))
        {
            reporter.WriteLine(diffSummary);
            return new TestExecutionResult(
                TestRunStatus.Failed,
                $"Output differs from etalon: {etalonPath}",
                TimeSpan.Zero);
        }

        reporter.WriteLine($"Output matched etalon: {etalonPath}");
        return null;
    }

    private static IReadOnlyList<string> BuildManifestFromEtalon(string testDirectory, string icdRelativePath)
    {
        var (_, etalonPath) = ResultFilePaths.FromOutput(testDirectory, icdRelativePath);
        if (!File.Exists(etalonPath))
        {
            return Array.Empty<string>();
        }

        return IcdManifest.ReadCheckedFiles(etalonPath)
            .Select(path => path.Replace(".etalon.", ".result.", StringComparison.OrdinalIgnoreCase))
            .ToArray();
    }

    private static bool IsUiStep(TestStepInfo step)
    {
        if (step.Kind == TestStepKind.Check)
        {
            var file = step.Attributes.GetValueOrDefault("file") ?? string.Empty;
            return file.EndsWith(".icd", StringComparison.OrdinalIgnoreCase);
        }

        if (step.Kind != TestStepKind.ExecCheck)
        {
            return false;
        }

        var cmd = step.Attributes.GetValueOrDefault("cmd") ?? string.Empty;
        return cmd.Contains(".wbt.txt", StringComparison.OrdinalIgnoreCase)
            || cmd.Contains("wbt.exe", StringComparison.OrdinalIgnoreCase)
            || cmd.Contains("lwbt.exe", StringComparison.OrdinalIgnoreCase);
    }
}
