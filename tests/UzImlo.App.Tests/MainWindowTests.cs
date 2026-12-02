using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using UzImlo.App.Services;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Documents;
using UzImlo.Core.Text;

namespace UzImlo.App.Tests;

public class MainWindowTests
{
    private const string Sample =
        "Bu kitb juda yaxshi. Oʻzbekiston Respublikasi, Toshkent shahri.\n" +
        "Бу китоб жуда яхши, лекин меёрларга фуқоролар.\n" +
        "Бу китoб va 2026-yil.";

    [AvaloniaFact]
    public async Task Underlines_misspelled_words_after_checking()
    {
        var window = TestServices.NewWindow();
        window.SetText(Sample);
        await window.CheckNowAsync();
        Assert.Equal(4, window.UnderlinedCount); // kitb, меёрларга, фуқоролар, китoб
        Assert.Equal("Xatolar: 4", window.ViewModel!.Status);
        Assert.Contains("irill", window.ViewModel.ScriptIndicator, StringComparison.Ordinal);
        Assert.Contains("otin", window.ViewModel.ScriptIndicator, StringComparison.Ordinal);
        Assert.False(window.ViewModel.IsModified);
    }

    [AvaloniaFact]
    public async Task Typing_triggers_a_debounced_check_and_marks_the_document_modified()
    {
        var window = TestServices.NewWindow();
        window.SetText("Bu kitob yaxshi.");
        await window.CheckNowAsync();
        Assert.Equal(0, window.UnderlinedCount);
        window.Editor.Document.Insert(window.Editor.Document.TextLength, " Bu kitb.");
        Assert.True(window.ViewModel!.IsModified);
        Assert.EndsWith("•  — UzImlo — imlo tekshiruvi".Replace("  ", " ", StringComparison.Ordinal), window.ViewModel.Title, StringComparison.Ordinal);
        await WaitFor(() => window.UnderlinedCount == 1);
        Assert.Equal(1, window.UnderlinedCount);
    }

    [AvaloniaFact]
    public async Task Underlines_follow_edits_before_the_next_check()
    {
        var window = TestServices.NewWindow();
        window.SetText("kitb va kitb");
        await window.CheckNowAsync();
        window.Editor.Document.Insert(0, "Bugun ");
        var issues = window.UnderlinedIssues;
        Assert.Equal([6, 14], issues.Select(i => i.Start));
        window.Editor.Document.Insert(8, "x"); // inside the first word: its underline goes
        Assert.Single(window.UnderlinedIssues);
    }

    [AvaloniaFact]
    public async Task Context_menu_offers_suggestions_ignore_and_dictionary()
    {
        var services = TestServices.Create();
        var window = TestServices.NewWindow(services);
        window.SetText("Bu kitb juda yaxshi.");
        await window.CheckNowAsync();
        var menu = window.BuildContextMenu(4);
        var headers = menu.Items.OfType<MenuItem>().Select(i => i.Header as string).ToList();
        Assert.Equal("kitob", headers[0]);
        Assert.Contains("Oʻtkazib yuborish", headers);
        Assert.Contains("Lugʻatga qoʻshish", headers);
        Assert.Contains("Izoh", headers);
        menu.Items.OfType<MenuItem>().First().Command!.Execute(null);
        Assert.Equal("Bu kitob juda yaxshi.", window.Text);

        window.SetText("Mening ismim Zarnigorbonu.");
        await window.CheckNowAsync();
        Assert.Equal(1, window.UnderlinedCount);
        window.AddToDictionary("Zarnigorbonu");
        await window.CheckNowAsync();
        Assert.Equal(0, window.UnderlinedCount);
        Assert.Contains("zarnigorbonu", File.ReadAllText(services.Store.DictionaryPath), StringComparison.OrdinalIgnoreCase);

        window.SetText("Qwzrtyx kitb.");
        await window.CheckNowAsync();
        window.IgnoreWord("kitb");
        await window.CheckNowAsync();
        Assert.DoesNotContain(window.UnderlinedIssues, i => i.Word == "kitb");
    }

    [AvaloniaFact]
    public async Task Replace_all_is_one_undo_step()
    {
        var window = TestServices.NewWindow();
        window.SetText("kitb, kitb va kitb.");
        await window.CheckNowAsync();
        window.ReplaceAll("kitb", "kitob");
        Assert.Equal("kitob, kitob va kitob.", window.Text);
        window.Editor.Undo();
        Assert.Equal("kitb, kitb va kitb.", window.Text);
    }

    [AvaloniaFact]
    public async Task Error_list_groups_words_and_jumps_to_the_next_occurrence()
    {
        var window = TestServices.NewWindow();
        window.SetText("kitb bir. Yaxshi kitb. Qalamm.");
        await window.CheckNowAsync();
        var items = window.ViewModel!.ErrorItems;
        Assert.Equal([("kitb", 2), ("Qalamm", 1)], items.Select(i => (i.Word, i.Count)));
        window.ErrorList.SelectedItem = items[0];
        Assert.Equal((0, 4), (window.Editor.SelectionStart, window.Editor.SelectionLength));
        window.ErrorList.SelectedItem = items[0];
        Assert.Equal(17, window.Editor.SelectionStart);
        window.ViewModel.ShowErrorList = false;
        Assert.False(window.ErrorPanel.IsVisible);
        window.Editor.Document.Insert(0, "Hali ham ");
        Assert.True(window.ViewModel.IsModified); // editing continues with the list closed
    }

