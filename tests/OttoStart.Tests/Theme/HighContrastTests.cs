using System.IO.Packaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using OttoStart.Tests.Host;
using OttoStart.Theme;

namespace OttoStart.Tests.Theme;

/// <summary>
/// Step 13: high contrast swaps the colour set for SystemColors (handoff "Accessibility"). Tested on dictionaries only;
/// the system setting itself is never changed.
/// </summary>
[Collection(ThemeLoading.Name)]
public class HighContrastTests
{
    private static ResourceDictionary Load(string name)
    {
        _ = PackUriHelper.UriSchemePack;
        return (ResourceDictionary)Application.LoadComponent(new Uri($"/OttoStart;component/Theme/{name}.xaml", UriKind.Relative));
    }

    /// <summary>Like App.xaml: the colour set first, then the controls.</summary>
    private static ResourceDictionary AppResources()
    {
        var app = new ResourceDictionary();
        app.MergedDictionaries.Add(Load("Colors"));
        app.MergedDictionaries.Add(Load("Controls"));
        return app;
    }

    private static Color BrushColor(ResourceDictionary resources, string key) => ((SolidColorBrush)resources[key]).Color;

    [Fact]
    public void HighContrastSet_HasEveryKeyOfTheDesignSet_AllFrozen() => UiThread.Run(() =>
    {
        var design = Load("Colors");
        var contrast = ThemeResources.CreateHighContrastColors();
        Assert.Equal(design.Keys.Cast<object>().Select(k => k.ToString()).Order(), contrast.Keys.Cast<object>().Select(k => k.ToString()).Order());
        foreach (var value in contrast.Values)
        {
            if (value is Freezable freezable)
                Assert.True(freezable.IsFrozen, value.ToString());
        }
    });

    [Fact]
    public void HighContrastSet_UsesSystemColors() => UiThread.Run(() =>
    {
        var contrast = ThemeResources.CreateHighContrastColors();
        // New dot and tag, drag line, merge outline (all AccentBrush) and the focus outline: Highlight.
        Assert.Equal(SystemColors.HighlightColor, BrushColor(contrast, "AccentBrush"));
        Assert.Equal(SystemColors.HighlightColor, BrushColor(contrast, "FocusOutlineBrush"));
        Assert.Equal(SystemColors.HighlightTextColor, BrushColor(contrast, "OnIconBrush"));
        Assert.Equal(SystemColors.WindowColor, BrushColor(contrast, "SurfaceBrush"));
        Assert.Equal(SystemColors.WindowColor, BrushColor(contrast, "SurfaceRaisedBrush"));
        Assert.Equal(SystemColors.WindowTextColor, BrushColor(contrast, "InkBrush"));
        Assert.Equal(SystemColors.WindowTextColor, BrushColor(contrast, "Ink45Brush"));
        Assert.Equal(SystemColors.GrayTextColor, BrushColor(contrast, "Ink42Brush"));
        Assert.Equal(SystemColors.WindowTextColor, BrushColor(contrast, "BorderStrongBrush"));
        Assert.Equal(SystemColors.WindowTextColor, BrushColor(contrast, "RuleBrush"));
        // Hover and the open folder tile: Highlight background, HighlightText text (DECISIONS "High-contrast hover").
        Assert.Equal(SystemColors.HighlightColor, BrushColor(contrast, "HoverBrush"));
        Assert.Equal(SystemColors.HighlightColor, BrushColor(contrast, "HoverInPanelBrush"));
        Assert.Equal(SystemColors.HighlightColor, BrushColor(contrast, "HoverStrongBrush"));
        Assert.Equal(SystemColors.HighlightTextColor, BrushColor(contrast, "HoverTextBrush"));
        Assert.Equal(SystemColors.HighlightTextColor, BrushColor(contrast, "HoverInkBrush"));
        Assert.Equal(SystemColors.HighlightTextColor, BrushColor(contrast, "InkHoverBrush"));
        Assert.Equal(SystemColors.HighlightTextColor, BrushColor(contrast, "PowerOpenInkBrush"));
        Assert.Equal(SystemColors.WindowColor, BrushColor(contrast, "Fill10Brush")); // folder icon tiles stay window-coloured
        Assert.Equal(ThemeResources.HighContrastSet, contrast[ThemeResources.ColorSetKey]);
    });

    [Fact]
    public void ApplyContrastMode_SwapsTheColourSetAndBack() => UiThread.Run(() =>
    {
        var app = AppResources();
        var controls = app.MergedDictionaries[1];

        Assert.False(ThemeResources.ApplyContrastMode(app, highContrast: false)); // already the design colours
        Assert.True(ThemeResources.ApplyContrastMode(app, highContrast: true));
        Assert.Equal(ThemeResources.HighContrastSet, app[ThemeResources.ColorSetKey]);
        Assert.Equal(SystemColors.HighlightColor, BrushColor(app, "AccentBrush"));
        Assert.Same(controls, app.MergedDictionaries[1]); // only the colour set is replaced
        Assert.Equal(2, app.MergedDictionaries.Count);
        Assert.False(ThemeResources.ApplyContrastMode(app, highContrast: true)); // same system colours: nothing to do

        Assert.True(ThemeResources.ApplyContrastMode(app, highContrast: false));
        Assert.Equal(ThemeResources.DesignSet, app[ThemeResources.ColorSetKey]);
        Assert.Equal(Color.FromRgb(0x8F, 0xB4, 0xFF), BrushColor(app, "AccentBrush"));
        Assert.Equal(Color.FromRgb(0x15, 0x1B, 0x26), BrushColor(app, "SurfaceBrush"));
    });

