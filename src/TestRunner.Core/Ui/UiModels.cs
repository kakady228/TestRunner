namespace TestRunner.Core.Ui;

public sealed record UiTestOptions
{
    public string BaseUrl { get; init; } = "http://retp.test/retp/";

    public bool Headless { get; init; }

    public TimeSpan StepTimeout { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Allowed share of differing pixels when comparing screenshots with etalon.
    /// </summary>
    public double ScreenshotTolerancePercent { get; init; } = 10;
}

internal sealed record WbtConfig(
    string? BaseUrl,
    string? PreUrl,
    string? PreCall,
    bool UseIni);

internal enum WbtCommandKind
{
    ExecuteJavaScriptFromFile,
    JavaScriptWait,
    WaitClickText,
    WaitText,
    WaitTextDisappeared,
    ShotCheckPng,
    ShotHideClass,
    GotoWait,
    Sleep,
    Exit
}

internal sealed record WbtCommand(WbtCommandKind Kind, string Argument);
