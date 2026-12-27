using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace FrameTrace.App.Controls;

public enum ChartMode
{
    Line = 0,
    Area = 1,
    Bar = 2,
}

/// <summary>
/// Lightweight, dependency-free chart control drawn directly with DrawingContext. It renders bounded series
/// (line/area/bar) with optional event markers and a threshold line. Time always flows left to right.
/// </summary>
public sealed class ChartControl : FrameworkElement
{
    public static readonly DependencyProperty ValuesProperty = DependencyProperty.Register(
        nameof(Values), typeof(IReadOnlyList<double>), typeof(ChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MarkersProperty = DependencyProperty.Register(
        nameof(Markers), typeof(IReadOnlyList<double>), typeof(ChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(ChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ModeProperty = DependencyProperty.Register(
        nameof(Mode), typeof(ChartMode), typeof(ChartControl),
        new FrameworkPropertyMetadata(ChartMode.Area, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MinYProperty = DependencyProperty.Register(
        nameof(MinY), typeof(double?), typeof(ChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaxYProperty = DependencyProperty.Register(
        nameof(MaxY), typeof(double?), typeof(ChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty UnitProperty = DependencyProperty.Register(
        nameof(Unit), typeof(string), typeof(ChartControl),
        new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ShowAxisProperty = DependencyProperty.Register(
        nameof(ShowAxis), typeof(bool), typeof(ChartControl),
        new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CapacityProperty = DependencyProperty.Register(
        nameof(Capacity), typeof(int), typeof(ChartControl),
        new FrameworkPropertyMetadata(120, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThresholdProperty = DependencyProperty.Register(
        nameof(Threshold), typeof(double?), typeof(ChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MarkerBrushProperty = DependencyProperty.Register(
        nameof(MarkerBrush), typeof(Brush), typeof(ChartControl),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public IReadOnlyList<double>? Values { get => (IReadOnlyList<double>?)GetValue(ValuesProperty); set => SetValue(ValuesProperty, value); }
    public IReadOnlyList<double>? Markers { get => (IReadOnlyList<double>?)GetValue(MarkersProperty); set => SetValue(MarkersProperty, value); }
    public Brush? Stroke { get => (Brush?)GetValue(StrokeProperty); set => SetValue(StrokeProperty, value); }
    public ChartMode Mode { get => (ChartMode)GetValue(ModeProperty); set => SetValue(ModeProperty, value); }
    public double? MinY { get => (double?)GetValue(MinYProperty); set => SetValue(MinYProperty, value); }
    public double? MaxY { get => (double?)GetValue(MaxYProperty); set => SetValue(MaxYProperty, value); }
    public string Unit { get => (string)GetValue(UnitProperty); set => SetValue(UnitProperty, value); }
    public bool ShowAxis { get => (bool)GetValue(ShowAxisProperty); set => SetValue(ShowAxisProperty, value); }
    public int Capacity { get => (int)GetValue(CapacityProperty); set => SetValue(CapacityProperty, value); }
    public double? Threshold { get => (double?)GetValue(ThresholdProperty); set => SetValue(ThresholdProperty, value); }
    public Brush? MarkerBrush { get => (Brush?)GetValue(MarkerBrushProperty); set => SetValue(MarkerBrushProperty, value); }

    private static readonly Brush MutedBrush = Freeze("#8AA39B");
    private static readonly Brush DimBrush = Freeze("#5F7A72");
    private static readonly Pen GridPen = FreezePen("#1AFFFFFF", 1);
    private static readonly Pen MarkerPen = FreezePen("#99FBBF24", 1, new DoubleCollection { 3, 3 });
    private static readonly Pen ThresholdPen = FreezePen("#66F87171", 1, new DoubleCollection { 4, 3 });
    private static readonly Typeface Face = new(new FontFamily("pack://application:,,,/Assets/Fonts/#Vazirmatn, Segoe UI"), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

    public ChartControl()
    {
        FlowDirection = FlowDirection.LeftToRight;
        SnapsToDevicePixels = true;
        ClipToBounds = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 8 || h < 8) return;
        var stroke = Stroke ?? Freeze("#22D3EE");
        var values = Values;
        double dpi = VisualTreeHelper.GetDpi(this).PixelsPerDip;

        double left = ShowAxis ? 42 : 4, right = 6, top = 8, bottom = ShowAxis ? 16 : 4;
        double plotW = Math.Max(1, w - left - right);
        double plotH = Math.Max(1, h - top - bottom);

        if (values == null || values.Count == 0)
        {
            DrawText(dc, "—", new Point(left + plotW / 2 - 4, top + plotH / 2 - 8), 12, DimBrush, dpi);
            return;
        }

        double dataMin = values.Min();
        double dataMax = values.Max();
        double yMin = MinY ?? dataMin;
        double yMax = MaxY ?? dataMax;
        if (MaxY == null)
        {
            double pad = Math.Max((yMax - yMin) * 0.1, 0.5);
            yMax += pad;
            yMin = MinY ?? Math.Max(0, yMin - pad);
        }
        if (yMax - yMin < 1e-6) yMax = yMin + 1;

        // grid + axis labels
        if (ShowAxis)
        {
            for (int i = 0; i <= 2; i++)
            {
                double gy = top + i * plotH / 2.0;
                dc.DrawLine(GridPen, new Point(left, gy), new Point(left + plotW, gy));
                double val = yMax - i * (yMax - yMin) / 2.0;
                DrawText(dc, val.ToString("0.#", CultureInfo.InvariantCulture) + Unit, new Point(2, gy - 7), 10, MutedBrush, dpi);
            }
        }

        int capacity = Math.Max(2, Capacity);
        double X(double index) => left + (values.Count <= capacity ? index / (capacity - 1.0) : index / (values.Count - 1.0)) * plotW;
        double Y(double v) => top + (1 - (v - yMin) / (yMax - yMin)) * plotH;

        if (Mode == ChartMode.Bar)
        {
            double barW = Math.Max(1.5, plotW / values.Count * 0.72);
            for (int i = 0; i < values.Count; i++)
            {
                double x = left + (i + 0.5) / values.Count * plotW - barW / 2;
                double y = Y(values[i]);
                var rect = new Rect(x, y, barW, Math.Max(0.5, top + plotH - y));
                dc.DrawRoundedRectangle(stroke, null, rect, 1.5, 1.5);
            }
            return;
        }

        // markers
        if (Markers != null && Markers.Count > 0)
        {
            var mb = MarkerBrush ?? Freeze("#FBBF24");
            var markerPen = new Pen(mb, 1) { DashStyle = new DashStyle(new double[] { 3, 3 }, 0) };
            markerPen.Freeze();
            foreach (double m in Markers)
            {
                if (m < 0 || m > capacity) continue;
                double mx = left + m / (capacity - 1.0) * plotW;
                dc.DrawLine(markerPen, new Point(mx, top), new Point(mx, top + plotH));
            }
        }

        if (Threshold.HasValue && Threshold.Value >= yMin && Threshold.Value <= yMax)
        {
            double ty = Y(Threshold.Value);
            dc.DrawLine(ThresholdPen, new Point(left, ty), new Point(left + plotW, ty));
        }

        if (values.Count < 2)
        {
            dc.DrawEllipse(stroke, null, new Point(X(0), Y(values[0])), 3, 3);
            return;
        }

        var line = new StreamGeometry();
        using (var ctx = line.Open())
        {
            ctx.BeginFigure(new Point(X(0), Y(values[0])), false, false);
            for (int i = 1; i < values.Count; i++) ctx.LineTo(new Point(X(i), Y(values[i])), true, true);
        }
        line.Freeze();

        if (Mode == ChartMode.Area)
        {
            var area = new StreamGeometry();
            using (var ctx = area.Open())
            {
                ctx.BeginFigure(new Point(X(0), top + plotH), true, true);
                ctx.LineTo(new Point(X(0), Y(values[0])), false, false);
                for (int i = 1; i < values.Count; i++) ctx.LineTo(new Point(X(i), Y(values[i])), false, false);
                ctx.LineTo(new Point(X(values.Count - 1), top + plotH), false, false);
            }
            area.Freeze();
            var color = (stroke as SolidColorBrush)?.Color ?? Colors.Cyan;
            var grad = new LinearGradientBrush
            {
                StartPoint = new Point(0, 0),
                EndPoint = new Point(0, 1),
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(80, color.R, color.G, color.B), 0),
                    new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1),
                },
            };
            grad.Freeze();
            dc.DrawGeometry(grad, null, area);
        }

        var pen = new Pen(stroke, 2) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        pen.Freeze();
        dc.DrawGeometry(null, pen, line);
        dc.DrawEllipse(stroke, null, new Point(X(values.Count - 1), Y(values[^1])), 3, 3);
    }

    private static void DrawText(DrawingContext dc, string text, Point origin, double size, Brush brush, double dpi)
    {
        var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, size, brush, dpi);
        dc.DrawText(ft, origin);
    }

    private static Brush Freeze(string hex)
    {
        var b = (SolidColorBrush)new BrushConverter().ConvertFromString(hex)!;
        b.Freeze();
        return b;
    }

    private static Pen FreezePen(string hex, double thickness, DoubleCollection? dashes = null)
    {
        var pen = new Pen(Freeze(hex), thickness);
        if (dashes != null) pen.DashStyle = new DashStyle(dashes, 0);
        pen.Freeze();
        return pen;
    }
}
