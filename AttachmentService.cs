using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text;

namespace PhantomMotion;

public sealed record AttachmentItem(string FileName, byte[]? ImagePng, string? TextContent, long Size)
{
    public string DisplayName => ImagePng is not null ? $"🖼 {FileName}" : $"📄 {FileName}";
}

public static class AttachmentService
{
    private static readonly HashSet<string> ImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".bmp"
    };

    private static readonly HashSet<string> TextExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".txt", ".md", ".cs", ".js", ".ts", ".tsx", ".jsx", ".json", ".xml", ".yml", ".yaml",
        ".html", ".css", ".py", ".java", ".c", ".cpp", ".h", ".ps1", ".sh", ".sql", ".log"
    };

    public static async Task<List<AttachmentItem>> LoadAsync(IEnumerable<string> paths, CancellationToken token)
    {
        var items = new List<AttachmentItem>();
        foreach (string path in paths)
        {
            token.ThrowIfCancellationRequested();
            var info = new FileInfo(path);
            if (!info.Exists || info.Length > 5 * 1024 * 1024)
                continue;
            string extension = info.Extension;
            if (ImageExtensions.Contains(extension))
                items.Add(new AttachmentItem(info.Name, await LoadImageAsync(path, token), null, info.Length));
            else if (TextExtensions.Contains(extension))
                items.Add(new AttachmentItem(info.Name, null, await ReadTextAsync(path, token), info.Length));
        }
        return items;
    }

    public static string BuildPrompt(string prompt, IEnumerable<AttachmentItem> attachments)
    {
        var text = new StringBuilder();
        text.AppendLine(prompt);
        var textAttachments = attachments.Where(item => item.TextContent is not null).ToList();
        if (textAttachments.Count > 0)
        {
            text.AppendLine();
            text.AppendLine("Attached text/code context:");
            int remaining = 12000;
            foreach (var attachment in textAttachments)
            {
                if (remaining <= 0)
                    break;
                string content = attachment.TextContent ?? "";
                if (content.Length > remaining)
                    content = content[..remaining] + "\n[truncated]";
                text.AppendLine($"--- {attachment.FileName} ---");
                text.AppendLine(content);
                remaining -= content.Length;
            }
        }
        return text.ToString();
    }

    public static async Task<string> SmokeTest()
    {
        string directory = Path.Combine(Path.GetTempPath(), "PhantomMotion-attachment-test-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string textPath = Path.Combine(directory, "sample.cs");
            File.WriteAllText(textPath, "public class Sample {}");
            using var bitmap = new Bitmap(20, 20);
            using var graphics = Graphics.FromImage(bitmap);
            graphics.Clear(Color.CornflowerBlue);
            string imagePath = Path.Combine(directory, "sample.png");
            bitmap.Save(imagePath, ImageFormat.Png);
            var items = await LoadAsync([textPath, imagePath], CancellationToken.None);
            string combined = BuildPrompt("Review this", items);
            bool valid = items.Count == 2 && items[0].TextContent!.Contains("Sample") &&
                         items[1].ImagePng!.Length > 8 && combined.Contains("sample.cs");
            return valid ? "PASS: image and text/code attachments load and combine into prompt context." : "FAIL: attachment loading failed.";
        }
        catch (Exception ex)
        {
            return $"FAIL: {ex.Message}";
        }
        finally
        {
            try { Directory.Delete(directory, true); } catch { }
        }
    }

    private static async Task<byte[]> LoadImageAsync(string path, CancellationToken token)
    {
        return await Task.Run(() =>
        {
            using var bitmap = new Bitmap(path);
            using var stream = new MemoryStream();
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }, token);
    }

    private static async Task<string> ReadTextAsync(string path, CancellationToken token)
    {
        string text = await File.ReadAllTextAsync(path, token);
        return text.Length > 100000 ? text[..100000] + "\n[truncated]" : text;
    }
}
