using System.Text.Json.Serialization;

namespace QRLab.Core.Models.Mutations;

/// <summary>Coordinates in percent of the image, so strokes can be applied to other sample sizes.</summary>
public sealed record MarkerPoint(double X, double Y);

public sealed record MarkerStroke(IReadOnlyList<MarkerPoint> Points);

public sealed record MarkerOptions : MutationOptions
{
    public override MutationKind Kind => MutationKind.Marker;
    public string Color { get; init; } = "#FF0000";
    public double Thickness { get; init; } = 8;
    public IReadOnlyList<MarkerStroke> Strokes { get; init; } = [];
    /// <summary>Drift speed of the drawing in pixels per sample number along each axis.</summary>
    public double DriftVx { get; init; }
    public double DriftVy { get; init; }
    public DriftMode Mode { get; init; } = DriftMode.Vector;
    /// <summary>Direction in degrees for the angle mode: 0 — вправо, 90 — вниз.</summary>
    public double DriftAngle { get; init; }
    /// <summary>Speed magnitude in pixels per sample for the angle mode.</summary>
    public double DriftStep { get; init; }
    /// <summary>Scales the speed so the drawing crosses the image edge to edge over all samples of the set.</summary>
    public bool AutoNormalize { get; init; }
    /// <summary>Number of samples in the set, stamped by the mutation service for normalization.</summary>
    [JsonIgnore] public int DriftSpan { get; private init; }
    /// <summary>Number of the set's first sample; drift counts steps from it, so the first sample stays where drawn.</summary>
    [JsonIgnore] public int DriftFirstNumber { get; private init; }
    /// <summary>Resolved shift for a concrete sample; only set by ForSample and never stored.</summary>
    [JsonIgnore] public double DriftOffsetX { get; private init; }
    [JsonIgnore] public double DriftOffsetY { get; private init; }

    /// <summary>Drift speed in pixels per sample: direction times magnitude for the selected mode.</summary>
    public (double Vx, double Vy) DriftSpeed() => Mode switch
    {
        DriftMode.Vector => (DriftVx, DriftVy),
        DriftMode.Angle => (Math.Cos(DriftAngle * Math.PI / 180) * DriftStep, Math.Sin(DriftAngle * Math.PI / 180) * DriftStep),
        _ => (0, 0)
    };

    /// <summary>Stamps the set size and its first sample number, required by drift resolution and normalization.</summary>
    public MarkerOptions WithSampleSpan(int span, int firstNumber) => this with { DriftSpan = span, DriftFirstNumber = firstNumber };

    /// <summary>Resolves the shift as a pure function of the number, so repeated resolution never accumulates.</summary>
    public override MutationOptions ForSample(int sampleNumber)
    {
        var (vx, vy) = DriftSpeed();
        if (vx == 0 && vy == 0) return this;
        var steps = sampleNumber - DriftFirstNumber;
        return this with { DriftOffsetX = vx * steps, DriftOffsetY = vy * steps };
    }

    public override void Validate()
    {
        var hex = Color?.StartsWith('#') == true ? Color[1..] : Color;
        if (hex is not { Length: 6 } || !hex.All(char.IsAsciiHexDigit))
            throw new ArgumentException("Укажите цвет маркера в формате #RRGGBB, например #FF0000.");
        if (!double.IsFinite(Thickness) || Thickness is < 0.1 or > 256)
            throw new ArgumentException("Толщина маркера должна быть от 0,1 до 256 пикселей.");
        if (!Enum.IsDefined(Mode)) throw new ArgumentException("Неизвестный режим дрейфа.");
        if (!double.IsFinite(DriftVx) || DriftVx is < -256 or > 256
            || !double.IsFinite(DriftVy) || DriftVy is < -256 or > 256)
            throw new ArgumentException("Скорость дрейфа должна быть от -256 до 256 пикселей за семпл.");
        if (!double.IsFinite(DriftAngle) || DriftAngle is < -360 or > 360)
            throw new ArgumentException("Угол дрейфа должен быть от -360 до 360 градусов.");
        if (!double.IsFinite(DriftStep) || DriftStep is < 0 or > 256)
            throw new ArgumentException("Шаг дрейфа должен быть от 0 до 256 пикселей за семпл.");
        if (Strokes is null || Strokes.Any(stroke => stroke?.Points is not { Count: > 0 }
            || stroke.Points.Any(point => point is null || !double.IsFinite(point.X) || !double.IsFinite(point.Y)
                || point.X is < 0 or > 100 || point.Y is < 0 or > 100)))
            throw new ArgumentException("Штрихи маркера должны содержать точки внутри изображения.");
    }
}
