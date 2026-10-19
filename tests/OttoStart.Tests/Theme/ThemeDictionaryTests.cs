using System.IO.Packaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Effects;
using OttoStart.Tests.Host;

namespace OttoStart.Tests.Theme;

/// <summary>The theme dictionaries load and hold every token of the handoff's "Design tokens" section.</summary>
[Collection(ThemeLoading.Name)]
public class ThemeDictionaryTests
{
    private static ResourceDictionary Load(string name)
    {
        _ = PackUriHelper.UriSchemePack; // registers pack:// for LoadComponent outside a WPF application
        return (ResourceDictionary)Application.LoadComponent(new Uri($"/OttoStart;component/Theme/{name}.xaml", UriKind.Relative));
    }

    /// <summary>The dictionaries merged as in App.xaml (Controls brings Typography, Metrics and Glyphs).</summary>
    private static ResourceDictionary LoadAll()
    {
        var all = new ResourceDictionary();
        all.MergedDictionaries.Add(Load("Colors"));
        all.MergedDictionaries.Add(Load("Controls"));
        return all;
    }

    [Theory]
    [InlineData("Surface", "#FF151B26")]
    [InlineData("SurfaceRaised", "#FF1C2330")]
    [InlineData("Ink", "#FFE9ECF2")]
    [InlineData("Ink92", "#EBE9ECF2")]
    [InlineData("Ink86", "#DBE9ECF2")]
    [InlineData("Ink82", "#D1E9ECF2")]
    [InlineData("Ink78", "#C7E9ECF2")]
    [InlineData("Ink72", "#B8E9ECF2")]
    [InlineData("Ink68", "#ADE9ECF2")]
    [InlineData("Ink65", "#A6E9ECF2")]
    [InlineData("Ink60", "#99E9ECF2")]
    [InlineData("Ink50", "#80E9ECF2")]
    [InlineData("Ink45", "#7FE9ECF2")]
    [InlineData("Ink42", "#7FE9ECF2")]
    [InlineData("OnIcon", "#FF0B0D12")]
    [InlineData("Hover", "#14FFFFFF")]
    [InlineData("HoverInPanel", "#17FFFFFF")]
    [InlineData("Fill5", "#0DFFFFFF")]
    [InlineData("Fill6", "#0FFFFFFF")]
    [InlineData("Fill10", "#1AFFFFFF")]
    [InlineData("BorderPanel", "#17FFFFFF")]
    [InlineData("BorderPopup", "#1FFFFFFF")]
    [InlineData("BorderStrong", "#24FFFFFF")]
    [InlineData("Rule", "#12FFFFFF")]
    [InlineData("IndentRule", "#1AFFFFFF")]
    [InlineData("Separator", "#14FFFFFF")]
    [InlineData("Accent", "#FF8FB4FF")]
    [InlineData("ScrollThumb", "#29FFFFFF")]
    [InlineData("Ink80", "#CCE9ECF2")]
    [InlineData("Ink85", "#D9E9ECF2")]
    [InlineData("Ink70", "#B3E9ECF2")]
    [InlineData("InkHover", "#FFFFFFFF")]
    [InlineData("FocusOutline", "#FF8FB4FF")]
    public void ColorTokens_AsFrozenBrushes(string token, string argb) => UiThread.Run(() =>
    {
        var colors = Load("Colors");
        var brush = Assert.IsType<SolidColorBrush>(colors[token + "Brush"]);
        Assert.True(brush.IsFrozen);
        Assert.Equal(argb, brush.Color.ToString());
        Assert.Equal(brush.Color, (Color)colors[token + "Color"]);
    });

    [Fact]
    public void EveryFreezableIsFrozen() => UiThread.Run(() =>
    {
        foreach (var value in Load("Colors").Values)
        {
            if (value is Freezable freezable)
                Assert.True(freezable.IsFrozen, value.ToString());
        }
    });

    [Fact]
    public void PanelShadow() => UiThread.Run(() =>
    {
        var shadow = Assert.IsType<DropShadowEffect>(Load("Colors")["PanelShadowEffect"]);
        Assert.Equal((90.0, 30.0, 270.0, 0.6), (shadow.BlurRadius, shadow.ShadowDepth, shadow.Direction, shadow.Opacity));
        Assert.Equal(Colors.Black, shadow.Color);
    });

