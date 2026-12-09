using Avalonia.Input;
using QRLab.Core.Models.Mutations;
using QRLab.Test.Fixtures;
using QRLab.Core.Models.Generation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Media.Imaging;
using Avalonia.Media;
using QRLab.View.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using QRLab.Core.Models.Generation.Barcode;
using QRLab.View;
using QRLab.View.ViewModels;
using QRLab.View.ViewModels.Reading;
using QRLab.View.Views;
using Xunit;
[assembly: AvaloniaTestApplication(typeof(QRLab.Test.TestAppBuilder))]
namespace QRLab.Test;
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>().WithInterFont().UseSkia()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });
}
public sealed class WindowTests
{
    [AvaloniaFact]
    public void Pdf417ServiceOverlayColorsGuardsAndRowIndicatorsWithoutColoringWordsOrQuietZone()
    {
        var roles = new[]
        {
            QRLab.Core.Models.Recognition.ModuleRole.Guard,
            QRLab.Core.Models.Recognition.ModuleRole.RowIndicator,
            QRLab.Core.Models.Recognition.ModuleRole.Data,
            QRLab.Core.Models.Recognition.ModuleRole.ErrorCorrection,
            QRLab.Core.Models.Recognition.ModuleRole.RowIndicator,
            QRLab.Core.Models.Recognition.ModuleRole.Guard,
            QRLab.Core.Models.Recognition.ModuleRole.QuietZone
        };
        var preview = new BitmapPreview
        {
            Image = new QRLab.Core.Models.Images.BinaryImage(7, 1, new byte[1]),
            Layout = new(7, 1, roles.Select((role, index) =>
                new QRLab.Core.Models.Recognition.ModuleCell(role, index is 2 or 3 ? index - 2 : -1)).ToArray()),
            ShowModules = false, HighlightZones = true
        };
        preview.Measure(new Size(700, 100)); preview.Arrange(new Rect(0, 0, 700, 100));
        using var target = new RenderTargetBitmap(new PixelSize(700, 100));
        target.Render(preview);
        using var png = new MemoryStream();
        target.Save(png, PngBitmapEncoderOptions.Default);
        using var bitmap = SkiaSharp.SKBitmap.Decode(png.ToArray());
        foreach (var index in new[] { 0, 1, 4, 5 })
            Assert.NotEqual(SkiaSharp.SKColors.White, bitmap.GetPixel(index * 100 + 50, 50));
        foreach (var index in new[] { 2, 3, 6 })
            Assert.Equal(SkiaSharp.SKColors.White, bitmap.GetPixel(index * 100 + 50, 50));
        Assert.Equal(bitmap.GetPixel(50, 50), bitmap.GetPixel(550, 50));
        Assert.Equal(bitmap.GetPixel(150, 50), bitmap.GetPixel(450, 50));
        Assert.NotEqual(bitmap.GetPixel(50, 50), bitmap.GetPixel(150, 50));
    }

    [AvaloniaFact]
    public void Pdf417OverlaySeparatesAdjacentWordsWithoutSeparateParityHighlight()
    {
        var cells = Enumerable.Range(0, 34 * 8).Select(index =>
        {
            var x = index % 34;
            var y = index / 34;
            var word = y / 4 * 2 + x / 17;
            return new QRLab.Core.Models.Recognition.ModuleCell(
                word == 3 ? QRLab.Core.Models.Recognition.ModuleRole.ErrorCorrection : QRLab.Core.Models.Recognition.ModuleRole.Data,
                word, x % 17) { Block = 0 };
        }).ToArray();
        var preview = new BitmapPreview
        {
            Image = new QRLab.Core.Models.Images.BinaryImage(34, 8, new byte[34]),
            Layout = new(34, 8, cells), ShowModules = false, HighlightCodewords = true
        };
        preview.Measure(new Size(340, 80)); preview.Arrange(new Rect(0, 0, 340, 80));
        using (var words = Render())
        {
            Assert.NotEqual(words.GetPixel(85, 20), words.GetPixel(255, 20));
            Assert.NotEqual(words.GetPixel(85, 20), words.GetPixel(85, 60));
            Assert.NotEqual(SkiaSharp.SKColors.White, words.GetPixel(255, 60));
        }
        preview.HighlightCodewords = false;
        preview.HighlightBlocks = true;
        using var parity = Render();
        Assert.Equal(SkiaSharp.SKColors.White, parity.GetPixel(85, 20));
        Assert.Equal(SkiaSharp.SKColors.White, parity.GetPixel(255, 20));
        Assert.Equal(SkiaSharp.SKColors.White, parity.GetPixel(85, 60));
        Assert.Equal(SkiaSharp.SKColors.White, parity.GetPixel(255, 60));

        SkiaSharp.SKBitmap Render()
        {
            using var target = new RenderTargetBitmap(new PixelSize(340, 80));
            target.Render(preview);
            using var png = new MemoryStream();
            target.Save(png, PngBitmapEncoderOptions.Default);
            return SkiaSharp.SKBitmap.Decode(png.ToArray());
        }
    }

