using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using MnknDpi.Core.Engine;

namespace MnknDpi.App.Views;

public partial class SitesPage : UserControl
{
    public SitesPage() => InitializeComponent();
}

/// <summary>Shows international host names in readable form.</summary>
public sealed class HostNameConverter : IValueConverter
{
    public static HostNameConverter Instance { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => SiteFilter.ToDisplay((string)value);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
