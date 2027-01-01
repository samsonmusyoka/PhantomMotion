using System.IO;

namespace PhantomMotion;

public static class AppData
{
    public static string Root => Environment.GetEnvironmentVariable("PHANTOMMOTION_DATA_DIR") ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PhantomMotion");
}