    [Fact]
    public void ApplyContrastMode_DynamicResourcesFollow() => UiThread.Run(() =>
    {
        var app = AppResources();
        var dot = new Border { Resources = app };
        dot.SetResourceReference(Border.BackgroundProperty, "AccentBrush");
        Assert.Equal(Color.FromRgb(0x8F, 0xB4, 0xFF), ((SolidColorBrush)dot.Background).Color);

        ThemeResources.ApplyContrastMode(app, highContrast: true);
        Assert.Equal(SystemColors.HighlightColor, ((SolidColorBrush)dot.Background).Color);

        ThemeResources.ApplyContrastMode(app, highContrast: false);
        Assert.Equal(Color.FromRgb(0x8F, 0xB4, 0xFF), ((SolidColorBrush)dot.Background).Color);
    });

    [Fact]
    public void HoveredItemText_IsHighlightTextInHighContrast_AndKeepsItsInkInTheDesign() => UiThread.Run(() =>
    {
        var app = AppResources();
        var label = new TextBlock();
        label.SetResourceReference(OttoStart.Panel.ItemText.InkProperty, "Ink92Brush");
        var row = new Border { Resources = app, Child = label };
        var ink92 = Color.FromArgb(0xEB, 0xE9, 0xEC, 0xF2);
        Assert.Equal(ink92, ((SolidColorBrush)label.Foreground).Color);

        // Design colours: a hovered row's text keeps its ink (no HoverTextBrush).
        Assert.Null(app["HoverTextBrush"]);
        OttoStart.Panel.ItemText.SetIsHighlighted(row, true); // inherited by the label
        Assert.Equal(ink92, ((SolidColorBrush)label.Foreground).Color);

        // High contrast: WindowText normally, HighlightText while hovered.
        OttoStart.Panel.ItemText.SetIsHighlighted(row, false);
        ThemeResources.ApplyContrastMode(app, highContrast: true);
        Assert.Equal(SystemColors.WindowTextColor, ((SolidColorBrush)label.Foreground).Color);
        OttoStart.Panel.ItemText.SetIsHighlighted(row, true);
        Assert.Equal(SystemColors.HighlightTextColor, ((SolidColorBrush)label.Foreground).Color);
        OttoStart.Panel.ItemText.SetIsHighlighted(row, false);
        Assert.Equal(SystemColors.WindowTextColor, ((SolidColorBrush)label.Foreground).Color);
    });

    [Fact]
    public void OpenFolderTile_IsHighlighted_WithTheHoverBackground() => UiThread.Run(() =>
    {
        var app = AppResources();
        ThemeResources.ApplyContrastMode(app, highContrast: true);
        var folder = new OttoStart.ViewModels.PinnedFolderViewModel(Guid.NewGuid(),
            (a, d, s) => new OttoStart.Icons.AppIcon(a.AppId, 11), _ => { }, _ => { });
        var tile = new Button { Resources = app, Style = (Style)app["PinnedFolderTileStyle"], DataContext = folder };
        Assert.False(OttoStart.Panel.ItemText.GetIsHighlighted(tile));

        folder.IsOpen = true;
        // Out of a window the trigger's binding is activated by the dispatcher.
        Assert.True(UiThread.PumpUntil(() => OttoStart.Panel.ItemText.GetIsHighlighted(tile), TimeSpan.FromSeconds(2)));
        Assert.Equal(SystemColors.HighlightColor, ((SolidColorBrush)tile.Background).Color);
    });

    [Theory]
    [InlineData("PinnedTileStyle")]
    [InlineData("ListRowStyle")]
    [InlineData("MenuItemStyle")]
    [InlineData("PopupCancelButtonStyle")]
    [InlineData("ResetButtonStyle")]
    public void HoverTriggers_HighlightTheItemText(string key) => UiThread.Run(() =>
    {
        var style = (Style)AppResources()[key];
        var hover = AllTriggers(style).OfType<Trigger>().Single(t => t.Property == UIElement.IsMouseOverProperty);
        Assert.Contains(hover.Setters.OfType<Setter>(), s => s.Property == OttoStart.Panel.ItemText.IsHighlightedProperty && Equals(s.Value, true));
    });

    private static IEnumerable<TriggerBase> AllTriggers(Style style)
    {
        for (var s = style; s is not null; s = s.BasedOn)
        {
            foreach (var trigger in s.Triggers)
                yield return trigger;
        }
    }

    [Fact]
    public void ApplyContrastMode_WithoutAColourSet_DoesNothing() => UiThread.Run(() =>
        Assert.False(ThemeResources.ApplyContrastMode(new ResourceDictionary(), highContrast: true)));
}
