using System.IO;
using System.IO.Packaging;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using OttoStart.Core.Inventory;
using OttoStart.Core.Settings;
using OttoStart.Core.State;
using OttoStart.Host;
using OttoStart.Icons;
using OttoStart.Panel;
using OttoStart.Preferences;
using OttoStart.Tests.Host;
using OttoStart.Tests.Icons;
using OttoStart.Tests.Panel;
using OttoStart.Tests.Theme;
using OttoStart.ViewModels;

namespace OttoStart.Tests.Preferences;

/// <summary>
/// The settings window's XAML: loads with the app's theme, and its controls bind to the view model. The windows are built
/// but never shown (no focus is taken on the real desktop); settings and the Run key are temp files and fakes.
/// One Application is allowed per process and belongs to the thread that made it, so every scenario runs in one test, on one
/// STA thread.
/// </summary>
[Collection(ThemeLoading.Name)]
public sealed class SettingsWindowTests
{
    private sealed record Scene(SettingsWindow Window, SettingsViewModel Vm, AppSettings Settings);

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
                yield return match;
            foreach (var nested in Descendants<T>(child))
                yield return nested;
        }
    }

    private static Scene Build(List<TempFolder> dirs)
    {
        var dir = new TempFolder(); // each scene has its own settings.json
        dirs.Add(dir);
        var log = new Logger(Path.Combine(dir.Path, "log.txt"));
        var settings = new AppSettings(new SettingsStore(Path.Combine(dir.Path, "settings.json")), log);
        var vm = new SettingsViewModel(settings, new StartupRegistration(new FakeRunKey(), @"C:\Test\OttoStart.exe"), log);
        var window = new SettingsWindow(vm);
        var root = (FrameworkElement)window.Content;
        root.Measure(new Size(520, double.PositiveInfinity));
        root.Arrange(new Rect(0, 0, 520, root.DesiredSize.Height));
        root.UpdateLayout();
        return new Scene(window, vm, settings);
    }

    private static T Named<T>(Scene scene, string name) where T : class => (T)scene.Window.FindName(name);

    [Fact]
    public void Window_LoadsWithTheTheme_AndItsControlsBehave() => UiThread.Run(() =>
    {
        _ = PackUriHelper.UriSchemePack;
        // The app's resources (App.xaml): colours, then the control styles.
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        app.Resources.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(new Uri("/OttoStart;component/Theme/Colors.xaml", UriKind.Relative)));
        app.Resources.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(new Uri("/OttoStart;component/Theme/Controls.xaml", UriKind.Relative)));
        var dirs = new List<TempFolder>();

        Chrome(Build(dirs));
        Names(Build(dirs));
        TogglesWriteThrough(Build(dirs));
        Steppers(Build(dirs));
        Automation(Build(dirs));
        PositionBox(Build(dirs));
        PanelGrids();
        PanelWindowScenarios.Run();
        dirs.ForEach(d => d.Dispose());
    });

    private static void Chrome(Scene s)
    {
        Assert.Equal("Otto Start settings", s.Window.Title);
        Assert.Equal(520, s.Window.Width);
        Assert.Equal(ResizeMode.NoResize, s.Window.ResizeMode);
        Assert.Equal(SizeToContent.Height, s.Window.SizeToContent);
        Assert.True(s.Window.ShowInTaskbar);
        Assert.True(((FrameworkElement)s.Window.Content).DesiredSize.Height > 300);
    }

    private static void Names(Scene s)
    {
        var replace = Named<ToggleButton>(s, "ReplaceToggle");
        Assert.Equal("Replace the Windows Start button", AutomationProperties.GetName(replace));
        Assert.Equal("Start Otto Start when I sign in", AutomationProperties.GetName(Named<ToggleButton>(s, "StartupToggle")));
        Assert.Equal("Pinned columns", AutomationProperties.GetName(Named<Slider>(s, "ColumnsStepper")));
        Assert.Equal("Pinned rows before Show all", AutomationProperties.GetName(Named<Slider>(s, "RowsStepper")));
        Assert.Equal("Menu height", AutomationProperties.GetName(Named<Slider>(s, "HeightSlider")));
        Assert.Equal("Position", AutomationProperties.GetName(Named<ComboBox>(s, "PositionBox")));
        Assert.Equal(40, replace.ActualWidth);
        Assert.Equal(20, replace.ActualHeight);
    }

    private static void TogglesWriteThrough(Scene s)
    {
        var replace = Named<ToggleButton>(s, "ReplaceToggle");
        Assert.False(replace.IsChecked);

        replace.IsChecked = true;

        Assert.True(s.Vm.ReplaceStartButton);
        Assert.True(s.Settings.Current.ReplaceStartButton);
    }

    private static void Steppers(Scene s)
    {
        var columns = Named<Slider>(s, "ColumnsStepper");
        var rows = Named<Slider>(s, "RowsStepper");
        var height = Named<Slider>(s, "HeightSlider");

        Assert.Equal((4.0, 8.0, 8.0), (columns.Minimum, columns.Maximum, columns.Value));
        Assert.Equal((1.0, 5.0, 4.0), (rows.Minimum, rows.Maximum, rows.Value));
        Assert.Equal((50.0, 90.0, 75.0, 5.0), (height.Minimum, height.Maximum, height.Value, height.TickFrequency));

        var buttons = Descendants<RepeatButton>(columns).Where(b => b.Command is not null).ToList();
        Assert.Equal(2, buttons.Count);
        Assert.True(buttons[0].IsEnabled);   // minus: 8 is above 4
        Assert.False(buttons[1].IsEnabled);  // plus: 8 is the maximum

        columns.Value = 7;

        Assert.Equal(7, s.Vm.PinnedColumns);
        Assert.Equal(7, s.Settings.Current.PinnedColumns);
        Assert.True(buttons[1].IsEnabled);

        columns.Value = 4;
        Assert.False(buttons[0].IsEnabled);  // minus: at the minimum
    }

    private static void Automation(Scene s)
    {
        var stepper = UIElementAutomationPeer.CreatePeerForElement(Named<Slider>(s, "ColumnsStepper"));
        var range = (IRangeValueProvider)stepper.GetPattern(PatternInterface.RangeValue);
        Assert.Equal(8, range.Value);
        Assert.Equal(4, range.Minimum);
        Assert.Equal(8, range.Maximum);

        var toggle = UIElementAutomationPeer.CreatePeerForElement(Named<ToggleButton>(s, "ReplaceToggle"));
        Assert.NotNull(toggle.GetPattern(PatternInterface.Toggle));
    }

    private static void PositionBox(Scene s)
    {
        var box = Named<ComboBox>(s, "PositionBox");

        Assert.Equal(["Left", "Centered"], box.Items.Cast<string>());
        Assert.Equal(0, box.SelectedIndex);

        box.SelectedIndex = 1;

        Assert.Equal(1, s.Vm.PositionIndex);
    }

    /// <summary>The Pinned grid and the Newly installed row take their column counts from the view models (settings).</summary>
    private static void PanelGrids()
    {
        var apps = Enumerable.Range(1, 40).Select(i => new AppEntry { AppId = $"app{i:00}", Name = $"App{i:00}", InstallDate = DateTimeOffset.Now }).ToList();
        var state = new StartState();
        foreach (var app in apps.Take(30))
            state.Pin(app.AppId);
        AppIcon Icon(AppEntry app, double dip, double scale) => new(app.AppId, IconCache.PixelSize(dip, scale));
        var pinned = new PinnedViewModel(Icon, _ => Task.CompletedTask);
        var newly = new NewlyInstalledViewModel(Icon, _ => Task.CompletedTask);
        var inventory = new AppInventory(apps, isComplete: true);
        pinned.Update(state, inventory, isReady: true);
        newly.Update(state, inventory, isReady: true, TimeProvider.System);

        var pinnedView = new PinnedView { DataContext = pinned };
        var newlyView = new NewlyInstalledView { DataContext = newly };
        foreach (var view in new FrameworkElement[] { pinnedView, newlyView })
        {
            view.Measure(new Size(848, double.PositiveInfinity));
            view.Arrange(new Rect(0, 0, 848, view.DesiredSize.Height));
            view.UpdateLayout();
        }

        Assert.Equal(8, Descendants<UniformGrid>(pinnedView).First().Columns);
        Assert.Equal(4, Descendants<UniformGrid>(newlyView).First().Columns);
        Assert.Equal(1, Descendants<UniformGrid>(newlyView).First().Rows);

        pinned.SetLayout(6, 3);
        newly.Columns = 3;
        newly.Update(state, inventory, isReady: true, TimeProvider.System);
        foreach (var view in new FrameworkElement[] { pinnedView, newlyView })
        {
            view.Measure(new Size(672 - 36, double.PositiveInfinity));
            view.Arrange(new Rect(0, 0, 672 - 36, view.DesiredSize.Height));
            view.UpdateLayout();
        }

        var grid = Descendants<UniformGrid>(pinnedView).First();
        Assert.Equal(6, grid.Columns);
        Assert.Equal(636.0 / 6, grid.ActualWidth / 6, 3); // fixed 106 DIP columns at the narrower width: 6 x 106 = 636
        Assert.Equal(3, Descendants<UniformGrid>(newlyView).First().Columns);
        Assert.Equal(3, newly.Items.Count);
        Assert.Equal(18, pinned.Tiles.Count); // 6 columns x 3 rows
    }
}
