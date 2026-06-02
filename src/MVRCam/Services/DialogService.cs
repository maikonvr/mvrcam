using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using MVRCam.Models;
using MVRCam.Services.Security;
using MVRCam.Services.Video;
using MVRCam.ViewModels;
using MVRCam.Views;

namespace MVRCam.Services;

public sealed class DialogService(IServiceProvider sp) : IDialogService
{
    public Camera? EditCamera(Camera camera)
    {
        var vm = new CameraEditViewModel(
            camera,
            sp.GetRequiredService<ICredentialProtector>(),
            sp.GetRequiredService<ICameraConnectionTester>(),
            sp.GetRequiredService<ISettingsService>(),
            sp.GetRequiredService<ILogger<CameraEditViewModel>>());

        var dialog = new CameraEditDialog(vm) { Owner = Application.Current.MainWindow };
        var ok = dialog.ShowDialog();
        return ok == true ? vm.GetResult() : null;
    }

    public bool Confirm(string message, string title)
        => MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    public void OpenSettings()
    {
        var vm = new SettingsViewModel(sp.GetRequiredService<ISettingsService>());
        var win = new SettingsView(vm) { Owner = Application.Current.MainWindow };
        win.ShowDialog();
    }
}
