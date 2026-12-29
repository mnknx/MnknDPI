using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;
using MnknDpi.Core.Engine;

namespace MnknDpi.App.Views;

/// <summary>True while the page in the parameter is shown. Setting it to true navigates there.</summary>
public sealed class PageConverter : IValueConverter
{
    public static PageConverter Instance { get; } = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Equals(value, parameter);
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => value is true ? parameter : BindingOperations.DoNothing;
}

public static class EqualsConverter
{
    public static IValueConverter True { get; } = new FuncValueConverter<bool?, bool>(value => value == true);
    public static IValueConverter False { get; } = new FuncValueConverter<bool?, bool>(value => value == false);
}

/// <summary>Shows international names in their own script.</summary>
public static class HostNameConverter
{
    public static IValueConverter Instance { get; } = new FuncValueConverter<string?, string?>(host => host is null ? null : SiteFilter.ToDisplay(host));
}
