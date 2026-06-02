namespace MVRCam.Models;

public class Camera
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Host { get; set; }
    public int Port { get; set; } = 554;
    public string? Username { get; set; }
    /// <summary>Senha protegida por DPAPI (Base64). Nunca em texto puro.</summary>
    public string? ProtectedPassword { get; set; }
    public string? RtspUrl { get; set; }
    public string? Manufacturer { get; set; }
    public string? Model { get; set; }
    public string? Notes { get; set; }
    public bool IsEnabled { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}
