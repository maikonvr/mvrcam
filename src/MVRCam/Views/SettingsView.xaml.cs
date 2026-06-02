using System.Windows;
using MVRCam.ViewModels;

namespace MVRCam.Views;

public partial class SettingsView : Window
{
    public SettingsView(SettingsViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        vm.RequestClose += (_, _) => { DialogResult = vm.DialogResult; Close(); };
        Loaded += async (_, _) => await vm.LoadAsync();
    }
}