    [Fact]
    public void Fonts_WithFallbacks() => UiThread.Run(() =>
    {
        var type = Load("Typography");
        Assert.Equal("Segoe UI Variable Text, Segoe UI", ((FontFamily)type["UiFont"]).Source);
        Assert.Equal("Cascadia Mono, Consolas", ((FontFamily)type["MonoFont"]).Source);
        Assert.Equal("Segoe Fluent Icons, Segoe MDL2 Assets", ((FontFamily)type["IconFont"]).Source);
    });

    [Theory]
    [InlineData("SectionHeaderFontSize", 14)]
    [InlineData("SearchInputFontSize", 14)]
    [InlineData("RowNameFontSize", 13.5)]
    [InlineData("TextFontSize", 13)]
    [InlineData("ButtonFontSize", 12.5)]
    [InlineData("TileLabelFontSize", 11.5)]
    [InlineData("CaptionFontSize", 11)]
    [InlineData("CaretFontSize", 9)]
    public void TypeSizes(string key, double size) => UiThread.Run(() => Assert.Equal(size, (double)Load("Typography")[key]));

    [Theory]
    [InlineData("PanelRadius", 14)]
    [InlineData("FolderPanelRadius", 12)]
    [InlineData("PopupRadius", 10)]
    [InlineData("LargeIconRadius", 9)]
    [InlineData("RowRadius", 8)]
    [InlineData("SmallIconRadius", 7)]
    [InlineData("TextButtonRadius", 7)]
    [InlineData("MenuItemRadius", 6)]
    [InlineData("MiniCellRadius", 3)]
    [InlineData("RoundRadius", 20)]
    [InlineData("ScrollThumbRadius", 4)]
    public void CornerRadii(string key, double radius) => UiThread.Run(() =>
        Assert.Equal(new CornerRadius(radius), (CornerRadius)Load("Metrics")[key]));

    [Fact]
    public void Spacing() => UiThread.Run(() =>
    {
        var metrics = Load("Metrics");
        Assert.Equal(new Thickness(16, 14, 16, 14), metrics["HeaderRowPadding"]);
        Assert.Equal(new Thickness(18, 0, 18, 18), metrics["BodyPadding"]);
        Assert.Equal(new Thickness(10, 8, 10, 8), metrics["RowPadding"]);
        Assert.Equal(2.0, metrics["GridGap"]);
        Assert.Equal(1.0, metrics["RowGap"]);
        Assert.Equal(8.0, metrics["ScrollBarSize"]);
    });

    [Theory]
    [InlineData("SearchGlyph", 0xE721)]
    [InlineData("PowerGlyph", 0xE7E8)]
    [InlineData("FolderGlyph", 0xE8B7)]
    [InlineData("CaretClosedGlyph", 0xE76C)]
    [InlineData("CaretOpenGlyph", 0xE70D)]
    [InlineData("CloseGlyph", 0xE711)]
    [InlineData("PinGlyph", 0xE718)]
    [InlineData("UnpinGlyph", 0xE77A)]
    [InlineData("RenameGlyph", 0xE8AC)]
    [InlineData("UngroupGlyph", 0xECA5)]
    [InlineData("RunAsAdminGlyph", 0xE7EF)]
    [InlineData("FileLocationGlyph", 0xE838)]
    [InlineData("SignOutGlyph", 0xF3B1)]
    [InlineData("SleepGlyph", 0xE708)]
    [InlineData("RestartGlyph", 0xE777)]
    [InlineData("ShutDownGlyph", 0xE7E8)]
    public void GlyphMap(string key, int codePoint) => UiThread.Run(() =>
        Assert.Equal(((char)codePoint).ToString(), Load("Glyphs")[key]));

    [Fact]
    public void ScrollBar_8Wide_TransparentTrack_NoArrowButtons() => UiThread.Run(() =>
    {
        var all = LoadAll();
        var style = Assert.IsType<Style>(all[typeof(ScrollBar)]);
        var bar = new ScrollBar { Resources = all, Style = style, Orientation = Orientation.Vertical };
        bar.ApplyTemplate();
        Assert.Equal(8, bar.Width);
        Assert.Equal(Brushes.Transparent, bar.Background);
        var track = Assert.IsType<Track>(bar.Template.FindName("PART_Track", bar));
        // Only the track's page areas and the thumb: no line-up/line-down arrow buttons.
        Assert.Equal(ScrollBar.PageUpCommand, track.DecreaseRepeatButton.Command);
        Assert.Equal(ScrollBar.PageDownCommand, track.IncreaseRepeatButton.Command);
        Assert.NotNull(track.Thumb);
        Assert.Equal(2 + 1, VisualTreeHelper.GetChildrenCount(track)); // 2 page buttons + thumb
    });

