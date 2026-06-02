using System.Globalization;
using System.Windows;
using System.Windows.Data;
using MVRCam.Models;

namespace MVRCam.Infrastructure;

public sealed class StateNotOnlineToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type t, object parameter, CultureInfo c) =>
        value is CameraConnectionState.Online ? Visibility.Collapsed : Visibility.Visible;
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => Binding.DoNothing;
}
