using System.Diagnostics;
using OpenQA.Selenium;
using OpenQA.Selenium.Chrome;
using OpenQA.Selenium.Support.UI;
using TestRunner.Abstractions;
using TestRunner.Core.Execution;
using TestRunner.Core.Itd;

namespace TestRunner.Core.Ui;

internal sealed class WbtScriptRunner : IDisposable
{
    private readonly IWebDriver _driver;
    private readonly WebDriverWait _wait;
    private readonly string _testDirectory;
    private readonly string _defaultBaseUrl;
    private readonly UiTestOptions _options;
    private string? _configuredBaseUrl;
    private readonly List<string> _log = [];
    private readonly List<string> _checkedScreenshots = [];

    public WbtScriptRunner(string testDirectory, UiTestOptions options)
    {
        _testDirectory = testDirectory;
        _defaultBaseUrl = options.BaseUrl;
        _options = options;
        _driver = CreateDriver(options);
        _wait = new WebDriverWait(_driver, options.StepTimeout);
    }

    public IReadOnlyList<string> Log => _log;

    public IReadOnlyList<string> CheckedScreenshots => _checkedScreenshots;

    public async Task RunAsync(
        WbtConfig config,
        IReadOnlyList<WbtCommand> commands,
        ITestRunReporter reporter,
        CancellationToken cancellationToken)
    {
        _configuredBaseUrl = config.BaseUrl;

        if (!string.IsNullOrWhiteSpace(config.PreCall))
        {
            var preCall = ItdParameterResolver.Expand(config.PreCall, BuildParameterContext());
            await RunPreCallAsync(preCall, reporter, cancellationToken);
        }

        var initialUrl = WbtConfigParser.BuildUrl(config.BaseUrl, config.PreUrl, _defaultBaseUrl);
        Navigate(initialUrl, config.PreUrl ?? initialUrl);

        foreach (var command in commands)
        {
            cancellationToken.ThrowIfCancellationRequested();

            switch (command.Kind)
            {
                case WbtCommandKind.Exit:
                    LogLine("exit");
                    return;

                case WbtCommandKind.ExecuteJavaScriptFromFile:
                    await ExecuteJavaScriptFromFileAsync(command.Argument, reporter);
                    break;

                case WbtCommandKind.JavaScriptWait:
                    WaitJavaScript(command.Argument);
                    break;

                case WbtCommandKind.WaitClickText:
                    WaitClickText(command.Argument);
                    break;

                case WbtCommandKind.WaitText:
                    WaitText(command.Argument, mustExist: true);
                    break;

                case WbtCommandKind.WaitTextDisappeared:
                    WaitText(command.Argument, mustExist: false);
                    break;

                case WbtCommandKind.ShotCheckPng:
                    await ShotCheckPngAsync(command.Argument, reporter);
                    break;

                case WbtCommandKind.ShotHideClass:
                    HideClass(command.Argument);
                    break;

                case WbtCommandKind.GotoWait:
                {
                    var targetUrl = WbtConfigParser.BuildUrl(_configuredBaseUrl, command.Argument, _defaultBaseUrl);
                    Navigate(targetUrl, command.Argument);
                    break;
                }

                case WbtCommandKind.Sleep:
                    await Task.Delay(int.Parse(command.Argument), cancellationToken);
                    break;
            }
        }
    }

    public void Dispose()
    {
        _driver.Quit();
        _driver.Dispose();
    }

    private static IWebDriver CreateDriver(UiTestOptions options)
    {
        var chromeOptions = new ChromeOptions();
        chromeOptions.AddArgument("--window-size=1280,1024");
        chromeOptions.AddArgument("--disable-gpu");
        chromeOptions.AddArgument("--hide-scrollbars");

        if (options.Headless)
        {
            chromeOptions.AddArgument("--headless=new");
        }

        return new ChromeDriver(chromeOptions);
    }

