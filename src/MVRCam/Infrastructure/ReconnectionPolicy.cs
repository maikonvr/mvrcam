namespace MVRCam.Infrastructure;

/// <summary>
/// Politica de backoff para reconexao: 2s, 5s, 10s e depois 15s fixos.
/// </summary>
public static class ReconnectionPolicy
{
    private static readonly int[] _fastDelaysSeconds = [2, 5, 10];
    private const int SteadySeconds = 15;

    public static TimeSpan DelayForAttempt(int attempt)
    {
        if (attempt < 1) attempt = 1;
        return attempt <= _fastDelaysSeconds.Length
            ? TimeSpan.FromSeconds(_fastDelaysSeconds[attempt - 1])
            : TimeSpan.FromSeconds(SteadySeconds);
    }
}
