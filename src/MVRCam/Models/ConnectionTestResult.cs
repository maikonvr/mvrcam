namespace MVRCam.Models;

public sealed record ConnectionTestResult(bool Success, string Message)
{
    public static ConnectionTestResult Ok() => new(true, "Conexao bem-sucedida.");
    public static ConnectionTestResult Fail(string message) => new(false, message);
}
