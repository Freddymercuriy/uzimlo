using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using AvaloniaEdit.Rendering;
using UzImlo.App.Editor;
using UzImlo.App.ViewModels;

namespace UzImlo.App.Views;

/// <summary>Main window: editor with background spell checking.</summary>
public sealed partial class MainWindow : Window
{
    private readonly SpellingRenderer _renderer = new();
    private readonly DispatcherTimer _debounce;
    private CancellationTokenSource? _pending;
    private int _version;

    /// <summary>Creates the window.</summary>
    public MainWindow()
    {
        InitializeComponent();
        _debounce = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _debounce.Tick += (_, _) =>
        {
            _debounce.Stop();
            _ = CheckNowAsync();
        };
        Editor.TextArea.TextView.BackgroundRenderers.Add(_renderer);
        Editor.TextChanged += (_, _) =>
        {
            _version++;
            _debounce.Stop();
            _debounce.Start();
        };
    }

    /// <summary>The view model.</summary>
    public MainViewModel? ViewModel => DataContext as MainViewModel;

    /// <summary>Number of underlined issues currently shown (tests).</summary>
    public int UnderlinedCount => _renderer.Count;

    /// <summary>Replaces the editor text (tests and file loading).</summary>
    public void SetText(string text) => Editor.Text = text;

    /// <summary>Checks the current text immediately and applies the result; completes on the UI thread.</summary>
    public async Task CheckNowAsync()
    {
        var vm = ViewModel;
        if (vm is null)
        {
            return;
        }

        _pending?.Cancel();
        var cts = new CancellationTokenSource();
        _pending = cts;
        string text = Editor.Text ?? string.Empty;
        int version = _version;
        try
        {
            var result = await Task.Run(() => vm.Check(text, cts.Token), cts.Token).ConfigureAwait(true);
            if (cts.IsCancellationRequested || version != _version)
            {
                return;
            }

            vm.Apply(result);
            _renderer.SetIssues(result.Issues);
            Editor.TextArea.TextView.InvalidateLayer(KnownLayer.Selection);
        }
        catch (OperationCanceledException)
        {
            // A newer edit superseded this check.
        }
    }

    private void OnNewClick(object? sender, RoutedEventArgs e) => Editor.Text = string.Empty;

    private void OnExitClick(object? sender, RoutedEventArgs e) => Close();
}
