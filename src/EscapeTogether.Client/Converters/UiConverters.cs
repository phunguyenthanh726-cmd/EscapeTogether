using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using EscapeTogether.Shared.Enums;

namespace EscapeTogether.Client.Converters;

public sealed class InverseBoolConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : true;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b ? !b : false;
}

public sealed class BoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool flag = value is bool b && b;
        bool invert = string.Equals(parameter?.ToString(), "invert", StringComparison.OrdinalIgnoreCase);
        if (invert) flag = !flag;
        return flag ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Visible;
}

public sealed class StringNotEmptyToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => !string.IsNullOrWhiteSpace(value as string) ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ObjectStateToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush LockedBrush = new(Color.FromRgb(100, 116, 139));
    private static readonly SolidColorBrush AvailableBrush = new(Color.FromRgb(56, 189, 248));
    private static readonly SolidColorBrush InteractiveBrush = new(Color.FromRgb(0, 208, 132));
    private static readonly SolidColorBrush SolvedBrush = new(Color.FromRgb(245, 158, 11));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is ObjectVisualState state
            ? state switch
            {
                ObjectVisualState.Locked => LockedBrush,
                ObjectVisualState.Available => AvailableBrush,
                ObjectVisualState.Interactive => InteractiveBrush,
                ObjectVisualState.Solved or ObjectVisualState.Collected => SolvedBrush,
                _ => AvailableBrush
            }
            : AvailableBrush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class MatchResultToTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is MatchResult result
            ? result switch
            {
                MatchResult.Won => "CHIẾN THẮNG",
                MatchResult.Lost => "HẾT GIỜ",
                MatchResult.Aborted => "ĐÃ HỦY",
                _ => result.ToString()
            }
            : string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class MatchResultToBrushConverter : IValueConverter
{
    private static readonly SolidColorBrush WonBrush = new(Color.FromRgb(0, 208, 132));
    private static readonly SolidColorBrush LostBrush = new(Color.FromRgb(239, 68, 68));
    private static readonly SolidColorBrush AbortedBrush = new(Color.FromRgb(245, 158, 11));

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is MatchResult result
            ? result switch
            {
                MatchResult.Won => WonBrush,
                MatchResult.Lost => LostBrush,
                MatchResult.Aborted => AbortedBrush,
                _ => AbortedBrush
            }
            : AbortedBrush;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class RoleToDisplayConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        return value is PlayerRole role
            ? role switch
            {
                PlayerRole.Scientist => "SCIENTIST (Khu A)",
                PlayerRole.Operator => "OPERATOR (Khu B)",
                _ => "Chưa phân vai"
            }
            : "Chưa phân vai";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class SecondsToClockConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        int totalSeconds = value is int s ? Math.Max(0, s) : 0;
        TimeSpan ts = TimeSpan.FromSeconds(totalSeconds);
        return $"{(int)ts.TotalMinutes:D2}:{ts.Seconds:D2}";
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class AssetImageConverter : IValueConverter
{
    public object? Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        string? relPath = value as string ?? parameter as string;
        if (string.IsNullOrWhiteSpace(relPath))
        {
            return null;
        }

        string fullPath = Path.Combine(AppContext.BaseDirectory, "assets", "images", relPath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath))
        {
            return null;
        }

        try
        {
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.UriSource = new Uri(fullPath, UriKind.Absolute);
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
