using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MeiPcAssistant.App.ViewModels.Monitoring;
using MeiPcAssistant.App.Themes;

namespace MeiPcAssistant.App.Controls;

/// <summary>
/// Лёгкий график для истории датчиков: несколько серий, пропуски значений,
/// сетка, легенда и автоматическое масштабирование. Не использует сторонние библиотеки.
/// </summary>
public sealed class LineChart : Control
{
    public static readonly DependencyProperty SeriesProperty = DependencyProperty.Register(
        nameof(Series), typeof(IEnumerable<ChartSeries>), typeof(LineChart),
        new FrameworkPropertyMetadata(null, OnSeriesChanged));

    private readonly List<ChartSeries> _hooked = new();
    private INotifyCollectionChanged? _collection;

    public IEnumerable<ChartSeries>? Series
    {
        get => (IEnumerable<ChartSeries>)GetValue(SeriesProperty);
        set => SetValue(SeriesProperty, value);
    }

    public LineChart()
    {
        IsHitTestVisible = false;
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private static void OnSeriesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var chart = (LineChart)d;
        chart.DetachSeries();
        if (chart.IsLoaded)
            chart.AttachSeries();
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AttachSeries();
        ThemeManager.ThemeChanged += OnThemeChanged;
        InvalidateVisual();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ThemeManager.ThemeChanged -= OnThemeChanged;
        DetachSeries();
    }

    private void OnThemeChanged(object? sender, EventArgs e) => InvalidateVisual();

    private void AttachSeries()
    {
        if (Series is null) return;
        if (Series is INotifyCollectionChanged observable)
        {
            _collection = observable;
            _collection.CollectionChanged += OnCollectionChanged;
        }
        foreach (var series in Series)
            Hook(series);
    }

    private void DetachSeries()
    {
        if (_collection is not null)
        {
            _collection.CollectionChanged -= OnCollectionChanged;
            _collection = null;
        }
        foreach (var series in _hooked)
            Unhook(series);
        _hooked.Clear();
    }

    private void Hook(ChartSeries series)
    {
        if (_hooked.Contains(series)) return;
        series.Values.CollectionChanged += OnDataChanged;
        series.PropertyChanged += OnSeriesPropertyChanged;
        _hooked.Add(series);
    }

    private void Unhook(ChartSeries series)
    {
        series.Values.CollectionChanged -= OnDataChanged;
        series.PropertyChanged -= OnSeriesPropertyChanged;
    }

    private void OnDataChanged(object? sender, NotifyCollectionChangedEventArgs e) => InvalidateVisual();

    private void OnSeriesPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ChartSeries.Name))
            InvalidateVisual();
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (ChartSeries series in e.OldItems)
            {
                Unhook(series);
                _hooked.Remove(series);
            }
        }
        if (e.NewItems is not null)
        {
            foreach (ChartSeries series in e.NewItems)
                Hook(series);
        }
        InvalidateVisual();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        var width = ActualWidth;
        var height = ActualHeight;
        if (width < 20 || height < 20)
            return;

        var seriesList = Series?.ToList() ?? new List<ChartSeries>();
        var legendHeight = DrawLegend(dc, seriesList, width);
        var plot = new Rect(2, legendHeight + 4, Math.Max(1, width - 4), Math.Max(1, height - legendHeight - 8));
        if (plot.Height < 16)
            return;

        var gridBrush = TryFindResource("ChartGrid") as Brush ?? Brushes.DimGray;
        var gridPen = new Pen(gridBrush, 1);
        for (var i = 0; i <= 4; i++)
        {
            var y = plot.Top + plot.Height * i / 4.0;
            dc.DrawLine(gridPen, new Point(plot.Left, y), new Point(plot.Right, y));
        }

        var values = seriesList.SelectMany(s => s.Values).Where(v => v.HasValue).Select(v => v!.Value).ToList();
        if (values.Count == 0) return;

        var min = values.Min();
        var max = values.Max();
        if (Math.Abs(max - min) < 0.0001)
        {
            var delta = Math.Max(1, Math.Abs(max) * 0.05);
            min -= delta;
            max += delta;
        }
        else
        {
            var padding = (max - min) * 0.08;
            min -= padding;
            max += padding;
        }

        var pointCount = Math.Max(1, seriesList.Max(s => s.Values.Count));
        var offsetFor = new Dictionary<ChartSeries, int>();
        foreach (var s in seriesList)
            offsetFor[s] = pointCount - s.Values.Count;

        foreach (var series in seriesList)
        {
            var brush = BrushFor(series.Color);
            var pen = new Pen(brush, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                var offset = offsetFor[series];
                var figureOpen = false;
                for (var i = 0; i < series.Values.Count; i++)
                {
                    var value = series.Values[i];
                    if (!value.HasValue)
                    {
                        // Keep the previous figure open; the next BeginFigure call starts a new segment.
                        figureOpen = false;
                        continue;
                    }

                    var index = offset + i;
                    var x = pointCount == 1
                        ? plot.Left
                        : plot.Left + index * (plot.Width / (pointCount - 1));
                    var y = plot.Bottom - (value.Value - min) / (max - min) * plot.Height;
                    var point = new Point(x, y);

                    if (!figureOpen)
                    {
                        ctx.BeginFigure(point, false, false);
                        figureOpen = true;
                    }
                    else
                    {
                        ctx.LineTo(point, true, true);
                    }
                }
            }
            geometry.Freeze();
            dc.DrawGeometry(null, pen, geometry);

            var lastIndex = LastNonNullIndex(series.Values);
            if (lastIndex >= 0)
            {
                var value = series.Values[lastIndex]!.Value;
                var index = offsetFor[series] + lastIndex;
                var x = pointCount == 1 ? plot.Left : plot.Left + index * (plot.Width / (pointCount - 1));
                var y = plot.Bottom - (value - min) / (max - min) * plot.Height;
                dc.DrawEllipse(brush, null, new Point(x, y), 2.6, 2.6);
            }
        }
    }

    private static int LastNonNullIndex(IList<double?> values)
    {
        for (var i = values.Count - 1; i >= 0; i--)
            if (values[i].HasValue) return i;
        return -1;
    }

    private double DrawLegend(DrawingContext dc, List<ChartSeries> series, double width)
    {
        if (series.Count == 0) return 0;
        var dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var textBrush = TryFindResource("TextSecondary") as Brush ?? Brushes.Gray;
        double x = 0;
        double y = 0;
        const double lineHeight = 16;
        var any = false;
        foreach (var s in series)
        {
            var text = new FormattedText(
                s.Name ?? "",
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface("Segoe UI"),
                10,
                textBrush,
                dpi);
            var itemWidth = 20 + text.WidthIncludingTrailingWhitespace + 12;
            if (x > 0 && x + itemWidth > width)
            {
                x = 0;
                y += lineHeight;
            }
            var brush = BrushFor(s.Color);
            dc.DrawLine(new Pen(brush, 2.5), new Point(x, y + 7), new Point(x + 12, y + 7));
            dc.DrawText(text, new Point(x + 17, y - 1));
            x += itemWidth;
            any = true;
        }
        return any ? y + lineHeight : 0;
    }

    private Brush BrushFor(ChartColor color)
    {
        var key = color switch
        {
            ChartColor.Primary => "ChartPrimary",
            ChartColor.Secondary => "ChartSecondary",
            ChartColor.Success => "StatusSuccess",
            ChartColor.Warning => "StatusWarning",
            ChartColor.Error => "StatusError",
            ChartColor.Info => "StatusInfo",
            _ => "ChartPrimary"
        };
        return TryFindResource(key) as Brush ?? Brushes.Gray;
    }
}
