using System.Globalization;
using System.Windows.Data;

namespace MVRCam.Infrastructure;

public sealed class InverseBoolConverter : IValueConverter
{
    public static readonly InverseBoolConverter Instance = new();
    public object Convert(object value, Type t, object parameter, CultureInfo c) => value is bool b ? !b : true;
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => value is bool b ? !b : false;
}
