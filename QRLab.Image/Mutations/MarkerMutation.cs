using QRLab.Core.Models.Images;
using QRLab.Core.Models.Mutations;
using SkiaSharp;

namespace QRLab.Image.Mutations;

public sealed class MarkerMutation : ImageMutation<MarkerOptions>
{
    public override MutationKind Kind => MutationKind.Marker;

    protected override RasterImage Apply(RasterImage source, MarkerOptions options)
    {
        if (options.Strokes.Count == 0) return source;
        using var image = SKImage.FromEncodedData(source.Data.Span)
            ?? throw new ArgumentException("Не удалось прочитать исходное изображение.");
        using var surface = SKSurface.Create(new SKImageInfo(source.Width, source.Height, SKColorType.Bgra8888, SKAlphaType.Opaque));
        surface.Canvas.Clear(SKColors.White);
        surface.Canvas.DrawImage(image, 0, 0);
        var (offsetX, offsetY) = ResolveOffset(source, options);
        using var paint = new SKPaint
        {
            Color = SKColor.Parse("#" + options.Color.TrimStart('#')), IsAntialias = true,
            Style = SKPaintStyle.Stroke, StrokeWidth = (float)options.Thickness,
            StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round
        };
        foreach (var stroke in options.Strokes)
        {
            // Drift is applied in pixels after the percent conversion, so strokes stay portable across image sizes.
            SKPoint Position(MarkerPoint point) => new(
                (float)(point.X * source.Width / 100 + offsetX),
                (float)(point.Y * source.Height / 100 + offsetY));
            var first = Position(stroke.Points[0]);
            if (stroke.Points.Count == 1)
            {
                surface.Canvas.DrawPoint(first, paint);
                continue;
            }
            using var path = new SKPath();
            path.MoveTo(first);
            foreach (var point in stroke.Points.Skip(1)) path.LineTo(Position(point));
            surface.Canvas.DrawPath(path, paint);
        }
        using var result = surface.Snapshot();
        using var png = result.Encode(SKEncodedImageFormat.Png, 100);
        return new RasterImage(png.AsSpan());
    }

    /// <summary>Normalization caps the speed so the stroke box stays inside the image over the whole span,
    /// ending flush with the far edge instead of crossing it.</summary>
    private static (double X, double Y) ResolveOffset(RasterImage source, MarkerOptions options)
    {
        if (!options.AutoNormalize || options.DriftSpan <= 1) return (options.DriftOffsetX, options.DriftOffsetY);
        var (vx, vy) = options.DriftSpeed();
        var magnitude = Math.Sqrt(vx * vx + vy * vy);
        if (magnitude <= 0) return (options.DriftOffsetX, options.DriftOffsetY);
        var (ux, uy) = (vx / magnitude, vy / magnitude);
        var steps = options.DriftSpan - 1;
        var (minX, minY, maxX, maxY) = StrokeBounds(source, options);
        // Free room for the stroke box along each axis of the drift; a zero axis imposes no limit.
        var room = double.PositiveInfinity;
        if (ux > 0) room = Math.Min(room, (source.Width - maxX) / (ux * steps));
        else if (ux < 0) room = Math.Min(room, minX / (-ux * steps));
        if (uy > 0) room = Math.Min(room, (source.Height - maxY) / (uy * steps));
        else if (uy < 0) room = Math.Min(room, minY / (-uy * steps));
        var scale = Math.Max(0, room) / magnitude;
        return (options.DriftOffsetX * scale, options.DriftOffsetY * scale);
    }

    /// <summary>Bounding box of all strokes in pixels, padded by the half stroke width for the round caps.</summary>
    private static (double MinX, double MinY, double MaxX, double MaxY) StrokeBounds(RasterImage source, MarkerOptions options)
    {
        var half = options.Thickness / 2;
        double minX = double.PositiveInfinity, minY = double.PositiveInfinity;
        double maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
        foreach (var stroke in options.Strokes)
            foreach (var point in stroke.Points)
            {
                var x = point.X * source.Width / 100;
                var y = point.Y * source.Height / 100;
                minX = Math.Min(minX, x - half); maxX = Math.Max(maxX, x + half);
                minY = Math.Min(minY, y - half); maxY = Math.Max(maxY, y + half);
            }
        return (minX, minY, maxX, maxY);
    }
}
