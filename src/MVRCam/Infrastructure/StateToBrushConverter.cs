using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using MVRCam.Models;

namespace MVRCam.Infrastructure;

public sealed class StateToBrushConverter : IValueConverter
{
    public object Convert(object value, Type t, object parameter, CultureInfo c)
    {
        var key = value is CameraConnectionState s ? s switch
        {
            CameraConnectionState.Online => "StatusOnlineBrush",
            CameraConnectionState.Connecting => "StatusConnectingBrush",
            CameraConnectionState.Reconnecting => "StatusReconnectingBrush",
            CameraConnectionState.Error => "StatusErrorBrush",
            _ => "StatusDisconnectedBrush"
        } : "StatusDisconnectedBrush";
        return Application.Current.TryFindResource(key) as Brush ?? Brushes.Gray;
    }
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => Binding.DoNothing;
}
