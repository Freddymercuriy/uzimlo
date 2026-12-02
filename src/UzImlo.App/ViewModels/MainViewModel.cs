using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using UzImlo.App.Localization;
using UzImlo.App.Services;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Morphology;
using UzImlo.Core.Text;

namespace UzImlo.App.ViewModels;

/// <summary>A misspelled word in the error list (F-04).</summary>
/// <param name="Word">The word as written.</param>
/// <param name="Count">Occurrences in the document.</param>
/// <param name="Kind">Kind of issue.</param>
public sealed record ErrorItem(string Word, int Count, IssueKind Kind)
{
    /// <summary>Count shown in the list.</summary>
    public string CountText => Count > 1 ? "×" + Count : string.Empty;

    /// <summary>True for a word that mixes Cyrillic and Latin letters (purple mark).</summary>
    public bool IsHomoglyph => Kind == IssueKind.Homoglyph;

    /// <summary>True for a notice such as an apostrophe variant or the old alphabet (blue mark).</summary>
    public bool IsNotice => Kind is not IssueKind.Spelling and not IssueKind.Homoglyph;
}

/// <summary>One morph of a word in the Izoh panel.</summary>
/// <param name="Text">The morph as written.</param>
/// <param name="IsStem">True for the stem, false for a suffix.</param>
public sealed record IzohMorph(string Text, bool IsStem);

/// <summary>One suffix of a word in the Izoh panel.</summary>
/// <param name="Text">The suffix with its hyphen.</param>
/// <param name="Description">What it means.</param>
public sealed record IzohSuffix(string Text, string Description);

/// <summary>One reading of a word in the Izoh panel, ready to display.</summary>
/// <param name="Segmented">The word split into morphs.</param>
/// <param name="LemmaLine">Dictionary form and part of speech.</param>
/// <param name="Gloss">English gloss, if any.</param>
/// <param name="Suffixes">One line per suffix.</param>
public sealed record IzohReading(string Segmented, string LemmaLine, string? Gloss, IReadOnlyList<string> Suffixes)
{
    /// <summary>True if there is a gloss.</summary>
    public bool HasGloss => Gloss is not null;

    /// <summary>The morphs of <see cref="Segmented"/> as chips: the stem first, then the suffixes.</summary>
    public IReadOnlyList<IzohMorph> Morphs { get; } =
        [.. Segmented.Split(" + ", StringSplitOptions.RemoveEmptyEntries).Select((m, i) => new IzohMorph(m, i == 0))];

    /// <summary>The suffix lines split into suffix and description.</summary>
    public IReadOnlyList<IzohSuffix> SuffixRows { get; } =
        [.. Suffixes.Select(s => s.Split(" — ", 2)).Select(p => new IzohSuffix(p[0], p.Length > 1 ? p[1] : string.Empty))];

    /// <summary>True if the word has suffixes.</summary>
    public bool HasSuffixes => Suffixes.Count > 0;
}

