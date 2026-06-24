using System.Net;
using System.Text;
using TestRunner.Abstractions;
using TestRunner.Core.Execution;
using TestRunner.Core.Modules;

namespace TestRunner.Core.Tests;

public class ApiTestExecutorModuleTests
{
    [Fact]
    public async Task ExecuteAsync_writes_result_and_passes_when_response_matches_etalon()
    {
        var tempDirectory = CreateTempDirectory();
        var etalonPath = Path.Combine(tempDirectory, "sample.etalon.txt");
        await File.WriteAllTextAsync(etalonPath, "[{\"id\":1}]");

        var handler = new StubHttpMessageHandler("[{\"id\":1}]");
        var module = new ApiTestExecutorModule(new ApiHttpClient(handler));
        var test = new TestScriptInfo(
            "get",
            Path.Combine(tempDirectory, "tests.itd.xml"),
            tempDirectory,
            new Dictionary<string, string>(),
            [
                new TestStepInfo(
                    TestStepKind.ExecCheck,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["cmd"] = "curl-test.bat \"--url=http://example.test/api\"",
                        ["out"] = "sample.txt"
                    },
                    [])
            ],
            null,
            null);

        var lines = new List<string>();
        var result = await module.ExecuteAsync(
            new TestExecutionRequest(test),
            new CollectingReporter(lines),
            CancellationToken.None);

        Assert.Equal(TestRunStatus.Passed, result.Status);
        Assert.True(File.Exists(Path.Combine(tempDirectory, "sample.result.txt")));
        Assert.True(lines.Any(line => line.Contains("Response:", StringComparison.Ordinal)));
        Assert.Contains("[{\"id\":1}]", string.Join(Environment.NewLine, lines), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExecuteAsync_fails_when_response_differs_from_etalon()
    {
        var tempDirectory = CreateTempDirectory();
        await File.WriteAllTextAsync(Path.Combine(tempDirectory, "sample.etalon.txt"), "expected");

        var handler = new StubHttpMessageHandler("actual");
        var module = new ApiTestExecutorModule(new ApiHttpClient(handler));
        var test = new TestScriptInfo(
            "get",
            Path.Combine(tempDirectory, "tests.itd.xml"),
            tempDirectory,
            new Dictionary<string, string>(),
            [
                new TestStepInfo(
                    TestStepKind.ExecCheck,
                    new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                    {
                        ["cmd"] = "curl-test.bat \"--url=http://example.test/api\"",
                        ["out"] = "sample.txt"
                    },
                    [])
            ],
            null,
            null);

        var result = await module.ExecuteAsync(
            new TestExecutionRequest(test),
            new CollectingReporter([]),
            CancellationToken.None);

        Assert.Equal(TestRunStatus.Failed, result.Status);
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "test-runner", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class CollectingReporter(List<string> lines) : ITestRunReporter
    {
        public void WriteLine(string message) => lines.Add(message);
    }

    private sealed class StubHttpMessageHandler(string body) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(body, Encoding.UTF8, "application/json")
            });
        }
    }
}
