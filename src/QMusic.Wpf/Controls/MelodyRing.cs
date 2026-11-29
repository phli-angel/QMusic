using System.Windows;
using System.Windows.Media;

namespace QMusic.Wpf.Controls;

public sealed class MelodyRing : FrameworkElement
{
    private const int Samples = 360;

    public static readonly DependencyProperty StrokeProperty =
        DependencyProperty.Register(
            nameof(Stroke),
            typeof(Brush),
            typeof(MelodyRing),
            new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty AmplitudeProperty =
        DependencyProperty.Register(
            nameof(Amplitude),
            typeof(double),
            typeof(MelodyRing),
            new FrameworkPropertyMetadata(4.6d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty =
        DependencyProperty.Register(
            nameof(StrokeThickness),
            typeof(double),
            typeof(MelodyRing),
            new FrameworkPropertyMetadata(1.1d, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PhaseProperty =
        DependencyProperty.Register(
            nameof(Phase),
            typeof(double),
            typeof(MelodyRing),
            new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));

    

    public Brush Stroke
    {
        get => (Brush)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    public double Amplitude
    {
        get => (double)GetValue(AmplitudeProperty);
        set => SetValue(AmplitudeProperty, value);
    }

    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    public double Phase
    {
        get => (double)GetValue(PhaseProperty);
        set => SetValue(PhaseProperty, value);
    }

    

    protected override void OnRender(DrawingContext drawingContext)
    {
        var width = ActualWidth;
        var height = ActualHeight;
        if (width <= 0 || height <= 0 || Stroke is null)
        {
            return;
        }

        var center = new Point(width / 2, height / 2);
        var maxRadius = Math.Min(width, height) / 2 - 4;
        if (maxRadius <= 0)
        {
            return;
        }

        DrawWave(
            drawingContext,
            center,
            maxRadius,
            Amplitude,
            4,
            9,
            Phase,
            StrokeThickness * 4.8,
            0.12);
        DrawWave(
            drawingContext,
            center,
            maxRadius,
            Amplitude,
            4,
            9,
            Phase,
            StrokeThickness,
            0.86);
        DrawWave(
            drawingContext,
            center,
            maxRadius - 7,
            Amplitude * 0.56,
            6,
            11,
            Phase + 2.1,
            StrokeThickness * 0.78,
            0.46);
        DrawWave(
            drawingContext,
            center,
            maxRadius - 13,
            Amplitude * 0.34,
            3,
            7,
            Phase + 4.4,
            StrokeThickness * 0.62,
            0.24);

        var dotBrush = Stroke.Clone();
        dotBrush.Opacity *= 0.72;
        dotBrush.Freeze();
        for (var index = 0; index < 3; index++)
        {
            var angle = index * Math.PI * 2 / 3 + 0.45 +
                Math.Sin(Phase + index * 1.7) * 0.06;
            var currentRadius = maxRadius + Wave(angle, Amplitude, 4, 9, Phase);
            var point = new Point(
                center.X + Math.Cos(angle) * currentRadius,
                center.Y + Math.Sin(angle) * currentRadius);
            drawingContext.DrawEllipse(dotBrush, null, point, 1.9, 1.9);
        }
    }

    private void DrawWave(
        DrawingContext drawingContext,
        Point center,
        double radius,
        double amplitude,
        double waveA,
        double waveB,
        double phase,
        double thickness,
        double opacity)
    {
        var geometry = new StreamGeometry();
        using (var context = geometry.Open())
        {
            for (var index = 0; index < Samples; index++)
            {
                var angle = index * Math.PI * 2 / Samples;
                var currentRadius = radius + Wave(angle, amplitude, waveA, waveB, phase);
                var point = new Point(
                    center.X + Math.Cos(angle) * currentRadius,
                    center.Y + Math.Sin(angle) * currentRadius);

                if (index == 0)
                {
                    context.BeginFigure(point, isFilled: false, isClosed: true);
                }
                else
                {
                    context.LineTo(point, isStroked: true, isSmoothJoin: true);
                }
            }
        }

        geometry.Freeze();
        var brush = Stroke.Clone();
        brush.Opacity = opacity;
        brush.Freeze();
        var pen = new Pen(brush, thickness)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        pen.Freeze();
        drawingContext.DrawGeometry(null, pen, geometry);
    }

    private static double Wave(
        double angle,
        double amplitude,
        double waveA,
        double waveB,
        double phase) =>
        (Math.Sin(angle * waveA + phase) * 0.6 +
         Math.Sin(angle * waveB + phase * 1.6 + 1.1) * 0.4) * amplitude;
}