/// <summary>State of the main window: document, check results, panels and status bar.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    private readonly Localizer _l = Localizer.Instance;

    /// <summary>Creates the view model over the shared services.</summary>
    public MainViewModel(AppServices services)
    {
        Services = services;
        _showErrorList = services.Settings.ShowErrorList;
        _showIzoh = services.Settings.ShowIzoh;
        _errorListCollapsed = services.Settings.ErrorListCollapsed;
        _izohCollapsed = services.Settings.IzohCollapsed;
        _l.LanguageChanged += (_, _) =>
        {
            OnPropertyChanged(nameof(Title));
            OnPropertyChanged(nameof(DocumentName));
            Apply(_last);
            _ = ExplainAsync(IzohWord); // descriptions follow the interface script
        };
    }

    /// <summary>Shared services.</summary>
    public AppServices Services { get; }

    /// <summary>Issues of the latest completed check, in document order.</summary>
    [ObservableProperty]
    private IReadOnlyList<Issue> _issues = [];

    /// <summary>Distinct misspelled words with counts (F-04).</summary>
    public ObservableCollection<ErrorItem> ErrorItems { get; } = [];

    /// <summary>Active script indicator shown in the status bar (F-05).</summary>
    [ObservableProperty]
    private string _scriptIndicator = "—";

    /// <summary>Result of the latest check shown on the status bar button ("Errors: 4").</summary>
    [ObservableProperty]
    private string _status = string.Empty;

    /// <summary>Transient status bar message (saved, converted, fixes); cleared by the window after a few seconds.</summary>
    [ObservableProperty]
    private string _notice = string.Empty;

    /// <summary>True if the latest check found issues.</summary>
    [ObservableProperty]
    private bool _hasErrors;

    /// <summary>Number of issues, shown as a badge on the error list header.</summary>
    [ObservableProperty]
    private string _errorCountText = string.Empty;

    /// <summary>True if the document has no text (placeholder shown).</summary>
    [ObservableProperty]
    private bool _isDocumentEmpty = true;

    /// <summary>Editor zoom shown in the status bar ("100 %").</summary>
    [ObservableProperty]
    private string _zoomText = "100 %";

    /// <summary>The document contains Cyrillic words (script switch).</summary>
    [ObservableProperty]
    private bool _hasCyrillic;

    /// <summary>The document contains Latin (1995) words (script switch).</summary>
    [ObservableProperty]
    private bool _hasLatin95;

    /// <summary>The document contains new Latin (2026) words (script switch).</summary>
    [ObservableProperty]
    private bool _hasLatin26;

    /// <summary>Error list collapsed to its header.</summary>
    [ObservableProperty]
    private bool _errorListCollapsed;

    /// <summary>Izoh panel collapsed to its header.</summary>
    [ObservableProperty]
    private bool _izohCollapsed;

    /// <summary>Word count shown in the status bar.</summary>
    [ObservableProperty]
    private string _wordsText = string.Empty;

    /// <summary>Caret position shown in the status bar.</summary>
    [ObservableProperty]
    private string _positionText = string.Empty;

    /// <summary>Path of the open file; null for a new document.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title), nameof(DocumentName))]
    private string? _filePath;

    /// <summary>True if the document has unsaved changes.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Title))]
    private bool _isModified;

    /// <summary>Error list visible.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SidePanelVisible))]
    private bool _showErrorList;

    /// <summary>Izoh panel visible.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SidePanelVisible))]
    private bool _showIzoh;

    /// <summary>The word explained in the Izoh panel.</summary>
    [ObservableProperty]
    private string _izohWord = string.Empty;

    /// <summary>Message of the Izoh panel (prompt, loading, unknown word); empty when readings are shown.</summary>
    [ObservableProperty]
    private string _izohMessage = string.Empty;

    /// <summary>Readings shown in the Izoh panel.</summary>
    public ObservableCollection<IzohReading> IzohReadings { get; } = [];

    /// <summary>True if the glossary contributed to the readings (attribution line).</summary>
    [ObservableProperty]
    private bool _izohHasGloss;

    private CheckResult _last = new([], default, 0);
    private int _izohRequest;

    /// <summary>True if any side panel is visible.</summary>
    public bool SidePanelVisible => ShowErrorList || ShowIzoh;

    /// <summary>File name shown in the title.</summary>
    public string DocumentName => FilePath is null ? _l["app.untitled"] : Path.GetFileName(FilePath);

    /// <summary>Window title.</summary>
    public string Title => $"{DocumentName}{(IsModified ? " •" : string.Empty)} — {_l["app.title"]}";

    /// <summary>Checks <paramref name="text"/> (any thread), reusing unchanged paragraphs.</summary>
    public CheckResult Check(string text, CancellationToken cancellationToken)
    {
        var r = Services.Incremental.Check(text, Services.Settings.ToCheckerOptions(), cancellationToken);
        return new CheckResult(r.Issues, r.Document, r.Document.CyrillicWords + r.Document.LatinWords);
    }

    /// <summary>Publishes a check result (UI thread).</summary>
    public void Apply(CheckResult result)
    {
        _last = result;
        Issues = result.Issues;
        var doc = result.Document;
        string latin = _l[doc.Latin == Script.Latin26 ? "script.lat26" : "script.lat95"];
        ScriptIndicator = doc.CyrillicWords == 0 && doc.LatinWords == 0 ? _l["script.none"]
            : doc.IsMixed ? (doc.CyrillicWords >= doc.LatinWords ? $"{_l["script.cyr"]} + {latin}" : $"{latin} + {_l["script.cyr"]}")
            : doc.CyrillicWords > 0 ? _l["script.cyr"] : latin;
        Status = result.Issues.Count == 0 ? _l["status.noErrors"] : _l.Format("status.errors", result.Issues.Count);
        HasErrors = result.Issues.Count > 0;
        ErrorCountText = result.Issues.Count.ToString(System.Globalization.CultureInfo.CurrentCulture);
        HasCyrillic = doc.CyrillicWords > 0;
        HasLatin95 = doc.LatinWords > 0 && doc.Latin != Script.Latin26;
        HasLatin26 = doc.LatinWords > 0 && doc.Latin == Script.Latin26;
        WordsText = _l.Format("status.words", result.Words);

        var items = result.Issues
            .GroupBy(i => i.Word, StringComparer.Ordinal)
            .Select(g => new ErrorItem(g.Key, g.Count(), g.First().Kind))
            .ToList();
        if (!items.SequenceEqual(ErrorItems))
        {
            ErrorItems.Clear();
            foreach (var item in items)
            {
                ErrorItems.Add(item);
            }
        }
    }

    /// <summary>Suggestions for a flagged word (L-09), best first.</summary>
    public IReadOnlyList<string> Suggest(Issue issue) =>
        issue.Kind == IssueKind.Spelling
            ? Services.Suggester.Suggest(issue.Word, issue.Script).Select(s => s.Word).ToList()
            : issue.Fix is null ? [] : [issue.Fix];

    /// <summary>The next issue after <paramref name="offset"/> (wrapping), optionally for one word only.</summary>
    public Issue? NextIssue(int offset, string? word = null)
    {
        Issue? first = null;
        foreach (var i in Issues)
        {
            if (word is not null && !string.Equals(i.Word, word, StringComparison.Ordinal))
            {
                continue;
            }

            first ??= i;
            if (i.Start >= offset)
            {
                return i;
            }
        }

        return first;
    }

    /// <summary>Shows the Izoh explanation of <paramref name="word"/> (F-09).</summary>
    public async Task ExplainAsync(string word)
    {
        int request = ++_izohRequest;
        word = word.Trim();
        IzohWord = word;
        IzohReadings.Clear();
        IzohHasGloss = false;
        if (word.Length == 0)
        {
            IzohMessage = _l["izoh.prompt"];
            return;
        }

        IzohMessage = _l["izoh.loading"];
        var explainer = await Services.Explainer.ConfigureAwait(true);
        if (request != _izohRequest)
        {
            return; // a newer request owns the panel
        }

        var e = explainer?.Explain(word);
        IzohReadings.Clear();
        if (e is null || e.Readings.Count == 0)
        {
            IzohMessage = _l["izoh.unknown"];
            return;
        }

        IzohMessage = string.Empty;
        bool english = _l.Language == "en";
        foreach (var r in e.Readings)
        {
            string pos = english ? r.ClassEnglish : _l.ToInterfaceScript(r.ClassUzbek);
            var suffixes = r.Suffixes
                .Select(s => $"-{s.Text} — {(english ? s.English : _l.ToInterfaceScript(s.Uzbek))}")
                .ToList();
            IzohReadings.Add(new IzohReading(r.Segmented, $"{_l["izoh.lemma"]}: {r.Lemma} · {pos}", r.Gloss, suffixes));
            IzohHasGloss |= r.Gloss is not null;
        }
    }

    /// <summary>Shows the Izoh prompt.</summary>
    public void ResetIzoh()
    {
        IzohWord = string.Empty;
        IzohReadings.Clear();
        IzohHasGloss = false;
        IzohMessage = _l["izoh.prompt"];
    }
}

/// <summary>Result of one background check.</summary>
/// <param name="Issues">Issues found.</param>
/// <param name="Document">Script statistics of the document.</param>
/// <param name="Words">Number of words.</param>
public sealed record CheckResult(IReadOnlyList<Issue> Issues, DocumentScripts Document, int Words);
