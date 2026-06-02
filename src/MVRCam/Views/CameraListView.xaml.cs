using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using MVRCam.Models;
using MVRCam.ViewModels;

namespace MVRCam.Views;

public partial class CameraListView : UserControl
{
    public CameraListView() => InitializeComponent();

    private void OnCameraClick(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is CameraListViewModel vm
            && sender is FrameworkElement { DataContext: Camera cam })
        {
            vm.ActivateCommand.Execute(cam);
        }
    }
}
