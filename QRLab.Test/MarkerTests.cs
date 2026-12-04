using QRLab.Core.Models.Generation.Qrcode;
using QRLab.Core.Models.Images;
using QRLab.Core.Models.Mutations;
using QRLab.Core.Models.Samples;
using QRLab.Core.Services;
using QRLab.Image.Mutations;
using QRLab.Test.Fixtures;
using QRLab.View.ViewModels.Mutations;
using SkiaSharp;
using Xunit;

namespace QRLab.Test;

public sealed class MarkerTests
{
    [Fact]
    public void MarkerDrawsSeparateStrokesAndDotsWithRequestedColorAndThickness()
    {
        var source = WhiteImage(100);
        var before = source.Data.ToArray();
        var options = new MarkerOptions
        {
            Color = "#123456", Thickness = 10,
            Strokes = [new([new(10, 50), new(90, 50)]), new([new(20, 20)])]
        };
        var result = new MarkerMutation().Apply(source, options);
        using var pixels = SKBitmap.Decode(result.Data.Span);
        var color = new SKColor(0x12, 0x34, 0x56);
        Assert.Equal(color, pixels.GetPixel(50, 50));
        Assert.Equal(color, pixels.GetPixel(50, 53));
        Assert.Equal(SKColors.White, pixels.GetPixel(50, 58));
        Assert.Equal(color, pixels.GetPixel(20, 20));
        Assert.Equal(SKColors.White, pixels.GetPixel(15, 35));
        Assert.Equal(before, source.Data.ToArray());
        Assert.Equal(source.Width, result.Width);
        Assert.Equal(source.Height, result.Height);
        var larger = new MarkerMutation().Apply(WhiteImage(200), options);
        using var largePixels = SKBitmap.Decode(larger.Data.Span);
        Assert.Equal(color, largePixels.GetPixel(100, 100));
        Assert.Equal(color, largePixels.GetPixel(40, 40));
    }

    [Fact]
    public void DriftShiftsTheDrawingByTheSampleNumber()
    {
        var source = WhiteImage(100);
        var mutation = new MarkerMutation();
        var options = new MarkerOptions
        {
            Color = "#123456", Thickness = 10, Strokes = [new([new(50, 50)])], DriftVx = 5, DriftVy = 10
        };
        var color = new SKColor(0x12, 0x34, 0x56);
        using (var pixels = SKBitmap.Decode(mutation.Apply(source, options).Data.Span))
            Assert.Equal(color, pixels.GetPixel(50, 50));
        var sample = Assert.IsType<MarkerOptions>(options.ForSample(2));
        Assert.Equal(10, sample.DriftOffsetX);
        Assert.Equal(20, sample.DriftOffsetY);
        Assert.Equal(5, options.DriftVx);
        Assert.Equal(10, options.DriftVy);
        Assert.Equal(sample, sample.ForSample(2));
        Assert.Equal(50, Assert.IsType<MarkerOptions>(options.ForSample(10)).DriftOffsetX);
        var still = new MarkerOptions { Strokes = [new([new(50, 50)])] };
        Assert.Same(still, still.ForSample(3));
        // Drift counts steps from the set's first sample: it stays where drawn, the last one moves the most.
        var stamped = options.WithSampleSpan(4, 1);
        Assert.Equal(0, Assert.IsType<MarkerOptions>(stamped.ForSample(1)).DriftOffsetX);
        Assert.Equal(15, Assert.IsType<MarkerOptions>(stamped.ForSample(4)).DriftOffsetX);
        Assert.Equal(30, Assert.IsType<MarkerOptions>(stamped.ForSample(4)).DriftOffsetY);
        using (var pixels = SKBitmap.Decode(mutation.Apply(source, (MarkerOptions)options.ForSample(2)).Data.Span))
        {
            Assert.Equal(color, pixels.GetPixel(60, 70));
            Assert.Equal(SKColors.White, pixels.GetPixel(50, 50));
        }
        using (var pixels = SKBitmap.Decode(mutation.Apply(source, (MarkerOptions)options.ForSample(40)).Data.Span))
            Assert.Equal(SKColors.White, pixels.GetPixel(50, 50));
    }

