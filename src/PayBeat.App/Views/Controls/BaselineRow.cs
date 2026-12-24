using Avalonia;
using Avalonia.Controls;

namespace PayBeat.App.Views.Controls;

/// <summary>
/// One row of text with the first child at the left edge and the second at the right edge, aligned on their
/// text baselines. Needed where the two sides use different fonts (CJK label, Latin digits), whose baselines
/// do not line up when the text blocks are top or bottom aligned.
/// </summary>
public sealed class BaselineRow : Panel
{
    /// <inheritdoc/>
    protected override Size MeasureOverride(Size availableSize)
    {
        double width = 0, above = 0, below = 0;

        foreach (var child in Children.OfType<TextBlock>())
        {
            child.Measure(availableSize);
            var baseline = child.TextLayout.Baseline;
            width += child.DesiredSize.Width;
            above = Math.Max(above, baseline);
            below = Math.Max(below, child.DesiredSize.Height - baseline);
        }

        return new Size(width, above + below);
    }

    /// <inheritdoc/>
    protected override Size ArrangeOverride(Size finalSize)
    {
        var texts = Children.OfType<TextBlock>().ToList();
        var baseline = texts.Count == 0 ? 0 : texts.Max(t => t.TextLayout.Baseline);

        for (var i = 0; i < texts.Count; i++)
        {
            var size = texts[i].DesiredSize;
            var x = i == 0 ? 0 : finalSize.Width - size.Width;
            texts[i].Arrange(new Rect(x, baseline - texts[i].TextLayout.Baseline, size.Width, size.Height));
        }

        return finalSize;
    }
}
