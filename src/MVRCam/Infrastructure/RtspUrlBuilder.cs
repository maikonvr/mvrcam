using System.Text;
using MVRCam.Models;

namespace MVRCam.Infrastructure;

/// <summary>
/// Monta a URL RTSP final usada pelo player. Prioriza RtspUrl manual.
/// Se a URL manual nao tiver credenciais e houver usuario/senha, injeta-os (URL-encoded).
/// </summary>
public static class RtspUrlBuilder
{
    public static string Build(Camera camera, string? password)
    {
        if (!string.IsNullOrWhiteSpace(camera.RtspUrl))
            return InjectCredentialsIfNeeded(camera.RtspUrl.Trim(), camera.Username, password);

        if (string.IsNullOrWhiteSpace(camera.Host))
            throw new InvalidOperationException("Camera sem RtspUrl e sem Host: impossivel montar a URL.");

        var sb = new StringBuilder("rtsp://");
        AppendCredentials(sb, camera.Username, password);
        sb.Append(camera.Host);
        if (camera.Port > 0) sb.Append(':').Append(camera.Port);
        sb.Append('/');
        return sb.ToString();
    }

    private static string InjectCredentialsIfNeeded(string url, string? user, string? password)
    {
        if (string.IsNullOrWhiteSpace(user)) return url;

        var schemeSep = url.IndexOf("://", StringComparison.Ordinal);
        if (schemeSep < 0) return url;

        var afterScheme = url[(schemeSep + 3)..];
        if (afterScheme.Contains('@')) return url; // ja tem credenciais

        var scheme = url[..(schemeSep + 3)];
        var sb = new StringBuilder(scheme);
        AppendCredentials(sb, user, password);
        sb.Append(afterScheme);
        return sb.ToString();
    }

    private static void AppendCredentials(StringBuilder sb, string? user, string? password)
    {
        if (string.IsNullOrWhiteSpace(user)) return;
        sb.Append(Uri.EscapeDataString(user));
        if (!string.IsNullOrEmpty(password))
            sb.Append(':').Append(Uri.EscapeDataString(password));
        sb.Append('@');
    }
}
