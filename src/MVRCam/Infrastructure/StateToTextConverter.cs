using System.Globalization;
using System.Windows.Data;
using MVRCam.Models;

namespace MVRCam.Infrastructure;

public sealed class StateToTextConverter : IValueConverter
{
    public object Convert(object value, Type t, object parameter, CultureInfo c) =>
        value is CameraConnectionState s ? s switch
        {
            CameraConnectionState.Online => "Online",
            CameraConnectionState.Connecting => "Conectando",
            CameraConnectionState.Reconnecting => "Reconectando",
            CameraConnectionState.Error => "Erro",
            _ => "Desconectada"
        } : "Desconectada";
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => Binding.DoNothing;
}