    [Fact]
    public void AngleDriftFollowsDirectionAndStep()
    {
        var horizontal = new MarkerOptions { Mode = DriftMode.Angle, DriftAngle = 0, DriftStep = 12 };
        Assert.Equal((12d, 0d), horizontal.DriftSpeed());
        Assert.Equal(36, Assert.IsType<MarkerOptions>(horizontal.ForSample(3)).DriftOffsetX);
        var falling = new MarkerOptions { Mode = DriftMode.Angle, DriftAngle = 90, DriftStep = 12 };
        var (vx, vy) = falling.DriftSpeed();
        Assert.Equal(0, vx, 12);
        Assert.Equal(12, vy, 12);
        Assert.Equal(-12, new MarkerOptions { Mode = DriftMode.Angle, DriftAngle = 180, DriftStep = 12 }.DriftSpeed().Vx);
        Assert.Equal((3d, 4d), new MarkerOptions { DriftVx = 3, DriftVy = 4 }.DriftSpeed());
    }

    [Fact]
    public async Task DriftNormalizationSpansTheImageAcrossAllSamples()
    {
        var workspace = new SampleWorkspace();
        workspace.Replace("Дрейф", Enumerable.Range(1, 3).Select(number => new SamplePreview(
            number, $"M-{number:0000}", "x", WhiteImage(200), [], new QrGenerationOptions())).ToArray());
        var service = new MutationService(workspace, TestApplicationFactory.CreateImageMutations());
        var options = new MarkerOptions
        {
            Color = "#123456", Thickness = 10, Strokes = [new([new(25, 50)])],
            Mode = DriftMode.Angle, DriftAngle = 0, DriftStep = 25, AutoNormalize = true
        };
        service.Add(workspace.Samples[0], options);
        Assert.Equal(2, await service.ApplyToOthersAsync(workspace.Samples[0]));
        var color = new SKColor(0x12, 0x34, 0x56);
        Assert.All(workspace.Samples, sample =>
            Assert.Equal(0, Assert.IsType<MarkerOptions>(Assert.Single(sample.Mutations.Frames).Options).DriftSpan));
        // Нормализация по боксу штриха: центр (50, 100), с толщиной 10 бокс до x=55,
        // запас 200 − 55 = 145 px на 2 шага → 72,5 px за шаг; первый семпл остаётся на месте.
        Assert.Equal(color, PixelAt(workspace.Samples[0].Image, 50, 100));
        Assert.Equal(SKColors.White, PixelAt(workspace.Samples[0].Image, 150, 100));
        Assert.Equal(color, PixelAt(workspace.Samples[1].Image, 122, 100));
        Assert.Equal(color, PixelAt(workspace.Samples[2].Image, 195, 100));
        Assert.Equal(color, PixelAt(workspace.Samples[2].Image, 197, 100));
        Assert.NotEqual(SKColors.White, PixelAt(workspace.Samples[2].Image, 199, 100));
        Assert.Equal(SKColors.White, PixelAt(workspace.Samples[2].Image, 50, 100));
    }

    [Fact]
    public void MarkerRejectsInvalidOptionsAndEmptyMarkerPreservesImage()
    {
        var source = WhiteImage(100);
        var mutation = new MarkerMutation();
        Assert.Same(source, mutation.Apply(source, new MarkerOptions()));
        foreach (var options in new MarkerOptions[]
        {
            new() { Color = "#GG0000" }, new() { Color = "red" },
            new() { Thickness = 0 }, new() { Thickness = double.NaN },
            new() { Thickness = 257 }, new() { Thickness = double.PositiveInfinity },
            new() { DriftVx = 257 }, new() { DriftVy = -257 }, new() { DriftVy = double.NaN },
            new() { Mode = DriftMode.Angle, DriftAngle = 361 }, new() { Mode = DriftMode.Angle, DriftAngle = double.NaN },
            new() { Mode = DriftMode.Angle, DriftStep = 257 }, new() { Mode = DriftMode.Angle, DriftStep = -1 },
            new() { Mode = (DriftMode)42 },
            new() { Strokes = [new([])] }, new() { Strokes = [new([new(-1, 30)])] },
            new() { Strokes = [new([new(50, double.NaN)])] }, new() { Strokes = [new([new(50, 101)])] }
        }) Assert.Throws<ArgumentException>(() => mutation.Apply(source, options));
    }