    private Dictionary<string, string> BuildParameterContext()
    {
        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["test_dir"] = EnsureTrailingSeparator(_testDirectory)
        };
    }

    private static string EnsureTrailingSeparator(string path)
    {
        if (string.IsNullOrEmpty(path))
        {
            return path;
        }

        return path.EndsWith(Path.DirectorySeparatorChar) || path.EndsWith(Path.AltDirectorySeparatorChar)
            ? path
            : path + Path.DirectorySeparatorChar;
    }

    private async Task RunPreCallAsync(string preCall, ITestRunReporter reporter, CancellationToken cancellationToken)
    {
        reporter.WriteLine($"PreCall: {preCall}");
        var workingDirectory = Path.GetDirectoryName(preCall) ?? _testDirectory;

        using var process = new Process();
        process.StartInfo = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c \"{preCall}\"",
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        process.Start();
        var stdout = await process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = await process.StandardError.ReadToEndAsync(cancellationToken);
        await process.WaitForExitAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(stdout))
        {
            reporter.WriteLine(stdout.TrimEnd());
        }

        if (!string.IsNullOrWhiteSpace(stderr))
        {
            reporter.WriteLine(stderr.TrimEnd());
        }

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"PreCall failed with exit code {process.ExitCode}: {preCall}");
        }
    }

    private void Navigate(string url, string? logUrl = null)
    {
        LogLine($"navigate to \"{logUrl ?? url}\"");
        _driver.Navigate().GoToUrl(url);
        WaitForDocumentReady();
        LogLine("web document completed");
    }

    private void WaitForDocumentReady()
    {
        _wait.Until(driver =>
        {
            var state = ((IJavaScriptExecutor)driver).ExecuteScript("return document.readyState")?.ToString();
            return string.Equals(state, "complete", StringComparison.OrdinalIgnoreCase);
        });
    }

    private async Task ExecuteJavaScriptFromFileAsync(string relativePath, ITestRunReporter reporter)
    {
        var scriptPath = Path.GetFullPath(Path.Combine(_testDirectory, relativePath));
        LogLine($"start javascript from file \"{relativePath}\"");
        reporter.WriteLine($"Inject JS: {scriptPath}");

        var script = await File.ReadAllTextAsync(scriptPath);
        ((IJavaScriptExecutor)_driver).ExecuteScript(script);
        LogLine($"stop javascript from file \"{relativePath}\"");
    }

    private void WaitJavaScript(string expression)
    {
        LogLine($"jw:  {expression}");
        _wait.Until(driver =>
        {
            var result = ((IJavaScriptExecutor)driver).ExecuteScript($"return ({expression});");
            return result is bool boolResult ? boolResult : result is not null && !Equals(result, false);
        });
        LogLine("ok");
    }

    private void WaitClickText(string text)
    {
        _wait.Until(driver => ClickByText(driver, text));
        LogLine($"text \"{text}\" is clicked");
    }

    private static bool ClickByText(IWebDriver driver, string text)
    {
        return ((IJavaScriptExecutor)driver).ExecuteScript(
            """
            const expected = arguments[0].toLowerCase();
            const tags = ['a', 'button', 'input', 'span', 'div', 'li', 'td', 'label', 'th', 'p'];
            for (const tag of tags) {
                const elements = document.getElementsByTagName(tag);
                for (const element of elements) {
                    if (element.offsetParent === null && tag !== 'a' && tag !== 'button') {
                        continue;
                    }
                    const content = (element.innerText || element.textContent || '').toLowerCase();
                    if (content.includes(expected)) {
                        element.scrollIntoView({ block: 'center', inline: 'nearest' });
                        element.click();
                        return true;
                    }
                }
            }
            return false;
            """,
            text) is true;
    }

    private void WaitText(string text, bool mustExist)
    {
        if (mustExist)
        {
            _wait.Until(driver => PageContainsText(driver, text));
            LogLine($"text \"{text}\" is present");
            return;
        }

        _wait.Until(driver => !PageContainsText(driver, text));
        LogLine($"text \"{text}\" is not present");
    }

    private async Task ShotCheckPngAsync(string relativePath, ITestRunReporter reporter)
    {
        LogLine($"shot \"{relativePath}\"");
        LogLine("pre check screenshot");

        await Task.Delay(300);
        var (resultPath, _) = ResultFilePaths.FromOutput(_testDirectory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(resultPath)!);

        var screenshot = ((ITakesScreenshot)_driver).GetScreenshot();
        await File.WriteAllBytesAsync(resultPath, screenshot.AsByteArray);

        reporter.WriteLine($"Screenshot saved: {resultPath}");

        if (!UiScreenshotComparer.Compare(
                _testDirectory,
                relativePath,
                _options.ScreenshotTolerancePercent,
                out var error,
                out var differencePercent))
        {
            throw new InvalidOperationException(error);
        }

        _checkedScreenshots.Add(ToManifestRelativePath(relativePath));
        reporter.WriteLine(
            $"Screenshot matched etalon for {relativePath} (difference {differencePercent:F2}%, tolerance {_options.ScreenshotTolerancePercent:F2}%)");
    }

    private string ToManifestRelativePath(string screenshotRelativePath)
    {
        var (resultPath, _) = ResultFilePaths.FromOutput(_testDirectory, screenshotRelativePath);
        var resultRelative = Path.GetRelativePath(_testDirectory, resultPath);
        return resultRelative.Replace('/', '\\');
    }

    private void HideClass(string className)
    {
        ((IJavaScriptExecutor)_driver).ExecuteScript(
            """
            const className = arguments[0];
            document.querySelectorAll('.' + className).forEach(element => {
                element.style.visibility = 'hidden';
            });
            """,
            className);
    }

    private static bool PageContainsText(IWebDriver driver, string text)
    {
        return ((IJavaScriptExecutor)driver).ExecuteScript(
            """
            const expected = arguments[0].toLowerCase();
            return (document.body && (document.body.innerText || '').toLowerCase().includes(expected)) === true;
            """,
            text) is true;
    }

    private void LogLine(string line)
    {
        _log.Add(line);
    }
}
