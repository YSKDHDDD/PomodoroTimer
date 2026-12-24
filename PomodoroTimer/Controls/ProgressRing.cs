using System;
using System.Windows;
using System.Windows.Media;

namespace PomodoroTimer.Controls;

/// <summary>
/// 圆环进度控件：底轨 + 从 12 点方向顺时针的圆角进度弧（直接绘制，无第三方依赖）。
/// </summary>
public sealed class ProgressRing : FrameworkElement
{
    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress), typeof(double), typeof(ProgressRing),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RingThicknessProperty = DependencyProperty.Register(
        nameof(RingThickness), typeof(double), typeof(ProgressRing),
        new FrameworkPropertyMetadata(13.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TrackBrushProperty = DependencyProperty.Register(
        nameof(TrackBrush), typeof(Brush), typeof(ProgressRing),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ProgressBrushProperty = DependencyProperty.Register(
        nameof(ProgressBrush), typeof(Brush), typeof(ProgressRing),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    /// <summary>完成进度 0 ~ 1。</summary>
    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public double RingThickness
    {
        get => (double)GetValue(RingThicknessProperty);
        set => SetValue(RingThicknessProperty, value);
    }

    public Brush? TrackBrush
    {
        get => (Brush?)GetValue(TrackBrushProperty);
        set => SetValue(TrackBrushProperty, value);
    }

    public Brush? ProgressBrush
    {
        get => (Brush?)GetValue(ProgressBrushProperty);
        set => SetValue(ProgressBrushProperty, value);
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w <= 0 || h <= 0) return;

        double thickness = Math.Max(1, RingThickness);
        double radius = Math.Min(w, h) / 2.0 - thickness / 2.0 - 1.0;
        if (radius <= 0) return;
        var center = new Point(w / 2.0, h / 2.0);

        // 1) 轨道
        var trackBrush = TrackBrush;
        if (trackBrush != null)
        {
            var trackPen = new Pen(trackBrush, thickness);
            dc.DrawEllipse(null, trackPen, center, radius, radius);
        }

        // 2) 进度弧
        double p = Math.Clamp(Progress, 0.0, 1.0);
        var brush = ProgressBrush;
        if (brush == null || p <= 0.0008) return;

        if (p >= 0.9992)
        {
            // 整圆直接画椭圆，避免弧段首尾重合的退化问题
            var fullPen = new Pen(brush, thickness);
            dc.DrawEllipse(null, fullPen, center, radius, radius);
            return;
        }

        double startAngle = -90.0;           // 12 点方向
        double sweep = p * 360.0;
        var start = PointOnCircle(center, radius, startAngle);
        var end = PointOnCircle(center, radius, startAngle + sweep);

        var geometry = new StreamGeometry();
        using (StreamGeometryContext ctx = geometry.Open())
        {
            ctx.BeginFigure(start, isFilled: false, isClosed: false);
            ctx.ArcTo(end, new Size(radius, radius), 0.0, sweep > 180.0, SweepDirection.Clockwise,
                isStroked: true, isSmoothJoin: false);
        }
        geometry.Freeze();

        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        pen.Freeze();
        dc.DrawGeometry(null, pen, geometry);
    }

    private static Point PointOnCircle(Point center, double radius, double angleDegrees)
    {
        double rad = angleDegrees * Math.PI / 180.0;
        return new Point(center.X + radius * Math.Cos(rad), center.Y + radius * Math.Sin(rad));
    }
}
