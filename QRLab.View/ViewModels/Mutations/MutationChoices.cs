using QRLab.Core.Models.Mutations;
using QRLab.View.ViewModels.Common;

namespace QRLab.View.ViewModels.Mutations;

public static class MutationChoices
{
    public static IReadOnlyList<EnumOption<PrintDefectSizeDistribution>> PrintDefectDistributions { get; } =
        Array.AsReadOnly<EnumOption<PrintDefectSizeDistribution>>(
        [
            new(PrintDefectSizeDistribution.Fixed, "Фиксированное"),
            new(PrintDefectSizeDistribution.Uniform, "Равномерное"),
            new(PrintDefectSizeDistribution.Normal, "Нормальное")
        ]);

    public static IReadOnlyList<EnumOption<OcclusionShape>> OcclusionShapes { get; } = Array.AsReadOnly<EnumOption<OcclusionShape>>(
        [
            new(OcclusionShape.Rectangle, "Прямоугольник"), 
            new(OcclusionShape.Ellipse, "Эллипс")
        ]);

    public static IReadOnlyList<EnumOption<DriftMode>> DriftModes { get; } = Array.AsReadOnly<EnumOption<DriftMode>>(
    [
        new(DriftMode.Vector, "Вектор", "coordinates-coordination-svgrepo-com"),
        new(DriftMode.Angle, "Угол", "angle-svgrepo-com")
    ]);

    public static IReadOnlyList<EnumOption<MutationKind>> Operations { get; } = Array.AsReadOnly<EnumOption<MutationKind>>(
        [
            new(MutationKind.GaussianBlur, "Размытие Гаусса", "blur"),
            new(MutationKind.SaltAndPepper, "Соль и Перец", "salt-and-pepper"),
            new(MutationKind.Occlusion, "Закрытая область", "layers"),
            new(MutationKind.JpegCompression, "Сжатие JPEG", "convert-3d-cube"),
            new(MutationKind.Contrast, "Контраст", "contrast"),
            new(MutationKind.Marker, "Маркер", "pencil"),
            new(MutationKind.Dilation, "Расширение", "bigger"),
            new(MutationKind.Erosion, "Эрозия", "smaller"),
            new(MutationKind.PrintDefects, "Деффект печати", "printer")
        ]);
    
    public static FrameLabel Original { get; } = new("Исходник", "Защищён");
    public static string Name(MutationKind kind) => Operations.Single(operation => operation.Id == kind).Name;
    public static string Describe(MutationOptions options) => options switch
    {
        GaussianBlurOptions blur => $"σ = {blur.Sigma:N1} px",
        JpegCompressionOptions jpeg => $"JPEG → PNG • качество {jpeg.Quality}",
        ContrastOptions contrast => $"Снижение {contrast.Reduction:N2} • центр {contrast.Center:N2}",
        MarkerOptions marker => $"{marker.Strokes.Count} штр. • {marker.Thickness:N1} px • {marker.Color}{Drift(marker)}",
        MorphologyOptions morphology => $"Ядро {2 * morphology.RadiusX + 1} × {2 * morphology.RadiusY + 1} px • повторений: {morphology.Iterations}",
        PrintDefectsOptions defects => $"{defects.Count} шт. • Ø {defects.Diameter:N1} px • {PrintDefectDistributions.Single(d => d.Id == defects.Distribution).Name} • разброс ±{defects.SizeVariationPercent:N0}%",
        OcclusionOptions area => $"{OcclusionShapes.Single(shape => shape.Id == area.Shape).Name} • {area.Width:N0} × {area.Height:N0}% • {area.Angle:N0}° • {area.Color}",
        SaltAndPepperOptions noise => $"{noise.DensityPercent:N1}% • белых {noise.SaltPercent:N0}%",
        _ => throw new ArgumentOutOfRangeException(nameof(options))
    };

    private static string Drift(MarkerOptions marker)
    {
        var (vx, vy) = marker.DriftSpeed();
        if (vx == 0 && vy == 0) return "";
        return marker.AutoNormalize ? " • дрейф: авто" : $" • дрейф: ({vx:N1}, {vy:N1}) px";
    }
}

public sealed record FrameLabel(string Name, string Description);