    /// <summary>
    /// Step 13: every clickable panel element is focusable (for the keyboard; PanelWindow keeps clicks from focusing it)
    /// and draws its own focus outline (no WPF focus visual): a 2 px FocusOutlineBrush border 4 px outside the element
    /// (2 px gap), with the element's radius + 4, shown only while it has keyboard focus.
    /// </summary>
    [Theory]
    [InlineData("TextButtonStyle", 7)]
    [InlineData("CloseButtonStyle", 7)]
    [InlineData("PinnedTileStyle", 8)]
    [InlineData("PinnedFolderTileStyle", 8)]
    [InlineData("FolderPanelTileStyle", 8)]
    [InlineData("ListRowStyle", 8)]
    [InlineData("ChildRowStyle", 8)]
    [InlineData("NewCellStyle", 8)]
    [InlineData("PowerButtonStyle", 20)]
    public void ClickableElements_AreFocusable_WithTheFocusOutline(string key, double radius) => UiThread.Run(() =>
    {
        var all = LoadAll();
        var button = new Button { Resources = all, Style = (Style)all[key] };
        Assert.True(button.Focusable);
        Assert.Null(button.FocusVisualStyle);
        Assert.True(button.ApplyTemplate());
        var ring = Assert.IsType<Border>(button.Template.FindName("FocusRing", button));
        Assert.Equal(Visibility.Collapsed, ring.Visibility);
        Assert.False(ring.IsHitTestVisible);
        Assert.Equal(new Thickness(-4), ring.Margin);
        Assert.Equal(new Thickness(2), ring.BorderThickness);
        Assert.Equal(new CornerRadius(radius + 4), ring.CornerRadius);
        Assert.Equal(((SolidColorBrush)all["FocusOutlineBrush"]).Color, ((SolidColorBrush)ring.BorderBrush).Color);
        var trigger = button.Template.Triggers.OfType<Trigger>().Single(t => t.Property == UIElement.IsKeyboardFocusedProperty);
        Assert.Equal(true, trigger.Value);
        var setter = Assert.Single(trigger.Setters.OfType<Setter>());
        Assert.Equal("FocusRing", setter.TargetName);
        Assert.Equal(Visibility.Visible, setter.Value);
    });

    [Fact]
    public void SearchField_OutlineOnlyAfterKeyboardNavigation() => UiThread.Run(() =>
    {
        var all = LoadAll();
        var box = new TextBox { Resources = all, Style = (Style)all["SearchBoxStyle"] };
        Assert.True(box.ApplyTemplate());
        var ring = Assert.IsType<Border>(box.Template.FindName("FocusRing", box));
        Assert.Equal(new CornerRadius(24), ring.CornerRadius);
        var trigger = box.Template.Triggers.OfType<MultiTrigger>().Single();
        Assert.Contains(trigger.Conditions, c => c.Property == UIElement.IsKeyboardFocusedProperty && Equals(c.Value, true));
        Assert.Contains(trigger.Conditions, c => c.Property == OttoStart.Panel.FocusRing.IsShownProperty && Equals(c.Value, true));
    });

    [Theory]
    [InlineData("MenuItemStyle", 10)]
    [InlineData("ResetButtonStyle", 10)]
    [InlineData("PopupCancelButtonStyle", 11)]
    [InlineData("PopupSaveButtonStyle", 11)]
    public void PopupButtons_KeyboardOnlyFocusVisual(string key, double outerRadius) => UiThread.Run(() =>
    {
        // Clicks focus popup buttons, so their outline is a FocusVisualStyle, which WPF shows for keyboard focus only.
        var all = LoadAll();
        var button = new Button { Resources = all, Style = (Style)all[key] };
        var visual = Assert.IsType<Style>(button.FocusVisualStyle);
        var template = (ControlTemplate)((Setter)visual.Setters.Single()).Value;
        var host = new Control { Resources = all, Template = template };
        Assert.True(host.ApplyTemplate());
        var ring = Assert.IsType<Border>(VisualTreeHelper.GetChild(host, 0));
        Assert.Equal(new Thickness(-4), ring.Margin);
        Assert.Equal(new Thickness(2), ring.BorderThickness);
        Assert.Equal(new CornerRadius(outerRadius), ring.CornerRadius);
    });

