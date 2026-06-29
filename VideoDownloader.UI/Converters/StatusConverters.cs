using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using VideoDownloader.Core.Entities;
using VideoDownloader.UI.Localization;

namespace VideoDownloader.UI.Converters;

/// <summary>Converts a <see cref="DownloadStatus"/> to a <see cref="System.Windows.Media.Brush"/> color for UI badges and icons.</summary>
public class StatusToColorConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is DownloadStatus status)
        {
            return status switch
            {
                DownloadStatus.Pending => new SolidColorBrush(Colors.Gray),
                DownloadStatus.Running => new SolidColorBrush(Colors.DodgerBlue),
                DownloadStatus.Paused => new SolidColorBrush(Colors.Orange),
                DownloadStatus.Completed => new SolidColorBrush(Colors.Green),
                DownloadStatus.Failed => new SolidColorBrush(Colors.Red),
                DownloadStatus.Cancelled => new SolidColorBrush(Colors.DimGray),
                _ => new SolidColorBrush(Colors.Gray)
            };
        }
        return new SolidColorBrush(Colors.Gray);
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Converts a <see cref="DownloadStatus"/> to a human-readable status label.</summary>
public class StatusToTextConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var loc = LocalizationManager.Instance;
        if (value is DownloadStatus status)
        {
            return status switch
            {
                DownloadStatus.Pending => loc["Status.Pending"],
                DownloadStatus.Running => loc["Status.Downloading"],
                DownloadStatus.Paused => loc["Status.Paused"],
                DownloadStatus.Completed => loc["Status.Completed"],
                DownloadStatus.Failed => loc["Status.Failed"],
                DownloadStatus.Cancelled => loc["Status.Cancelled"],
                _ => loc["Status.Unknown"]
            };
        }
        return LocalizationManager.Instance["Status.Unknown"];
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Converts a progress percentage (0–100) to a minimum width of 2 for the progress bar fill.</summary>
public class ProgressToWidthConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is double progress)
            return Math.Max(2, progress);
        return 2;
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Converts a boolean to <see cref="Visibility.Visible"/> (true) or <see cref="Visibility.Collapsed"/> (false).</summary>
public class BoolToVisibilityConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool b)
            return b ? Visibility.Visible : Visibility.Collapsed;
        return Visibility.Collapsed;
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Inverts a boolean value.</summary>
public class InverseBoolConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool b)
            return !b;
        return true;
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Shows <see cref="Visibility.Visible"/> when the value is a non-empty string, otherwise <see cref="Visibility.Collapsed"/>.</summary>
public class StringNotEmptyConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return !string.IsNullOrEmpty(value as string) ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Shows <see cref="Visibility.Visible"/> when the count is 0 (empty list), otherwise <see cref="Visibility.Collapsed"/>.</summary>
public class CountToVisibilityConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int count)
            return count > 0 ? Visibility.Collapsed : Visibility.Visible;
        return Visibility.Visible;
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Shows <see cref="Visibility.Visible"/> when the count is greater than 0, otherwise <see cref="Visibility.Collapsed"/>.</summary>
public class CountToInverseVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int count)
            return count > 0 ? Visibility.Visible : Visibility.Collapsed;
        return Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Converts a boolean to <see cref="Visibility.Collapsed"/> (true) or <see cref="Visibility.Visible"/> (false).</summary>
public class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool b)
            return b ? Visibility.Collapsed : Visibility.Visible;
        return Visibility.Visible;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Converts a <see cref="DownloadStatus"/> to visibility. Pass the target status as a comma-separated string parameter (e.g. "Running,Paused").</summary>
public class StatusToVisibilityConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is DownloadStatus status && parameter is string targets)
        {
            // Fast path: single status value (most common case)
            if (targets.IndexOf(',') < 0)
            {
                return Enum.TryParse<DownloadStatus>(targets.Trim(), out var s) && s == status
                    ? Visibility.Visible : Visibility.Collapsed;
            }

            int start = 0;
            while (start < targets.Length)
            {
                // Skip delimiter
                if (targets[start] == ',') { start++; continue; }
                // Find end of current token
                int end = targets.IndexOf(',', start);
                if (end < 0) end = targets.Length;
                // Trim and parse
                var segment = targets.AsSpan()[start..end].Trim();
                if (Enum.TryParse<DownloadStatus>(segment, out var s) && s == status)
                    return Visibility.Visible;
                start = end + 1;
            }
            return Visibility.Collapsed;
        }
        return Visibility.Collapsed;
    }

    /// <inheritdoc />
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