    [AvaloniaFact]
    public void Transliteration_converts_the_text_in_one_undo_step()
    {
        var window = TestServices.NewWindow();
        window.SetText("Бу китоб жуда яхши. Ўзбекистон.");
        window.Transliterate(Script.Latin95);
        Assert.Equal("Bu kitob juda yaxshi. Oʻzbekiston.", window.Text);
        window.Transliterate(Script.Latin26);
        Assert.Equal("Bu kitob juda yaxşi. Özbekiston.", window.Text);
        window.Transliterate(Script.Cyrillic);
        Assert.Equal("Бу китоб жуда яхши. Ўзбекистон.", window.Text);
        window.Editor.Undo();
        Assert.Equal("Bu kitob juda yaxşi. Özbekiston.", window.Text);
        window.Editor.Select(0, 2);
        window.Transliterate(Script.Cyrillic);
        Assert.Equal("Бу kitob juda yaxşi. Özbekiston.", window.Text);
    }

    [AvaloniaFact]
    public void Cleanup_and_paste_sanitising()
    {
        var window = TestServices.NewWindow();
        window.SetText("Bu  kitob ,  juda\tyaxshi .");
        Assert.True(window.ApplyCleanup(Cleanup.RemoveExtraSpaces) > 0);
        Assert.Equal("Bu kitob, juda yaxshi.", window.Text);
        window.Editor.Undo();
        Assert.Equal("Bu  kitob ,  juda\tyaxshi .", window.Text);

        window.SetText(string.Empty);
        window.InsertSanitized("<p><b>Bu</b>&nbsp;kitob\u00AD\u200B yaxshi</p>");
        Assert.Equal("Bu kitob yaxshi", window.Text.Trim());
    }

    [AvaloniaFact]
    public async Task Izoh_panel_explains_the_word()
    {
        var window = TestServices.NewWindow();
        window.SetText("Kitoblarimizda yangi soʻzlar bor.");
        window.Editor.CaretOffset = 3;
        await window.ShowIzohAsync();
        var vm = window.ViewModel!;
        Assert.True(vm.ShowIzoh);
        Assert.True(window.IzohPanel.IsVisible);
        Assert.Single(vm.IzohReadings, r => r.Segmented == "kitob + lar + imiz + da" && r.Gloss == "book");
        Assert.Contains(vm.IzohReadings[0].Suffixes, s => s.Contains("koʻplik", StringComparison.Ordinal));
        Assert.True(vm.IzohHasGloss);
        await vm.ExplainAsync("qwxz");
        Assert.Equal("Bu soʻz lugʻatda yoʻq.", vm.IzohMessage);
    }

    [AvaloniaFact]
    public async Task Opens_and_saves_documents()
    {
        var window = TestServices.NewWindow();
        string dir = TestServices.NewUserDirectory();
        string docx = Path.Combine(dir, "a.docx");
        DocumentFile.Save(docx, "Bu kitb.\nБу китоб.");
        await window.OpenAsync(docx);
        Assert.Equal("Bu kitb.\nБу китоб.", window.Text);
        Assert.Equal(docx, window.ViewModel!.FilePath);
        Assert.False(window.ViewModel.IsModified);
        Assert.Equal(1, window.UnderlinedCount);
        window.Editor.Document.Replace(3, 4, "kitob");
        Assert.True(window.ViewModel.IsModified);
        Assert.True(await window.SaveAsync(false));
        Assert.False(window.ViewModel.IsModified);
        Assert.Equal("Bu kitob.\nБу китоб.", DocumentFile.Open(docx).Text);
        string txt = Path.Combine(dir, "b.txt");
        Assert.True(await window.SaveAsync(true, txt));
        Assert.Equal("Bu kitob.\r\nБу китоб.", File.ReadAllText(txt));
        Assert.Equal(txt, window.ViewModel.Services.Settings.RecentFiles[0]);
    }

    [AvaloniaFact]
    public async Task Main_window_screenshots()
    {
        var window = TestServices.NewWindow();
        window.SetText(Sample + "\nKitoblarimizda soʻzlar.");
        await window.CheckNowAsync();
        window.Editor.CaretOffset = Sample.Length + 3;
        await window.ShowIzohAsync();
        Dispatcher.UIThread.RunJobs();
        Save(window, "main-window.png");

        Localization.Localizer.Instance.SetLanguage("cyr");
        try
        {
            Dispatcher.UIThread.RunJobs();
            var fileMenu = (MenuItem)window.MainMenu.Items[0]!;
            Assert.Equal("_Файл", fileMenu.Header);
            await WaitFor(() => window.ViewModel!.IzohReadings.Count > 0);
            Assert.Contains("кўплик", window.ViewModel!.IzohReadings[0].Suffixes[0], StringComparison.Ordinal);
            Assert.StartsWith("Қатор", window.ViewModel.PositionText, StringComparison.Ordinal);
            Save(window, "main-window-cyr.png");
        }
        finally
        {
            Localization.Localizer.Instance.SetLanguage("lat95");
        }
    }

    [Fact]
    public void Selftest_passes()
    {
        var output = new StringWriter();
        Assert.Equal(0, SelfTest.Run(output, TestServices.NewUserDirectory()));
        Assert.Contains("selftest: OK", output.ToString(), StringComparison.Ordinal);
    }

    private static void Save(Avalonia.Controls.Window window, string name)
    {
        var frame = window.CaptureRenderedFrame();
        Assert.NotNull(frame);
        string path = Path.Combine(Screenshots.Directory, name);
        frame!.Save(path, Avalonia.Media.Imaging.PngBitmapEncoderOptions.Default);
        Assert.True(new FileInfo(path).Length > 1000);
    }

    private static async Task WaitFor(Func<bool> condition)
    {
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(50);
            Dispatcher.UIThread.RunJobs();
        }
    }
}