    [Fact]
    public void ControlStyles_Exist() => UiThread.Run(() =>
    {
        var all = LoadAll();
        Assert.IsType<Style>(all["SearchBoxStyle"]);
        Assert.IsType<Style>(all["PowerButtonStyle"]);
        Assert.IsType<Style>(all["BodyScrollViewerStyle"]);
        foreach (var key in new[] { "TextButtonStyle", "CloseButtonStyle", "PinnedTileStyle", "PinnedFolderTileStyle", "FolderPanelTileStyle", "TileLabelStyle",
                     "ListRowStyle", "ChildRowStyle", "NewCellStyle", "SectionLabelStyle", "NewTagStyle" })
            Assert.IsType<Style>(all[key]);
        Assert.IsType<Style>(all[typeof(OttoStart.Panel.AppIconView)]);
        Assert.Equal(44.0, all["PinnedHeaderMinHeight"]);
        Assert.Equal(new Thickness(0, -12, 0, 20), all["FolderPanelMargin"]);
        Assert.Equal(new Thickness(4, 12, 4, 14), all["TilePadding"]);
        Assert.Equal(11.0, all["MiniIconSize"]);
        Assert.Equal(new Thickness(2, 16, 2, 10), all["SectionHeaderPadding"]);
        Assert.Equal(new Thickness(12, 10, 12, 10), all["NewCellPadding"]);
        Assert.Equal(new Thickness(10, 7, 10, 7), all["ChildRowPadding"]);
        Assert.Equal(new Thickness(21, 1, 0, 6), all["ChildListMargin"]); // 21,2,0,6 minus the 1 px row gap
        Assert.Equal(new Thickness(16, 0, 0, 0), all["ChildListPadding"]);
        Assert.Equal(new Thickness(0, 0, 0, 16), all["NewlyInstalledGridMargin"]);
        Assert.Equal(12.0, all["CaretColumnWidth"]);
        Assert.Equal(1.54, all["SearchLabelLetterSpacing"]);
        Assert.Equal(14.0, all["SearchInputFontSize"]); // reachable through Controls' own merged dictionaries
        Assert.Equal(new CornerRadius(14), all["PanelRadius"]);
        Assert.Equal("", all["SearchGlyph"]);
    });

    [Theory]
    [InlineData(100)]   // fits: no scrollbar
    [InlineData(2000)]  // scrolls: the bar overlays the right padding instead of narrowing the grid
    public void BodyScroller_EightColumnGrid_106DipPitch_WithOrWithoutTheScrollbar(double tileHeight) => UiThread.Run(() =>
    {
        // The panel body as PanelWindow builds it: 884 wide (PanelPlacement.MaxWidth), body padding, the pinned grid.
        var all = LoadAll();
        var (scroller, grid) = Body(all, Enumerable.Range(0, 8).Select(_ => new Border { Height = tileHeight }), 500);

        Assert.Equal(tileHeight > 500 ? Visibility.Visible : Visibility.Collapsed, scroller.ComputedVerticalScrollBarVisibility);
        Assert.Equal(106, ((Border)grid.Items[0]).ActualWidth, 3); // the cell (a tile's container fills it)
        Assert.Equal(848, grid.ActualWidth, 3);

        // The grid plus 4 for a tile's focus ring (drawn outside the tile) stays left of the scrollbar, which overlays
        // the body's right padding (REVIEW finding 1).
        var bar = (ScrollBar)scroller.Template.FindName("PART_VerticalScrollBar", scroller);
        var barLeft = bar.IsVisible ? bar.TransformToAncestor(scroller).Transform(new Point(0, 0)).X : scroller.ActualWidth;
        var gridRight = grid.TransformToAncestor(scroller).Transform(new Point(grid.ActualWidth, 0)).X;
        Assert.True(gridRight + 4 <= barLeft, $"grid right {gridRight} + 4 > scrollbar left {barLeft}");
    });

    [Theory]
    [InlineData(1, 1)]
    [InlineData(8, 1)]
    [InlineData(9, 2)]
    [InlineData(10, 2)]
    [InlineData(32, 4)]
    public void PinnedGridPanel_TakesOnlyTheRowsItsTilesFill(int tiles, int rows) => UiThread.Run(() =>
    {
        // DECISIONS 2026-10-18 point 6: Show all at 32 (four rows), but no empty rows are reserved.
        var all = LoadAll();
        var (_, grid) = Body(all, Enumerable.Range(0, tiles).Select(_ => new Border { Height = 84 }), 2000);

        Assert.Equal(rows * 84, grid.ActualHeight, 3);
    });