    [AvaloniaFact]
    public void ComparisonOffersPdf417ServiceZonesWithoutParityControlAndRestoresQrControls()
    {
        using var vm = TestApplicationFactory.CreateMainWindow();
        vm.Generation.Settings.Mode = GenerationMode.Single;
        vm.Generation.GenerateCommand.Execute(null);
        var qr = vm.Workspace.SelectedSample;
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show(); vm.NavigateCommand.Execute("04"); Dispatcher.UIThread.RunJobs();
            var zones = window.GetVisualDescendants().OfType<CheckBox>().Single(box => box.Name == "HighlightZonesCheckBox");
            var help = window.GetVisualDescendants().OfType<HoldButton>().Single();
            Assert.True(zones.IsEffectivelyVisible);
            zones.IsChecked = true;
            vm.Generation.Settings.Format = CodeKind.Barcode;
            vm.Generation.GenerateCommand.Execute(null);
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.True(zones.IsEffectivelyVisible);
            Assert.Equal("Служебные зоны", zones.Content);
            Assert.True(zones.IsEnabled);
            Assert.False(help.IsEffectivelyVisible);
            Assert.True(vm.Comparison.HighlightZones);
            Assert.True(vm.Comparison.Options.Codewords);
            Assert.False(vm.Comparison.Options.Blocks);
            var correction = window.GetVisualDescendants().OfType<CheckBox>().Single(box => box.Name == "HighlightBlocksCheckBox");
            Assert.False(correction.IsEffectivelyVisible);
            zones.IsChecked = false;
            Dispatcher.UIThread.RunJobs();
            Assert.All(window.GetVisualDescendants().OfType<BitmapPreview>(), preview => Assert.False(preview.HighlightZones));
            zones.IsChecked = true;
            Dispatcher.UIThread.RunJobs();
            Assert.All(window.GetVisualDescendants().OfType<BitmapPreview>(), preview => Assert.True(preview.HighlightZones));
            vm.Workspace.SelectedSample = qr;
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.True(zones.IsEffectivelyVisible);
            Assert.Equal("Служебные зоны", zones.Content);
            Assert.True(help.IsEffectivelyVisible);
            Assert.True(correction.IsEffectivelyVisible);
            Assert.Equal("Блоки коррекции", correction.Content);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RandomPerSampleCheckboxReplacesSeedButtonForBothRandomMutations()
    {
        using var vm = TestApplicationFactory.CreateMainWindow();
        vm.Generation.Settings.Mode = GenerationMode.Single;
        vm.Generation.GenerateCommand.Execute(null);
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show(); vm.NavigateCommand.Execute("02");
            foreach (var kind in new[] { MutationKind.SaltAndPepper, MutationKind.PrintDefects })
            {
                vm.Mutations.AddCommand.Execute(kind);
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                var check = Assert.Single(window.GetVisualDescendants().OfType<CheckBox>(), c => Equals(c.Content, "Случайный для каждого"));
                Assert.False(check.IsChecked);
                Assert.DoesNotContain(window.GetVisualDescendants().OfType<Button>(), button => Equals(button.Content, "Новый seed"));
                check.IsChecked = true;
                Dispatcher.UIThread.RunJobs();
                var options = vm.Mutations.SelectedOperation!.Options;
                if (options is SaltAndPepperOptions noise)
                {
                    Assert.True(noise.RandomForEachSample); Assert.Equal(MutationDefaults.Seed, noise.Seed);
                }
                else
                {
                    var defects = Assert.IsType<PrintDefectsOptions>(options);
                    Assert.True(defects.RandomForEachSample); Assert.Equal(MutationDefaults.Seed, defects.Seed);
                }
                var image = vm.Mutations.PreviewImage;
                check.IsChecked = false;
                Dispatcher.UIThread.RunJobs();
                Assert.NotSame(image, vm.Mutations.PreviewImage);
                Assert.False(vm.Workspace.HasError);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PrintDefectSettingsBindCountDiameterDistributionAndSeed()
    {
        using var vm = TestApplicationFactory.CreateMainWindow();
        vm.Generation.Settings.Mode = GenerationMode.Single;
        vm.Generation.GenerateCommand.Execute(null);
        vm.Mutations.AddCommand.Execute(MutationKind.PrintDefects);
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show(); vm.NavigateCommand.Execute("02"); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var view = Assert.Single(window.GetVisualDescendants().OfType<QRLab.View.Views.Mutations.PrintDefectsSettingsView>());
            var inputs = view.GetVisualDescendants().OfType<NumericUpDown>().ToArray();
            Assert.Equal(4, inputs.Length);
            inputs[0].Value = 12; inputs[1].Value = 4.5m; inputs[2].Value = 30; inputs[3].Value = 123;
            var distribution = Assert.Single(view.GetVisualDescendants().OfType<ComboBox>());
            Assert.Equal(3, distribution.Items.Count);
            distribution.SelectedItem = QRLab.View.ViewModels.Mutations.MutationChoices.PrintDefectDistributions.Single(d => d.Id == PrintDefectSizeDistribution.Normal);
            Dispatcher.UIThread.RunJobs();
            var options = Assert.IsType<PrintDefectsOptions>(vm.Mutations.SelectedOperation!.Options);
            Assert.Equal(12, options.Count); Assert.Equal(4.5, options.Diameter);
            Assert.Equal(30, options.SizeVariationPercent); Assert.Equal(123, options.Seed);
            Assert.Equal(PrintDefectSizeDistribution.Normal, options.Distribution);
            Assert.False(vm.Workspace.HasError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MorphologySettingsShareViewAndBindIntegerParameters()
    {
        using var vm = TestApplicationFactory.CreateMainWindow();
        vm.Generation.Settings.Mode = GenerationMode.Single;
        vm.Generation.GenerateCommand.Execute(null);
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show(); vm.NavigateCommand.Execute("02");
            foreach (var kind in new[] { MutationKind.Dilation, MutationKind.Erosion })
            {
                vm.Mutations.AddCommand.Execute(kind);
                Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                var view = Assert.Single(window.GetVisualDescendants().OfType<QRLab.View.Views.Mutations.MorphologySettingsView>());
                var inputs = view.GetVisualDescendants().OfType<NumericUpDown>().ToArray();
                Assert.Equal(3, inputs.Length);
                Assert.Equal(50, inputs[0].Maximum);
                Assert.Equal(10, inputs[2].Maximum);
                inputs[0].Value = 2; inputs[1].Value = 3; inputs[2].Value = 2;
                Dispatcher.UIThread.RunJobs();
                var options = Assert.IsAssignableFrom<MorphologyOptions>(vm.Mutations.SelectedOperation!.Options);
                Assert.Equal(kind, options.Kind);
                Assert.Equal(2, options.RadiusX);
                Assert.Equal(3, options.RadiusY);
                Assert.Equal(2, options.Iterations);
                Assert.False(vm.Workspace.HasError);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void QrMaskDropdownBindsSelectionShowsPatternTooltipAndHidesForBarcodes()
    {
        using var vm = TestApplicationFactory.CreateMainWindow();
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var mask = window.GetVisualDescendants().OfType<ComboBox>().Single(c => c.Name == "QrMaskChoice");
            var correction = window.GetVisualDescendants().OfType<ComboBox>().Single(c => c.Name == "QrCorrectionChoice");
            Assert.Equal(-1, mask.SelectedValue);
            mask.SelectedItem = vm.Generation.Settings.Qr.Masks.Single(m => m.Value == 5);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(5, vm.Generation.Settings.Qr.MaskPattern);
            vm.Generation.Settings.Qr.MaskPattern = 3;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(3, mask.SelectedValue);
            mask.IsDropDownOpen = true;
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var item = Assert.IsType<ComboBoxItem>(mask.ContainerFromIndex(4));
            var tooltipHost = item.GetVisualDescendants().OfType<Border>()
                .Single(border => ToolTip.GetTip(border) is StackPanel);
            Assert.Equal(PlacementMode.Right, ToolTip.GetPlacement(tooltipHost));
            ToolTip.SetIsOpen(tooltipHost, true);
            Dispatcher.UIThread.RunJobs();
            var tooltip = Assert.IsType<StackPanel>(ToolTip.GetTip(tooltipHost));
            var preview = Assert.Single(tooltip.GetVisualDescendants().OfType<BitmapPreview>());
            Assert.Same(vm.Generation.Settings.Qr.Masks[4].Preview, preview.Image);
            ToolTip.SetIsOpen(tooltipHost, false);
            mask.IsDropDownOpen = false;
            vm.Generation.Settings.Format = CodeKind.Barcode;
            Dispatcher.UIThread.RunJobs();
            Assert.False(mask.IsEffectivelyVisible);
            Assert.False(correction.IsEffectivelyVisible);
            var quietZone = window.GetVisualDescendants().OfType<NumericUpDown>().Single(c => c.Name == "GenerationQuietZone");
            Assert.True(quietZone.IsEffectivelyVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task RecognitionSummaryOpensFirstAndMismatchRowsAreGold()
    {
        using var vm = TestApplicationFactory.CreateMainWindow();
        vm.Generation.Settings.Count = 2;
        vm.Generation.GenerateCommand.Execute(null);
        var samples = vm.Workspace.Samples.Select(sample => sample.Preview).ToArray();
        samples[0] = samples[0] with { Content = "OTHER" };
        vm.Workspace.State.Replace("Проверка несовпадений", samples);
        vm.Reading.Settings.Timeout = 10000;
        await vm.Reading.RunCommand.ExecuteAsync(null);
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show(); vm.NavigateCommand.Execute("03"); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var tabs = window.GetVisualDescendants().OfType<TabControl>().Single(control => control.Name == "RecognitionPanels");
            Assert.Equal(0, tabs.SelectedIndex);
            var summary = Assert.IsType<ScrollViewer>(Assert.IsType<TabItem>(tabs.SelectedItem).Content);
            Assert.True(summary.Extent.Height <= summary.Viewport.Height, $"Сводка не помещается: {summary.Extent.Height} > {summary.Viewport.Height}");
            var list = window.GetVisualDescendants().OfType<ListBox>().Single(control => control.Name == "RecognitionResultsList");
            var rows = list.GetVisualDescendants().OfType<ListBoxItem>().ToArray();
            var mismatch = rows.Single(row => ReferenceEquals(row.DataContext, vm.Workspace.Samples[0]));
            Assert.Contains("mismatch", mismatch.Classes);
            Assert.Equal(Color.Parse("#493A19"), Assert.IsAssignableFrom<ISolidColorBrush>(mismatch.Background).Color);
            var filter = window.GetVisualDescendants().OfType<ComboBox>().Single(control => control.Name == "RecognitionStatusFilter");
            filter.SelectedItem = vm.Reading.Results.Filters.Single(option => option.Id == RecognitionFilter.Mismatch);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(RecognitionFilter.Mismatch, vm.Reading.Results.Filter);
            Assert.Single(vm.Reading.Results.Items);
            if (Environment.GetEnvironmentVariable("QRLAB_CAPTURE") is { } directory)
            {
                Directory.CreateDirectory(directory);
                using var bitmap = new RenderTargetBitmap(new PixelSize(1440, 940), new Vector(96, 96));
                bitmap.Render(window); using var output = File.Create(Path.Combine(directory, "reading-statuses.png"));
                bitmap.Save(output, PngBitmapEncoderOptions.Default);
            }
            tabs.SelectedIndex = 1; Dispatcher.UIThread.RunJobs();
            Assert.Contains(window.GetVisualDescendants().OfType<NumericUpDown>(), control => control.IsEffectivelyVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task ComparisonDisplaysBinaryPixelsAndInspectsTheSharedSample()
    {
        using var vm = TestApplicationFactory.CreateMainWindow();
        vm.Generation.Settings.Count = 2;
        vm.Generation.Settings.ImageWidth = vm.Generation.Settings.ImageHeight = 256;
        vm.Generation.GenerateCommand.Execute(null);
        var samples = vm.Workspace.Samples.Select(sample => sample.Preview).ToArray();
        samples[0] = samples[0] with { Frames = [new(new GaussianBlurOptions(), BitmapComparisonTests.ChangedModuleImage(samples[0], 1))] };
        vm.Workspace.State.Replace("Матрицы QR", samples);
        vm.Reading.Settings.Timeout = 10000;
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show(); vm.NavigateCommand.Execute("04"); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            var originalPlaceholder = window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "OriginalMatrixPlaceholder");
            var finalPlaceholder = window.GetVisualDescendants().OfType<TextBlock>().Single(text => text.Name == "FinalMatrixPlaceholder");
            Assert.False(originalPlaceholder.IsVisible);
            Assert.True(finalPlaceholder.IsVisible);
            Assert.Empty(window.GetVisualDescendants().OfType<Slider>());
            await vm.Reading.RunCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
            Assert.False(originalPlaceholder.IsVisible);
            Assert.False(finalPlaceholder.IsVisible);
            var previews = window.GetVisualDescendants().OfType<BitmapPreview>().ToArray();
            Assert.Equal(2, previews.Length);
            Assert.All(previews, preview => Assert.NotNull(preview.Image));
            Assert.True(vm.Comparison.Comparison!.Changed > 0);
            vm.Comparison.HighlightChanges = true;
            Dispatcher.UIThread.RunJobs();
            var final = previews.Single(preview => preview.Name == "FinalBitmapPreview");
            Assert.True(final.HighlightChanges);
            var center = final.TranslatePoint(new Point(final.Bounds.Width / 2, final.Bounds.Height / 2), window)!.Value;
            window.MouseDown(center, MouseButton.Left); window.MouseUp(center, MouseButton.Left);
            Assert.Equal(default, final.PanOffset);
            window.MouseWheel(center, new Vector(0, 2));
            Dispatcher.UIThread.RunJobs();
            Assert.All(previews, preview => Assert.Equal(1.2, preview.Zoom));
            var moved = center + new Vector(35, 20);
            window.MouseDown(center, MouseButton.Left); window.MouseMove(moved); window.MouseUp(moved, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Assert.All(previews, preview => Assert.Equal(new Vector(35, 20), preview.PanOffset));
            var original = previews.Single(preview => preview.Name == "OriginalBitmapPreview");
            var originalCenter = original.TranslatePoint(new Point(original.Bounds.Width / 2, original.Bounds.Height / 2), window)!.Value;
            window.MouseWheel(originalCenter, new Vector(0, -1)); Dispatcher.UIThread.RunJobs();
            Assert.All(previews, preview => Assert.Equal(1.1, preview.Zoom, 6));
            vm.Comparison.ResetZoomCommand.Execute(null); Dispatcher.UIThread.RunJobs();
            Assert.All(previews, preview => { Assert.Equal(1, preview.Zoom); Assert.Equal(default, preview.PanOffset); });
            vm.Comparison.HighlightZones = true; vm.Comparison.HighlightCodewords = true;
            Dispatcher.UIThread.RunJobs();
            Assert.All(previews, preview => { Assert.True(preview.HighlightZones); Assert.True(preview.HighlightCodewords); Assert.NotNull(preview.Layout); });
            if (Environment.GetEnvironmentVariable("QRLAB_CAPTURE") is { } directory)
            {
                Directory.CreateDirectory(directory);
                using var bitmap = new RenderTargetBitmap(new PixelSize(1440, 940), new Vector(96, 96));
                bitmap.Render(window);
                using var output = File.Create(Path.Combine(directory, "comparison-populated.png"));
                bitmap.Save(output, PngBitmapEncoderOptions.Default);
            }
            Assert.Equal(5, window.GetVisualDescendants().OfType<CheckBox>().Count());
            var wordsCheckBox = window.GetVisualDescendants().OfType<CheckBox>().Single(box => box.Name == "HighlightCodewordsCheckBox");
            var blocksCheckBox = window.GetVisualDescendants().OfType<CheckBox>().Single(box => box.Name == "HighlightBlocksCheckBox");
            Assert.True(blocksCheckBox.IsEnabled);
            blocksCheckBox.IsChecked = true; Dispatcher.UIThread.RunJobs();
            Assert.True(vm.Comparison.HighlightBlocks);
            Assert.False(vm.Comparison.HighlightCodewords);
            Assert.False(wordsCheckBox.IsChecked);
            Assert.All(previews, preview => Assert.True(preview.HighlightBlocks));
            Assert.All(previews, preview => Assert.False(preview.HighlightCodewords));
            wordsCheckBox.IsChecked = true; Dispatcher.UIThread.RunJobs();
            Assert.False(blocksCheckBox.IsChecked);
            Assert.False(vm.Comparison.HighlightBlocks);
            Assert.All(previews, preview => Assert.False(preview.HighlightBlocks));
            Assert.All(previews, preview => Assert.True(preview.HighlightCodewords));
            var showCodeCheckBox = window.GetVisualDescendants().OfType<CheckBox>().Single(box => box.Name == "ShowResultCodeCheckBox");
            Assert.True(showCodeCheckBox.IsChecked);
            Assert.True(vm.Comparison.ShowResultCode);
            Assert.True(final.ShowModules);
            showCodeCheckBox.IsChecked = false; Dispatcher.UIThread.RunJobs();
            Assert.False(vm.Comparison.ShowResultCode);
            Assert.False(final.ShowModules);
            Assert.True(original.ShowModules);
            Assert.True(final.HighlightCodewords);
            Assert.True(final.HighlightChanges);
            vm.Comparison.ShowResultCode = true; Dispatcher.UIThread.RunJobs();
            Assert.True(showCodeCheckBox.IsChecked);
            Assert.True(final.ShowModules);
            var legendButton = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == "QrLegendButton");
            Assert.Contains(legendButton.GetVisualDescendants().OfType<SvgIcon>(), icon => icon.Source == "info");
            var legend = Assert.IsType<Flyout>(legendButton.Flyout);
            legend.ShowAt(legendButton); Dispatcher.UIThread.RunJobs();
            Assert.True(legend.IsOpen); legend.Hide();
            var diagnostics = window.GetVisualDescendants().OfType<ItemsControl>().Single(control => control.Name == "DamageDiagnostics");
            Assert.NotEmpty(vm.Comparison.Sections);
            Assert.Same(vm.Workspace.SelectedSample!.Result!.Inspection!.Sections, vm.Comparison.Sections);
            Assert.Same(vm.Workspace.SelectedSample.Result.Inspection.Modules, vm.Comparison.Comparison);
            Assert.Contains(vm.Comparison.Sections.SelectMany(section => section.Parameters), value => value.Name == "Предел коррекции ошибок");
            var dataCard = diagnostics.GetVisualAncestors().OfType<Border>().First(border => border.Classes.Contains("card"));
            Assert.Contains(dataCard.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "Данные распознавания");
            vm.Workspace.NextCommand.Execute(null); Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, vm.Comparison.Comparison!.Changed);
            Assert.Same(vm.Workspace.SelectedSample!.State.FinalBitmap, final.Image);
            vm.Mutations.AddCommand.Execute(MutationKind.GaussianBlur); Dispatcher.UIThread.RunJobs();
            Assert.False(originalPlaceholder.IsVisible);
            Assert.True(finalPlaceholder.IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void LogoMenuControlsWindowWithoutSystemChrome()
    {
        var window = new MainWindow { DataContext = TestApplicationFactory.CreateMainWindow() };
        try
        {
            window.Show();
            Assert.Equal(WindowDecorations.BorderOnly, window.WindowDecorations);
            Assert.True(window.ExtendClientAreaToDecorationsHint);
            Assert.NotNull(window.Icon);
            var button = window.FindControl<Button>("WindowMenuButton")!;
            var menu = Assert.IsType<MenuFlyout>(button.Flyout);
            menu.ShowAt(button);
            Dispatcher.UIThread.RunJobs();
            var items = menu.Items.OfType<MenuItem>().ToArray();
            Assert.Equal(new[] { "Выход", "Свернуть", "Развернуть" }, items.Select(item => item.Header));
            items[2].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(WindowState.Maximized, window.WindowState);
            Assert.Equal("Восстановить", items[2].Header);
            items[2].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(WindowState.Normal, window.WindowState);
            Assert.Equal("Развернуть", items[2].Header);
            items[1].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            Assert.Equal(WindowState.Minimized, window.WindowState);
            window.WindowState = WindowState.Normal;
            items[0].RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(MenuItem.ClickEvent));
            Assert.False(window.IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TitleBarWindowControlButtonsControlWindowAndHighlightOnHover()
    {
        var window = new MainWindow { DataContext = TestApplicationFactory.CreateMainWindow() };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var titleBar = window.FindControl<Border>("TitleBar")!;
            Assert.DoesNotContain(titleBar.GetVisualDescendants().OfType<TextBlock>(), text => text.Text == "●");

            var minimize = window.FindControl<Button>("MinimizeWindowButton")!;
            var maximize = window.FindControl<Button>("MaximizeWindowButton")!;
            var close = window.FindControl<Button>("CloseWindowButton")!;

            var buttons = new[] { (minimize, "minimize", "#343E41"), (maximize, "maximize", "#343E41"), (close, "close", "#75D9BE") };
            foreach (var (button, expectedSource, expectedHoverColor) in buttons)
            {
                var icon = Assert.Single(button.GetVisualDescendants().OfType<SvgIcon>());
                Assert.Equal(expectedSource, icon.Source);
                Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(icon.Foreground).Color);

                var presenter = button.GetVisualDescendants().OfType<Avalonia.Controls.Presenters.ContentPresenter>().Single();
                Assert.Equal(Colors.Transparent, Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color);

                var center = button.TranslatePoint(new Point(button.Bounds.Width / 2, button.Bounds.Height / 2), window)!.Value;
                window.MouseMove(center);
                Dispatcher.UIThread.RunJobs();
                Assert.True(button.IsPointerOver);
                Assert.Equal(Color.Parse(expectedHoverColor), Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color);
                Assert.Equal(Colors.White, Assert.IsAssignableFrom<ISolidColorBrush>(icon.Foreground).Color);
            }

            maximize.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(WindowState.Maximized, window.WindowState);
            Assert.Equal("Восстановить", Avalonia.Automation.AutomationProperties.GetName(maximize));

            maximize.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(WindowState.Normal, window.WindowState);
            Assert.Equal("Развернуть", Avalonia.Automation.AutomationProperties.GetName(maximize));

            minimize.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(WindowState.Minimized, window.WindowState);
            window.WindowState = WindowState.Normal;

            close.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.False(window.IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AllThreeScreensLoadAndNavigationChangesVisibleContent()
    {
        var vm = TestApplicationFactory.CreateMainWindow();
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show();
            foreach (var screen in vm.Screens)
            {
                var navigation = window.GetVisualDescendants().OfType<ListBox>().Single(l => l.Classes.Contains("nav"));
                navigation.SelectedItem = screen;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.Same(screen, vm.SelectedScreen);
                var navIcons = navigation.GetVisualDescendants().OfType<SvgIcon>().ToArray();
                Assert.Equal(4, navIcons.Length);
                Assert.All(navIcons, icon =>
                {
                    var item = icon.GetVisualAncestors().OfType<ListBoxItem>().First();
                    var expected = Color.Parse(item.IsSelected ? "#75D9BE" : "#86928F");
                    Assert.Equal(expected, Assert.IsAssignableFrom<ISolidColorBrush>(icon.Foreground).Color);
                    var caption = item.GetVisualDescendants().OfType<TextBlock>().Single();
                    Assert.Equal(expected, Assert.IsAssignableFrom<ISolidColorBrush>(caption.Foreground).Color);
                });
                var text = window.GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text).ToList();
                Assert.Contains(screen.Title, text);
                Assert.DoesNotContain(text, t => t?.Contains("Функциональность будет добавлена") == true);
                if (screen == vm.Comparison) Assert.Equal(2, window.GetVisualDescendants().OfType<BitmapPreview>().Count());
                else if (screen != vm.Reading) Assert.NotEmpty(window.GetVisualDescendants().OfType<QRLab.View.Controls.RasterPreview>());
                if (Environment.GetEnvironmentVariable("QRLAB_CAPTURE") is { } directory)
                {
                    Directory.CreateDirectory(directory);
                    using var bitmap = new RenderTargetBitmap(new PixelSize(1440, 940), new Vector(96, 96));
                    bitmap.Render(window); using var output = File.Create(Path.Combine(directory, $"screen-{screen.Number}.png")); bitmap.Save(output, PngBitmapEncoderOptions.Default);
                }
            }
        }
        finally { window.Close(); }
    }
    [AvaloniaFact]
    public void GenerationSelectionsBindEnumsInBothDirections()
    {
        var vm = TestApplicationFactory.CreateMainWindow();
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show();
            Dispatcher.UIThread.RunJobs();
            var formatList = window.GetVisualDescendants().OfType<ListBox>()
                .Single(list => ReferenceEquals(list.ItemsSource, vm.Generation.Settings.Formats));
            formatList.SelectedItem = vm.Generation.Settings.Formats.Single(option => option.Id == CodeKind.Barcode);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(CodeKind.Barcode, vm.Generation.Settings.Format);

            var barcodeCombo = window.GetVisualDescendants().OfType<ComboBox>()
                .Single(combo => ReferenceEquals(combo.ItemsSource, vm.Generation.Settings.Barcode.Types));
            barcodeCombo.SelectedItem = vm.Generation.Settings.Barcode.Types.Single(option => option.Id == BarcodeType.Pdf417);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(BarcodeType.Pdf417, vm.Generation.Settings.Barcode.Type);
            Assert.IsType<Pdf417GenerationOptions>(vm.Generation.Settings.ToOptions());

            vm.Generation.Settings.Format = CodeKind.QrCode;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(CodeKind.QrCode, formatList.SelectedValue);

            var sourceCombo = window.GetVisualDescendants().OfType<ComboBox>()
                .Single(combo => ReferenceEquals(combo.ItemsSource, vm.Generation.Settings.Sources));
            sourceCombo.SelectedItem = vm.Generation.Settings.Sources.Single(option => option.Id == ContentSource.Text);
            Dispatcher.UIThread.RunJobs();
            vm.Generation.Settings.Mode = GenerationMode.Single;
            vm.Generation.Settings.Template = "Literal-{num}";
            vm.Generation.GenerateCommand.Execute(null);
            Assert.Equal(ContentSource.Text, vm.Generation.Settings.Source);
            Assert.Equal("Literal-{num}", Assert.Single(vm.Workspace.Samples).Content);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void EveryMainPreviewCanPanZoomAndResetWithoutEditingTheImage()
    {
        var vm = TestApplicationFactory.CreateMainWindow();
        vm.Generation.Settings.Count = 3; vm.Generation.Settings.ImageWidth = 512; vm.Generation.Settings.ImageHeight = 384;
        vm.Generation.GenerateCommand.Execute(null);
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show();
            foreach (var (screen, name) in new[] { ("01", "GenerationPreview"), ("02", "MutationPreview"), ("03", "ReadingPreview") })
            {
                vm.NavigateCommand.Execute(screen); Dispatcher.UIThread.RunJobs(); window.UpdateLayout();
                var preview = window.GetVisualDescendants().OfType<RasterPreview>().Single(control => control.Name == name);
                var start = preview.TranslatePoint(new Point(preview.Bounds.Width / 2, preview.Bounds.Height / 2), window)!.Value;
                var end = start + new Vector(35, 20);
                window.MouseDown(start, MouseButton.Left); window.MouseMove(end); window.MouseUp(end, MouseButton.Left);
                Assert.Equal(new Vector(35, 20), preview.PanOffset);
                window.MouseWheel(end, new Vector(0, 2));
                Assert.True(preview.Zoom > 1);
                var reset = window.GetVisualDescendants().OfType<Button>().Single(button => ReferenceEquals(button.Command, preview.ResetViewCommand));
                reset.Command!.Execute(null);
                Assert.Equal(default(Vector), preview.PanOffset); Assert.Equal(1, preview.Zoom);
                Assert.Empty(vm.Mutations.Operations);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MutationSampleNumberAndArrowsStayInSync()
    {
        var vm = TestApplicationFactory.CreateMainWindow();
        vm.Generation.Settings.Count = 3; vm.Generation.Settings.ImageWidth = 256; vm.Generation.Settings.ImageHeight = 256;
        vm.Generation.GenerateCommand.Execute(null);
        var window = new MainWindow { DataContext = vm };
        try
        {
            window.Show(); vm.NavigateCommand.Execute("02"); Dispatcher.UIThread.RunJobs();
            var position = window.GetVisualDescendants().OfType<TextBlock>().Single(control => control.Text == "1 / 3");
            var next = window.GetVisualDescendants().OfType<Button>().Single(button => ReferenceEquals(button.Command, vm.Workspace.NextCommand));
            var previous = window.GetVisualDescendants().OfType<Button>().Single(button => ReferenceEquals(button.Command, vm.Workspace.PreviousCommand));
            Assert.False(previous.IsEffectivelyEnabled); Assert.True(next.IsEffectivelyEnabled);
            next.Command!.Execute(null); Dispatcher.UIThread.RunJobs();
            Assert.Same(vm.Workspace.Samples[1], vm.Workspace.SelectedSample);
            Assert.Equal("2 / 3", position.Text);
            next.Command.Execute(null); Dispatcher.UIThread.RunJobs();
            Assert.Same(vm.Workspace.Samples[2], vm.Workspace.SelectedSample);
            Assert.Equal("3 / 3", position.Text); Assert.False(next.IsEffectivelyEnabled);
            previous.Command!.Execute(null); Dispatcher.UIThread.RunJobs();
            Assert.Equal("2 / 3", position.Text); Assert.True(next.IsEffectivelyEnabled);
            vm.Workspace.SampleNumber = 100;
            Assert.Same(vm.Workspace.Samples[1], vm.Workspace.SelectedSample);
            Assert.Equal(3, vm.Workspace.SampleCount);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task NavigationButtonsAndFrameSelectionKeepSharedSample()
    {
        var vm = TestApplicationFactory.CreateMainWindow();
        var window = new MainWindow { DataContext = vm };
        var savedSet = Path.Combine(Path.GetTempPath(), $"QRLab.Tests-{Guid.NewGuid():N}");
        try
        {
            window.Show(); Dispatcher.UIThread.RunJobs();
            var button = window.GetVisualDescendants().OfType<Button>().Single(b => b.Command == vm.NavigateCommand && Equals(b.CommandParameter, "02"));
            Assert.NotNull(button.Command); button.Command.Execute(button.CommandParameter);
            Dispatcher.UIThread.RunJobs();
            Assert.Same(vm.Mutations, vm.SelectedScreen);
            Assert.NotNull(vm.Workspace.SelectedSample);
            vm.Mutations.AddCommand.Execute(MutationKind.SaltAndPepper);
            vm.Mutations.Noise.DensityPercent = 19;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(19, Assert.IsType<SaltAndPepperOptions>(vm.Mutations.Operations.Last().Options).DensityPercent);
            Assert.NotSame(vm.Workspace.SelectedSample!.OriginalImage, vm.Mutations.PreviewImage);
            vm.Mutations.AddCommand.Execute(MutationKind.GaussianBlur);
            var blurred = vm.Mutations.PreviewImage;
            vm.Mutations.GaussianBlur.Sigma = 3;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(3, Assert.IsType<GaussianBlurOptions>(vm.Mutations.SelectedOperation!.Options).Sigma);
            Assert.NotSame(blurred, vm.Mutations.PreviewImage);
            Assert.NotNull(vm.Mutations.SelectedOperation);
            vm.Mutations.SelectedFrame = vm.Mutations.Frames[0];
            Assert.Null(vm.Mutations.SelectedOperation);
            Assert.Same(vm.Workspace.SelectedSample.OriginalImage, vm.Mutations.PreviewImage);
            vm.Workspace.NextCommand.Execute(null);
            Dispatcher.UIThread.RunJobs();
            Assert.NotNull(vm.Workspace.SelectedSample);
            vm.NavigateCommand.Execute("03");
            await vm.Reading.RunCommand.ExecuteAsync(null);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(120, vm.Reading.Results.Checked);
            var selected = vm.Workspace.SelectedSample;
            vm.Reading.Results.Filter = RecognitionFilter.NotFound; vm.Reading.Results.Search = "no-match";
            Dispatcher.UIThread.RunJobs();
            Assert.Same(selected, vm.Workspace.SelectedSample);
            vm.NavigateCommand.Execute("01"); Dispatcher.UIThread.RunJobs();
            vm.Generation.OpenLibraryCommand.Execute(null); Dispatcher.UIThread.RunJobs();
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => b.Command == vm.Generation.LoadSetCommand);
            vm.Generation.LoadSetCommand.Execute(vm.Generation.LibrarySets[0]); Dispatcher.UIThread.RunJobs();
            Assert.Equal(12, vm.Workspace.Samples.Count);
            vm.Generation.ExportCommand.Execute(null); Dispatcher.UIThread.RunJobs();
            Assert.Contains(window.GetVisualDescendants().OfType<Button>(), b => b.Command == vm.Generation.ConfirmExportCommand);
            vm.Generation.ExportDestination = savedSet;
            await vm.Generation.ConfirmExportCommand.ExecuteAsync(null); Dispatcher.UIThread.RunJobs();
            Assert.False(vm.Generation.IsExportOpen);
            Assert.Contains("Сохранён набор", vm.Workspace.Notice);
            Assert.True(File.Exists(Path.Combine(savedSet, "qrlab-set.json")));
        }
        finally
        {
            window.Close();
            if (Directory.Exists(savedSet)) Directory.Delete(savedSet, recursive: true);
        }
    }
}
