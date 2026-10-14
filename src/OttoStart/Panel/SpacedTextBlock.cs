using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Documents;
using System.Windows.Media;

namespace OttoStart.Panel;

/// <summary>
/// One line of text with extra space after every character, like CSS <c>letter-spacing</c> (WPF's TextBlock has
/// none). Used for the search results label (monospace 11 px, ~1.5 px spacing). Font, size, weight and brush come
/// from the usual inherited text properties (FontFamily, FontSize, Foreground, ...). No wrapping or trimming: the
/// label is short. UI Automation sees it as Text named by <c>AutomationProperties.Name</c> (if set) or its text, so it can
/// be a live region (step 13).
/// </summary>
public sealed class SpacedTextBlock : FrameworkElement
{
    public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string),
        typeof(SpacedTextBlock), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LetterSpacingProperty = DependencyProperty.Register(nameof(LetterSpacing), typeof(double),
        typeof(SpacedTextBlock), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner(typeof(SpacedTextBlock),
        new FrameworkPropertyMetadata(SystemFonts.MessageFontFamily, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(typeof(SpacedTextBlock),
        new FrameworkPropertyMetadata(SystemFonts.MessageFontSize, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FontWeightProperty = TextElement.FontWeightProperty.AddOwner(typeof(SpacedTextBlock),
        new FrameworkPropertyMetadata(FontWeights.Normal, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(SpacedTextBlock),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    private FormattedText[] _glyphs = [];

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    /// <summary>Extra space in DIPs after each character.</summary>
    public double LetterSpacing
    {
        get => (double)GetValue(LetterSpacingProperty);
        set => SetValue(LetterSpacingProperty, value);
    }

    public FontFamily FontFamily
    {
        get => (FontFamily)GetValue(FontFamilyProperty);
        set => SetValue(FontFamilyProperty, value);
    }

    public double FontSize
    {
        get => (double)GetValue(FontSizeProperty);
        set => SetValue(FontSizeProperty, value);
    }

    public FontWeight FontWeight
    {
        get => (FontWeight)GetValue(FontWeightProperty);
        set => SetValue(FontWeightProperty, value);
    }

    public Brush Foreground
    {
        get => (Brush)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var text = Text ?? "";
        var typeface = new Typeface(FontFamily, FontStyles.Normal, FontWeight, FontStretches.Normal);
        var pixelsPerDip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        var mode = TextOptions.GetTextFormattingMode(this);

        // One FormattedText per text element (a surrogate pair or combining sequence stays together).
        var parts = new List<FormattedText>(text.Length);
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext())
        {
            parts.Add(new FormattedText(elements.GetTextElement(), CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                typeface, FontSize, Foreground, null, mode, pixelsPerDip));
        }

        _glyphs = [.. parts];
        var width = 0.0;
        var height = parts.Count > 0 ? 0.0 : new FormattedText(" ", CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            typeface, FontSize, Foreground, null, mode, pixelsPerDip).Height;
        foreach (var part in parts)
        {
            width += part.WidthIncludingTrailingWhitespace + LetterSpacing;
            height = Math.Max(height, part.Height);
        }

        return new Size(width, height);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new TextPeer(this);

    protected override void OnRender(DrawingContext drawingContext)
    {
        var x = 0.0;
        foreach (var part in _glyphs)
        {
            part.SetForegroundBrush(Foreground);
            drawingContext.DrawText(part, new Point(x, 0));
            x += part.WidthIncludingTrailingWhitespace + LetterSpacing;
        }
    }

    private sealed class TextPeer(SpacedTextBlock owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Text;

        protected override string GetClassNameCore() => nameof(SpacedTextBlock);

        protected override string GetNameCore()
        {
            var name = AutomationProperties.GetName(Owner);
            return string.IsNullOrEmpty(name) ? ((SpacedTextBlock)Owner).Text ?? "" : name;
        }
    }
}
