using System.Drawing;
using System.Drawing.Imaging;
using TestRunner.Core.Ui;

namespace TestRunner.Core.Tests;

public class UiScreenshotComparerTests
{
    [Fact]
    public void CompareFiles_passes_for_identical_images()
    {
        var tempDirectory = CreateTempDirectory();
        var resultPath = Path.Combine(tempDirectory, "shot.result.png");
        var etalonPath = Path.Combine(tempDirectory, "shot.etalon.png");
        SaveSolidImage(resultPath, 4, 4, Color.FromArgb(255, 120, 150, 180));
        SaveSolidImage(etalonPath, 4, 4, Color.FromArgb(255, 120, 150, 180));

        var passed = UiScreenshotComparer.CompareFiles(resultPath, etalonPath, 15, out var error, out var differencePercent);

        Assert.True(passed, error);
        Assert.Equal(0, differencePercent);
    }

    [Fact]
    public void CompareFiles_passes_when_difference_is_within_tolerance()
    {
        var tempDirectory = CreateTempDirectory();
        var resultPath = Path.Combine(tempDirectory, "shot.result.png");
        var etalonPath = Path.Combine(tempDirectory, "shot.etalon.png");

        using (var image = new Bitmap(10, 10))
        {
            FillSolid(image, Color.FromArgb(255, 100, 100, 100));
            image.SetPixel(0, 0, Color.White);
            image.Save(resultPath, ImageFormat.Png);
        }

        SaveSolidImage(etalonPath, 10, 10, Color.FromArgb(255, 100, 100, 100));

        var passed = UiScreenshotComparer.CompareFiles(resultPath, etalonPath, 15, out var error, out var differencePercent);

        Assert.True(passed, error);
        Assert.Equal(1, differencePercent);
    }

    [Fact]
    public void CompareFiles_fails_when_difference_exceeds_tolerance()
    {
        var tempDirectory = CreateTempDirectory();
        var resultPath = Path.Combine(tempDirectory, "shot.result.png");
        var etalonPath = Path.Combine(tempDirectory, "shot.etalon.png");

        SaveSolidImage(etalonPath, 10, 10, Color.FromArgb(255, 100, 100, 100));
        SaveSolidImage(resultPath, 10, 10, Color.White);

        var passed = UiScreenshotComparer.CompareFiles(resultPath, etalonPath, 15, out var error, out var differencePercent);

        Assert.False(passed);
        Assert.True(differencePercent > 10, error);
    }

    private static void SaveSolidImage(string path, int width, int height, Color color)
    {
        using var image = new Bitmap(width, height);
        FillSolid(image, color);
        image.Save(path, ImageFormat.Png);
    }

    private static void FillSolid(Bitmap image, Color color)
    {
        for (var y = 0; y < image.Height; y++)
        {
            for (var x = 0; x < image.Width; x++)
            {
                image.SetPixel(x, y, color);
            }
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "test-runner", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
