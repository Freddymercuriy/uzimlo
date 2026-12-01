using CommunityToolkit.Mvvm.ComponentModel;
using UzImlo.App.Services;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Text;

namespace UzImlo.App.ViewModels;

/// <summary>State of the main window: check results and status bar.</summary>
public sealed partial class MainViewModel : ObservableObject
{
    /// <summary>Creates the view model over the shared services.</summary>
    public MainViewModel(AppServices services) => Services = services;

    /// <summary>Shared services.</summary>
    public AppServices Services { get; }

    /// <summary>Issues of the latest completed check, in document order.</summary>
    [ObservableProperty]
    private IReadOnlyList<Issue> _issues = [];

    /// <summary>Active script indicator shown in the status bar (F-05).</summary>
    [ObservableProperty]
    private string _scriptIndicator = "—";

    /// <summary>Status bar summary.</summary>
    [ObservableProperty]
    private string _status = "Tayyor";

    /// <summary>Checks <paramref name="text"/> (any thread) and returns the result.</summary>
    public CheckResult Check(string text, CancellationToken cancellationToken)
    {
        var doc = ScriptDetector.DetectDocument(text);
        cancellationToken.ThrowIfCancellationRequested();
        var issues = Services.Checker.Check(text, 0, text.Length, CheckerOptions.Default, doc);
        return new CheckResult(issues, doc);
    }

    /// <summary>Publishes a check result (UI thread).</summary>
    public void Apply(CheckResult result)
    {
        Issues = result.Issues;
        ScriptIndicator = result.Document.Dominant switch
        {
            Script.Cyrillic when result.Document.IsMixed => "Kirill + lotin",
            Script.Cyrillic => "Kirill",
            Script.Latin26 => result.Document.IsMixed ? "Yangi lotin + kirill" : "Yangi lotin (2026)",
            Script.Latin95 => result.Document.IsMixed ? "Lotin + kirill" : "Lotin (1995)",
            _ => "—",
        };
        int spelling = result.Issues.Count;
        Status = spelling == 0 ? "Xato topilmadi" : $"Xatolar: {spelling}";
    }
}

/// <summary>Result of one background check.</summary>
/// <param name="Issues">Issues found.</param>
/// <param name="Document">Script statistics of the document.</param>
public sealed record CheckResult(IReadOnlyList<Issue> Issues, DocumentScripts Document);
