using MVRCam.Models;

namespace MVRCam.Infrastructure;

/// <summary>
/// Centraliza as opcoes passadas ao LibVLC/Media. Unico ponto para ajustar transporte/latencia.
/// </summary>
public static class VlcOptions
{
    /// <summary>Opcoes globais de criacao do objeto LibVLC.</summary>
    public static string[] LibVlcArgs(AppConfig cfg)
    {
        // Caching no padrao do VLC (~1000ms). HEVC bursty sobre TCP precisa desse buffer: valores baixos
        // (150/500ms) reintroduziam "late frames, dropping" => imagem congelada. Por isso LowLatency NAO
        // reduz mais o caching aqui (o toggle ficou sem efeito de propósito; revisar se for mesmo preciso).
        _ = cfg;
        return
        [
            "--no-osd",
            "--no-snapshot-preview",
            // RTSP sobre TCP: necessario para entregar os parameter sets (VPS/SPS/PPS) do HEVC sem perda.
            // Por UDP, cameras Wi-Fi (iCSee/XM) perdiam pacotes => "Waiting for VPS/SPS/PPS" => sem imagem.
            "--rtsp-tcp"
        ];
    }

    /// <summary>Opcoes por Media.</summary>
    public static string[] MediaOptions(AppConfig cfg)
    {
        _ = cfg;
        return [":rtsp-tcp"];
    }
}
