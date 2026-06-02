using System.Globalization;
using System.Windows.Data;
using MVRCam.Models;

namespace MVRCam.Infrastructure;

public sealed class LayoutToDimensionConverter : IValueConverter
{
    public object Convert(object value, Type t, object parameter, CultureInfo c)
        => value is GridLayout l ? l.Dimension() : 2;
    public object ConvertBack(object value, Type t, object parameter, CultureInfo c) => Binding.DoNothing;
}
