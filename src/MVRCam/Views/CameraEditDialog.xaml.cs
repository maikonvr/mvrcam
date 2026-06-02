using System.Windows;
using System.Windows.Controls;
using MVRCam.ViewModels;

namespace MVRCam.Views;

public partial class CameraEditDialog : Window
{
    private readonly CameraEditViewModel _vm;

    public CameraEditDialog(CameraEditViewModel vm)
    {
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        vm.RequestClose += (_, _) => { DialogResult = vm.DialogResult; Close(); };
        PasswordInput.PasswordChanged += OnPasswordChanged;
    }

    private void OnPasswordChanged(object sender, RoutedEventArgs e)
        => _vm.SetPassword(((PasswordBox)sender).Password);
}
