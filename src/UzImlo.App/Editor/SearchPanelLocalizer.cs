using Avalonia.Controls;
using Avalonia.VisualTree;
using AvaloniaEdit.Search;
using UzImlo.App.Localization;

namespace UzImlo.App.Editor;

/// <summary>
/// Translates the find/replace panel of AvaloniaEdit (F-18). The panel takes its texts from the
/// library's own resources, which have no Uzbek; here every tooltip, placeholder and caption that
/// still shows one of those resource texts is replaced by the interface string. The original text
/// is remembered per control so that a later language change translates again.
/// </summary>
public sealed class SearchPanelLocalizer
{
    private readonly Dictionary<string, string> _keys = new(StringComparer.Ordinal);
    private readonly Dictionary<(Control Control, int Slot), string> _originals = [];
    private readonly Localizer _l = Localizer.Instance;

    /// <summary>Creates the localizer.</summary>
    public SearchPanelLocalizer()
    {
        Map(AvaloniaEdit.SR.SearchLabel, "menu.edit.find");
        Map(AvaloniaEdit.SR.ReplaceLabel, "search.replaceNext");
        Map(AvaloniaEdit.SR.SearchFindNextText, "search.next");
        Map(AvaloniaEdit.SR.SearchFindPreviousText, "search.previous");
        Map(AvaloniaEdit.SR.SearchMatchCaseText, "search.matchCase");
        Map(AvaloniaEdit.SR.SearchMatchWholeWordsText, "search.wholeWords");
        Map(AvaloniaEdit.SR.SearchUseRegexText, "search.regex");
        Map(AvaloniaEdit.SR.SearchToggleReplace, "search.toggleReplace");
        Map(AvaloniaEdit.SR.SearchReplaceNext, "search.replaceNext");
        Map(AvaloniaEdit.SR.SearchReplaceAll, "search.replaceAll");
        Map(AvaloniaEdit.SR.SearchNoMatchesFoundText, "search.noMatches");
    }

    /// <summary>Number of texts translated by the last <see cref="Apply"/> (tests).</summary>
    public int Translated { get; private set; }

    /// <summary>Translates every known text of <paramref name="panel"/> into the current language.</summary>
    public void Apply(SearchPanel? panel)
    {
        Translated = 0;
        if (panel is null)
        {
            return; // not opened yet
        }

        foreach (var control in panel.GetVisualDescendants().OfType<Control>())
        {
            object? tooltip = ToolTip.GetTip(control);
            if (Translate(control, 0, tooltip as string) is { } tip)
            {
                ToolTip.SetTip(control, tip);
                Avalonia.Automation.AutomationProperties.SetName(control, tip);
            }
            else if (tooltip is TextBlock tipBlock && Translate(tipBlock, 2, tipBlock.Text) is { } tipText)
            {
                tipBlock.Text = tipText;
                Avalonia.Automation.AutomationProperties.SetName(control, tipText);
            }

            switch (control)
            {
                case TextBox box when Translate(box, 1, box.PlaceholderText) is { } placeholder:
                    box.PlaceholderText = placeholder;
                    Avalonia.Automation.AutomationProperties.SetName(box, placeholder);
                    break;
                case TextBlock block when Translate(block, 2, block.Text) is { } text:
                    block.Text = text;
                    break;
                case ContentControl content when Translate(content, 3, content.Content as string) is { } caption:
                    content.Content = caption;
                    break;
            }
        }
    }

    private void Map(string? resource, string key)
    {
        if (!string.IsNullOrEmpty(resource))
        {
            _keys.TryAdd(resource, key);
        }
    }

    private string? Translate(Control control, int slot, string? current)
    {
        if (!_originals.TryGetValue((control, slot), out string? original))
        {
            if (current is null || !_keys.ContainsKey(current))
            {
                return null;
            }

            original = current;
            _originals[(control, slot)] = original;
        }

        Translated++;
        return TipExtension.Clean(_l[_keys[original]]);
    }
}
