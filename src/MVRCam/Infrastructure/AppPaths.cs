using System.IO;

namespace MVRCam.Infrastructure;

/// <summary>Caminhos de dados do aplicativo em %AppData%\MVRCam.</summary>
public static class AppPaths
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MVRCam");

    public static string LogsDirectory { get; } = Path.Combine(Root, "logs");

    public static string DatabaseFile { get; } = Path.Combine(Root, "mvrcam.db");

    /// <summary>Garante que as pastas existam.</summary>
    public static void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(LogsDirectory);
    }
}
