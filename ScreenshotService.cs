using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace PhantomMotion;

public sealed record ScreenshotResult(byte[] PngBytes, string FilePath, int Width, int Height);

public static class ScreenshotService
{
    public static async Task<ScreenshotResult> CaptureAsync(CancellationToken token)
    {
        Rectangle bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? SystemInformation.SafeVirtualScreen;
        return await CaptureRegionAsync(bounds, token);
    }

    public static async Task<ScreenshotResult> CaptureRegionAsync(Rectangle bounds, CancellationToken token)
    {
        return await Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();
            if (bounds.Width < 2 || bounds.Height < 2)
                throw new ArgumentException("The capture region is too small.");
            using var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            byte[] bytes = stream.ToArray();

            string directory = Path.Combine(AppData.Root, "captures");
            Directory.CreateDirectory(directory);
            string path = Path.Combine(directory,
                "capture-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + ".png");
            File.WriteAllBytes(path, bytes);
            return new ScreenshotResult(bytes, path, bounds.Width, bounds.Height);
        }, token);
    }

    public static async Task<string> SmokeTest()
    {
        try
        {
            Rectangle bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ?? SystemInformation.SafeVirtualScreen;
            var result = await CaptureRegionAsync(bounds, CancellationToken.None);
            bool valid = result.PngBytes.Length > 8 && result.PngBytes[0] == 0x89 && result.PngBytes[1] == 'P';
            return valid
                ? $"PASS: visible screenshot capture produced a valid {bounds.Width}x{bounds.Height} PNG."
                : "FAIL: screenshot capture did not produce a PNG.";
        }
        catch (Exception ex)
        {
            return $"FAIL: {ex.Message}";
        }
    }

    public static async Task<string> RegionSmokeTest()
    {
        try
        {
            var result = await CaptureRegionAsync(new Rectangle(0, 0, 64, 64), CancellationToken.None);
            bool valid = result.PngBytes.Length > 8 && result.Width == 64 && result.Height == 64;
            return valid ? "PASS: region capture produced a valid 64x64 PNG." : "FAIL: region capture failed.";
        }
        catch (Exception ex)
        {
            return $"FAIL: {ex.Message}";
        }
    }

    private static class SystemInformation
    {
        public static Rectangle SafeVirtualScreen =>
            new((int)System.Windows.SystemParameters.VirtualScreenLeft,
                (int)System.Windows.SystemParameters.VirtualScreenTop,
                (int)System.Windows.SystemParameters.VirtualScreenWidth,
                (int)System.Windows.SystemParameters.VirtualScreenHeight);
    }
}
