using MVRCam.Models;

namespace MVRCam.Services;

public interface IDialogService
{
    /// <summary>Abre o dialogo de edicao. Retorna a camera salva ou null se cancelado.</summary>
    Camera? EditCamera(Camera camera);
    bool Confirm(string message, string title);
    void OpenSettings();
}
