using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using QRLab.Core.Models.Mutations;
using QRLab.View.ViewModels.Common;

namespace QRLab.View.ViewModels.Mutations;

public sealed partial class MarkerSettingsViewModel(MarkerOptions options) : MutationSettingsViewModel
{
    [ObservableProperty] private string _color = options.Color;
    [ObservableProperty] private double _thickness = options.Thickness;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsVector), nameof(IsAngle))]
    private DriftMode _driftMode = options.Mode;
    [ObservableProperty] private decimal? _driftVx = (decimal)options.DriftVx;
    [ObservableProperty] private decimal? _driftVy = (decimal)options.DriftVy;
    [ObservableProperty] private decimal? _driftAngle = (decimal)options.DriftAngle;
    [ObservableProperty] private decimal? _driftStep = (decimal)options.DriftStep;
    [ObservableProperty] private bool _driftAutoNormalize = options.AutoNormalize;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StrokeCount))]
    private IReadOnlyList<MarkerStroke> _strokes = options.Strokes;

    public int StrokeCount => Strokes.Count;
    public bool IsVector => DriftMode == DriftMode.Vector;
    public bool IsAngle => DriftMode == DriftMode.Angle;
    public IReadOnlyList<EnumOption<DriftMode>> DriftModes => MutationChoices.DriftModes;
    public override MutationOptions ToOptions() => new MarkerOptions
    {
        Color = Color, Thickness = Thickness, Strokes = Strokes,
        Mode = DriftMode, DriftVx = (double)(DriftVx ?? 0), DriftVy = (double)(DriftVy ?? 0),
        DriftAngle = (double)(DriftAngle ?? 0), DriftStep = (double)(DriftStep ?? 0),
        AutoNormalize = DriftAutoNormalize
    };
    public void AddStroke(IEnumerable<MarkerPoint> points) =>
        Strokes = Array.AsReadOnly(Strokes.Append(new MarkerStroke(Array.AsReadOnly(points.ToArray()))).ToArray());
    
    [RelayCommand] private void Undo() => Strokes = [.. Strokes.SkipLast(1)];
    [RelayCommand] private void Clear() => Strokes = [];
}