    [Fact]
    public async Task MarkerEditsRebuildFollowingFramesAndApplyToOtherSamples()
    {
        using var vm = TestApplicationFactory.CreateMainWindow();
        vm.Generation.Settings.Count = 2;
        vm.Generation.GenerateCommand.Execute(null);
        var editor = vm.Mutations;
        editor.AddCommand.Execute(MutationKind.Marker);
        var first = editor.Operations[0];
        editor.AddCommand.Execute(MutationKind.GaussianBlur);
        var oldTail = editor.Operations[1].Image;
        editor.SelectedOperation = first;
        var marker = Assert.IsType<MarkerSettingsViewModel>(editor.SelectedSettings);
        marker.AddStroke([new(20, 30), new(60, 70)]);
        Assert.NotSame(oldTail, editor.Operations[1].Image);
        marker.Color = "#123456";
        marker.Thickness = 12;
        var options = Assert.IsType<MarkerOptions>(editor.Operations[0].Options);
        Assert.Single(options.Strokes);
        Assert.Equal(12, options.Thickness);
        var valid = editor.PreviewImage;
        marker.Color = "#";
        Assert.Same(valid, editor.PreviewImage);
        Assert.True(vm.Workspace.HasError);
        marker.Color = "#123456";
        await editor.ApplyCommand.ExecuteAsync(null);
        Assert.All(vm.Workspace.Samples, sample => Assert.Single(Assert.IsType<MarkerOptions>(sample.Operations[0].Options).Strokes));
        editor.AddCommand.Execute(MutationKind.Marker);
        var newMarker = Assert.IsType<MarkerOptions>(editor.SelectedOperation!.Options);
        Assert.Empty(newMarker.Strokes);
        Assert.Equal("#123456", newMarker.Color);
        Assert.Equal(12, newMarker.Thickness);
        Assert.Single(Assert.IsType<MarkerOptions>(editor.Operations[0].Options).Strokes);
        editor.UndoCommand.Execute(null);
        editor.UndoCommand.Execute(null);
        editor.UndoCommand.Execute(null);
        editor.RedoCommand.Execute(null);
        Assert.Single(Assert.IsType<MarkerSettingsViewModel>(editor.SelectedSettings).Strokes);
        Assert.Equal("#123456", Assert.IsType<MarkerSettingsViewModel>(editor.SelectedSettings).Color);
    }

    [Fact]
    public void MarkerStrokesAndImageSurviveSavingAndLoading()
    {
        var folder = Path.Combine(Path.GetTempPath(), $"QRLab.Marker-{Guid.NewGuid():N}");
        try
        {
            using var vm = TestApplicationFactory.CreateMainWindow();
            vm.Generation.Settings.Mode = QRLab.Core.Models.Generation.GenerationMode.Single;
            vm.Generation.GenerateCommand.Execute(null);
            vm.Mutations.AddCommand.Execute(MutationKind.Marker);
            var marker = Assert.IsType<MarkerSettingsViewModel>(vm.Mutations.SelectedSettings);
            marker.AddStroke([new(10, 20), new(70, 80)]);
            marker.DriftMode = DriftMode.Angle;
            marker.DriftAngle = 30;
            marker.DriftStep = 4;
            marker.DriftAutoNormalize = true;
            var preview = vm.Workspace.SelectedSample!.Preview with
            {
                Frames = vm.Workspace.SelectedSample.State.Mutations.Frames
            };
            var storage = TestApplicationFactory.CreateStorage();
            storage.Save([preview], new(folder));
            var loaded = Assert.Single(storage.Load(folder).Samples);
            var frame = Assert.Single(loaded.Frames);
            var options = Assert.IsType<MarkerOptions>(frame.Options);
            Assert.Equal(marker.Strokes[0].Points, Assert.Single(options.Strokes).Points);
            Assert.Equal(marker.Color, options.Color);
            Assert.Equal(marker.Thickness, options.Thickness);
            Assert.Equal(DriftMode.Angle, options.Mode);
            Assert.Equal(30, options.DriftAngle);
            Assert.Equal(4, options.DriftStep);
            Assert.True(options.AutoNormalize);
            Assert.Equal(0, options.DriftOffsetX);
            Assert.Equal(vm.Mutations.PreviewImage!.Data.ToArray(), frame.Image.Data.ToArray());
        }
        finally { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
    }

    private static SKColor PixelAt(RasterImage image, int x, int y)
    {
        using var pixels = SKBitmap.Decode(image.Data.Span);
        return pixels.GetPixel(x, y);
    }

    private static RasterImage WhiteImage(int size)
    {
        using var surface = SKSurface.Create(new SKImageInfo(size, size));
        surface.Canvas.Clear(SKColors.White);
        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 100);
        return new RasterImage(png.AsSpan());
    }
}
