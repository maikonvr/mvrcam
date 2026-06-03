using MVRCam.Models;

namespace MVRCam.Infrastructure;

/// <summary>
/// Centraliza as opcoes passadas ao LibVLC/Media. Unico ponto para ajustar latencia.
/// </summary>
public static class VlcOptions
{
    /// <summary>Opcoes globais de criacao do objeto LibVLC.</summary>
    public static string[] LibVlcArgs(AppConfig cfg)
    {
        var caching = cfg.LowLatency ? 150 : 1000;
        return
        [
            "--no-osd",
            "--no-snapshot-preview",
            $"--network-caching={caching}",
            $"--live-caching={caching}",
            "--rtsp-tcp"         // RTSP sobre TCP: mais estavel com perda de pacote
            // HW decoding deixado no padrao do VLC (selecao automatica) para nao sobrecarregar a CPU.
        ];
    }

    /// <summary>Opcoes por Media.</summary>
    public static string[] MediaOptions(AppConfig cfg)
    {
        var caching = cfg.LowLatency ? 150 : 1000;
        return
        [
            $":network-caching={caching}",
            ":rtsp-tcp"
        ];
    }
}
