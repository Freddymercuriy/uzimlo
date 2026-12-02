using System.Diagnostics;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Documents;
using UzImlo.Core.Text;

namespace UzImlo.App.Services;

/// <summary>
/// <c>UzImlo --selftest</c> (F-22): loads all data without opening a window, checks known-good and
/// known-bad text in every script, suggestions, conversion with the lexicon, the Izoh analyser and a
/// .docx round trip, then exits 0 (pass) or 1 (fail). Uses no network and writes no user files.
/// </summary>
public static class SelfTest
{
    /// <summary>Runs the self-test and writes a short report.</summary>
    public static int Run(TextWriter output, string? userDataDirectory = null)
    {
        var sw = Stopwatch.StartNew();
        var failures = new List<string>();
        try
        {
            string temp = userDataDirectory ?? Path.Combine(Path.GetTempPath(), "uzimlo-selftest-" + Environment.ProcessId);
            var services = AppServices.Create(temp);
            output.WriteLine($"selftest: data {services.Data.Description}, loaded in {services.LoadTime.TotalMilliseconds:F0} ms");
            var checker = services.Checker;
            Expect(failures, checker, "Bu kitob juda yaxshi. Oʻzbekiston Respublikasi.", 0, "lat95 clean");
            Expect(failures, checker, "Бу китоб жуда яхши. Ўзбекистон Республикаси.", 0, "cyr clean");
            Expect(failures, checker, "Bu kitob juda yaxşi. Özbekiston Respublikasi.", 0, "lat26 clean");
            Expect(failures, checker, "Kitoblarimizdagi qoʻshiqlarni oʻqiyotganlar.", 0, "lat95 morphology");
            Expect(failures, checker, "Bu kitb juda yaxshi.", 1, "lat95 misspelling");
            Expect(failures, checker, "Бу китб жуда яхши.", 1, "cyr misspelling");
            Expect(failures, checker, "Bu kitb juda yaxşi.", 1, "lat26 misspelling");
            if (!services.Suggester.Suggest("tugri", Script.Latin95).Take(5).Any(s => s.Word == "toʻgʻri"))
            {
                failures.Add("suggestions: tugri → toʻgʻri missing");
            }

            if (services.Transliterator.ConvertWord("konferensiya", Script.Latin95, Script.Cyrillic) != "конференция")
            {
                failures.Add("lat95 → cyr with the lexicon (konferensiya)");
            }

            if (LatinOrthography.ToLat26("oʻzbek") != "özbek")
            {
                failures.Add("lat95 → lat26 conversion");
            }

            foreach (var script in ScriptExtensions.All)
            {
                if (services.Data.Acceptor(script) is null)
                {
                    failures.Add($"no data for {script.Id()}");
                }
            }

            var explainer = services.Explainer.GetAwaiter().GetResult();
            var readings = explainer?.Explain("kitoblarimizda").Readings;
            if (readings is not { Count: > 0 } || readings[0].Segmented != "kitob + lar + imiz + da")
            {
                failures.Add("Izoh analyser");
            }

            using var ms = new MemoryStream();
            DocumentFile.Write(ms, "Бу китоб\nOʻzbek", DocumentFormat.Docx);
            if (DocumentFile.Read(ms.ToArray(), DocumentFormat.Docx).Text != "Бу китоб\nOʻzbek")
            {
                failures.Add(".docx round trip");
            }

            if (userDataDirectory is null && Directory.Exists(temp))
            {
                Directory.Delete(temp, recursive: true);
            }
        }
        catch (Exception ex)
        {
            failures.Add($"exception: {ex.GetType().Name}: {ex.Message}");
        }

        foreach (string f in failures)
        {
            output.WriteLine($"selftest: FAIL {f}");
        }

        output.WriteLine(failures.Count == 0
            ? $"selftest: OK ({sw.ElapsedMilliseconds} ms)"
            : $"selftest: {failures.Count} failure(s)");
        return failures.Count == 0 ? 0 : 1;
    }

    private static void Expect(List<string> failures, SpellChecker checker, string text, int expected, string name)
    {
        int actual = checker.Check(text).Count;
        if (actual != expected)
        {
            failures.Add($"{name}: expected {expected} issue(s), got {actual}");
        }
    }
}