    /// <summary>A body scroller (BodyScrollViewerStyle, BodyPadding) at the panel's max width, holding an ItemsControl
    /// with the pinned grid's items panel.</summary>
    private static (ScrollViewer Scroller, ItemsControl Grid) Body(ResourceDictionary all, IEnumerable<Border> tiles, double height)
    {
        var grid = new ItemsControl { ItemsPanel = (ItemsPanelTemplate)all["PinnedGridPanel"] };
        foreach (var tile in tiles)
            grid.Items.Add(tile);
        var body = new StackPanel { Margin = (Thickness)all["BodyPadding"], Children = { grid } };
        var scroller = new ScrollViewer { Resources = all, Style = (Style)all["BodyScrollViewerStyle"], Content = body };
        var host = new Border { Width = OttoStart.Panel.PanelPlacement.MaxWidth, Height = height, Child = scroller };
        host.Measure(new Size(host.Width, host.Height));
        host.Arrange(new Rect(0, 0, host.Width, host.Height));
        host.UpdateLayout();
        return (scroller, grid);
    }

    [Fact]
    public void PopupStyles_AndMetrics() => UiThread.Run(() =>
    {
        var all = LoadAll();
        foreach (var key in new[] { "MenuItemStyle", "RenameBoxStyle", "PopupCancelButtonStyle", "PopupSaveButtonStyle", "ResetButtonStyle" })
            Assert.IsType<Style>(all[key]);
        Assert.Equal(new Thickness(4), all["PopupPadding"]);
        Assert.Equal(new Thickness(5), all["PopupContentMargin"]); // 1 px border + 4 padding: items 214 wide in 224
        Assert.Equal(32.0, all["MenuItemHeight"]);
        Assert.Equal(new Thickness(10, 0, 10, 0), all["MenuItemPadding"]);
        Assert.Equal(new GridLength(16), all["MenuGlyphColumnWidth"]);
        Assert.Equal(new GridLength(10), all["MenuItemGapLength"]);
        Assert.Equal(new Thickness(6, 4, 6, 4), all["MenuSeparatorMargin"]);
        Assert.Equal(34.0, all["RenameBoxHeight"]);
        Assert.Equal(30.0, all["PopupButtonHeight"]);
        Assert.Equal(12.0, all["ResetFontSize"]);
        Assert.Equal(13.0, all["MenuGlyphFontSize"]);

        // A menu item: 32 high, the item radius 6; the disabled look is Ink42 (the dimmest text token).
        var item = new Button { Resources = all, Style = (Style)all["MenuItemStyle"] };
        item.ApplyTemplate();
        Assert.Equal(32, item.Height);
        Assert.Equal(ClickMode.Release, item.ClickMode); // press and release must both be on the item
        Assert.Equal(new CornerRadius(6), Assert.IsType<Border>(VisualTreeHelper.GetChild(item, 0)).CornerRadius);
        item.IsEnabled = false;
        Assert.Equal(((SolidColorBrush)all["Ink42Brush"]).Color, ((SolidColorBrush)item.Foreground).Color);

        // Save: accent fill, OnIcon text, SemiBold.
        var save = new Button { Resources = all, Style = (Style)all["PopupSaveButtonStyle"] };
        Assert.Equal(((SolidColorBrush)all["AccentBrush"]).Color, ((SolidColorBrush)save.Background).Color);
        Assert.Equal(((SolidColorBrush)all["OnIconBrush"]).Color, ((SolidColorBrush)save.Foreground).Color);
        Assert.Equal(FontWeights.SemiBold, save.FontWeight);
    });

    [Theory]
    [InlineData("PinGlyph")]
    [InlineData("UnpinGlyph")]
    [InlineData("RenameGlyph")]
    [InlineData("RunAsAdminGlyph")]
    [InlineData("FileLocationGlyph")]
    [InlineData("SignOutGlyph")]
    [InlineData("SleepGlyph")]
    [InlineData("RestartGlyph")]
    [InlineData("ShutDownGlyph")]
    public void PopupMenuGlyphKeys_Resolve(string key) => UiThread.Run(() => Assert.IsType<string>(LoadAll()[key]));
}
