using LibVLCSharp.Shared;
using Microsoft.Extensions.Logging;
using MVRCam.Infrastructure;
using MVRCam.Models;

namespace MVRCam.Services.Video;

/// <summary>Abre o stream por alguns segundos para validar conectividade.</summary>
public sealed class CameraConnectionTester(LibVLC libVlc, AppConfig config, ILogger<CameraConnectionTester> logger)
    : ICameraConnectionTester
{
    public async Task<ConnectionTestResult> TestAsync(string rtspUrl, TimeSpan timeout, CancellationToken ct = default)
    {
        var tcs = new TaskCompletionSource<ConnectionTestResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        using var media = new Media(libVlc, rtspUrl, FromType.FromLocation);
        foreach (var opt in VlcOptions.MediaOptions(config)) media.AddOption(opt);
        using var player = new MediaPlayer(libVlc) { EnableHardwareDecoding = false };

        void OnPlaying(object? s, EventArgs e) => tcs.TrySetResult(ConnectionTestResult.Ok());
        void OnError(object? s, EventArgs e) => tcs.TrySetResult(
            ConnectionTestResult.Fail("Falha ao conectar. Verifique URL, usuario/senha e rede."));

        player.Playing += OnPlaying;
        player.EncounteredError += OnError;

        try
        {
            logger.LogInformation("Iniciando teste de conexao");
            player.Media = media;
            player.Play();

            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeoutCts.CancelAfter(timeout);
            var timeoutTask = Task.Delay(Timeout.Infinite, timeoutCts.Token);

            var completed = await Task.WhenAny(tcs.Task, timeoutTask);
            if (completed == tcs.Task) return await tcs.Task;

            return ConnectionTestResult.Fail("Tempo de conexao esgotado (timeout).");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro no teste de conexao");
            return ConnectionTestResult.Fail("Erro inesperado ao testar a conexao.");
        }
        finally
        {
            player.Playing -= OnPlaying;
            player.EncounteredError -= OnError;
            try { player.Stop(); } catch { /* ignore */ }
        }
    }
}
