using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Styling;
using LiteraryTranslator.Core.Models;

namespace LiteraryTranslator.Converters;

/// <summary>
/// Maps a <see cref="SegmentStatus"/> to the design-system brush that represents it.
/// Kept in the view layer so the view models stay free of brushes. The multi-value form
/// takes the current theme variant so a live light/dark toggle re-colours the status dot.
/// </summary>
public sealed class StatusToBrushConverter : IValueConverter, IMultiValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => Resolve(value, null);

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        var status = values.Count > 0 ? values[0] : null;
        var variant = values.Count > 1 ? values[1] as ThemeVariant : null;
        return Resolve(status, variant);
    }

    object? IValueConverter.ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static object? Resolve(object? status, ThemeVariant? variant)
    {
        var key = status switch
        {
            SegmentStatus.Approved or SegmentStatus.Translated => "SuccessBrush",
            SegmentStatus.Draft => "AccentBrush",
            SegmentStatus.NeedsReview => "WarningBrush",
            _ => "HairlineStrongBrush"
        };

        if (Application.Current is { } app)
        {
            var theme = variant ?? app.ActualThemeVariant;
            if (app.TryGetResource(key, theme, out var resource))
            {
                return resource;
            }
        }

        return Brushes.Gray;
    }
}
