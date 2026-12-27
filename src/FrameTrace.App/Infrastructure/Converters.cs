using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace FrameTrace.App.Infrastructure;

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool b = value is bool v && v;
        if (Invert) b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && (Invert ? v != Visibility.Visible : v == Visibility.Visible);
}

public sealed class NullToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool has = value != null && !(value is string s && string.IsNullOrWhiteSpace(s));
        if (Invert) has = !has;
        return has ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class StringNotEmptyToVisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool has = value is string s && !string.IsNullOrWhiteSpace(s);
        if (Invert) has = !has;
        return has ? Visibility.Visible : Visibility.Collapsed;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

/// <summary>Maps a severity (0..4) or status (0..3) integer to a themed brush.</summary>
public sealed class LevelToBrushConverter : IValueConverter
{
    private static readonly Brush Info = Freeze("#8AA39B");
    private static readonly Brush Low = Freeze("#38BDF8");
    private static readonly Brush Medium = Freeze("#FBBF24");
    private static readonly Brush High = Freeze("#F87171");
    private static readonly Brush Critical = Freeze("#EF4444");
    private static readonly Brush Good = Freeze("#34D399");

    public bool IsStatus { get; set; }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        int level = value is int i ? i : 0;
        if (IsStatus)
        {
            return level switch
            {
                0 => Good,
                1 => Medium,
                2 => High,
                _ => Info,
            };
        }
        return level switch
        {
            0 => Info,
            1 => Low,
            2 => Medium,
            3 => High,
            _ => Critical,
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;

    private static Brush Freeze(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }
}

public sealed class BoolToBrushConverter : IValueConverter
{
    public string TrueColor { get; set; } = "#34D399";
    public string FalseColor { get; set; } = "#8AA39B";
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool b = value is bool v && v;
        var brush = (SolidColorBrush)new BrushConverter().ConvertFromString(b ? TrueColor : FalseColor)!;
        brush.Freeze();
        return brush;
    }
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}

public sealed class LtrIsolateConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var s = value as string;
        return string.IsNullOrEmpty(s) ? (s ?? "") : "\u200E" + s + "\u200E";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => value;
}

public sealed class EnumEqualsConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value != null && parameter != null && string.Equals(value.ToString(), parameter.ToString(), StringComparison.OrdinalIgnoreCase);
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => Binding.DoNothing;
}
