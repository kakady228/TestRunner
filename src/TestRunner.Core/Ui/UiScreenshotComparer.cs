using System.Drawing;
using System.Text;
using TestRunner.Core.Execution;

namespace TestRunner.Core.Ui;

internal static class UiScreenshotComparer
{
    private const int PerPixelChannelTolerance = 2;

    public static bool Compare(
        string testDirectory,
        string screenshotRelativePath,
        double tolerancePercent,
        out string error,
        out double differencePercent)
    {
        var (resultPath, etalonPath) = ResultFilePaths.FromOutput(testDirectory, screenshotRelativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(resultPath)!);

        if (!File.Exists(etalonPath))
        {
            differencePercent = 100;
            error = $"Screenshot etalon not found: {etalonPath}";
            return false;
        }

        if (!File.Exists(resultPath))
        {
            differencePercent = 100;
            error = $"Screenshot result not found: {resultPath}";
            return false;
        }

        return CompareFiles(resultPath, etalonPath, tolerancePercent, out error, out differencePercent);
    }

    public static bool CompareFiles(
        string resultPath,
        string etalonPath,
        double tolerancePercent,
        out string error,
        out double differencePercent)
    {
        using var resultImage = new Bitmap(resultPath);
        using var etalonImage = new Bitmap(etalonPath);

        if (resultImage.Width != etalonImage.Width || resultImage.Height != etalonImage.Height)
        {
            differencePercent = 100;
            error =
                $"Screenshot size differs from etalon.{Environment.NewLine}" +
                $"Result: {resultImage.Width}x{resultImage.Height}{Environment.NewLine}" +
                $"Etalon: {etalonImage.Width}x{etalonImage.Height}";
            return false;
        }

        var differentPixels = 0;
        var totalPixels = resultImage.Width * resultImage.Height;

        for (var y = 0; y < resultImage.Height; y++)
        {
            for (var x = 0; x < resultImage.Width; x++)
            {
                var resultPixel = resultImage.GetPixel(x, y);
                var etalonPixel = etalonImage.GetPixel(x, y);

                if (IsDifferentPixel(resultPixel, etalonPixel))
                {
                    differentPixels++;
                }
            }
        }

        differencePercent = totalPixels == 0 ? 0 : differentPixels * 100.0 / totalPixels;

        if (differencePercent <= tolerancePercent)
        {
            error = string.Empty;
            return true;
        }

        error =
            $"Screenshot difference {differencePercent:F2}% exceeds tolerance {tolerancePercent:F2}%.{Environment.NewLine}" +
            $"Result: {resultPath}{Environment.NewLine}" +
            $"Etalon: {etalonPath}";
        return false;
    }

    private static bool IsDifferentPixel(Color left, Color right)
    {
        return Math.Abs(left.R - right.R) > PerPixelChannelTolerance
            || Math.Abs(left.G - right.G) > PerPixelChannelTolerance
            || Math.Abs(left.B - right.B) > PerPixelChannelTolerance
            || Math.Abs(left.A - right.A) > PerPixelChannelTolerance;
    }
}

internal static class EtalonTextReader
{
    public static string Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            return Encoding.UTF8.GetString(bytes);
        }

        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        return Encoding.GetEncoding(1251).GetString(bytes);
    }
}
