using System.Drawing;
using System.Drawing.Imaging;
using System.IO;

namespace PhantomMotion;

public sealed record ScreenshotResult(byte[] PngBytes, string FilePath, int Width, int Height);

public static class ScreenshotService
{
    public static async Task<ScreenshotResult> CaptureAsync(CancellationToken token)
    {
        return await Task.Run(() =>
        {
            token.ThrowIfCancellationRequested();
            Rectangle bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ??
                               SystemInformation.SafeVirtualScreen;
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

    public static string SmokeTest()
    {
        try
        {
            Rectangle bounds = System.Windows.Forms.Screen.PrimaryScreen?.Bounds ??
                               SystemInformation.SafeVirtualScreen;
            using var bitmap = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            byte[] png = stream.ToArray();
            bool valid = png.Length > 8 && png[0] == 0x89 && png[1] == 'P' && png[2] == 'N' && png[3] == 'G';
            return valid
                ? $"PASS: visible screenshot capture produced a valid {bounds.Width}x{bounds.Height} PNG."
                : "FAIL: screenshot capture did not produce a PNG.";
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
