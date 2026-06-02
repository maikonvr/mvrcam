using MVRCam.Models;

namespace MVRCam.Services.Video;

public interface ICameraConnectionTester
{
    Task<ConnectionTestResult> TestAsync(string rtspUrl, TimeSpan timeout, CancellationToken ct = default);
}
