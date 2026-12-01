using System.Diagnostics;
using UzImlo.Core;
using UzImlo.Core.Checking;
using UzImlo.Core.Text;

namespace UzImlo.App.Services;

/// <summary>
/// <c>UzImlo --selftest</c> (F-22): loads all data without opening a window, checks known-good and
/// known-bad text in every script and a conversion, then exits 0 (pass) or 1 (fail).
/// </summary>
public static class SelfTest
{
    /// <summary>Runs the self-test and writes a short report.</summary>
    public static int Run(TextWriter output)
    {
        var sw = Stopwatch.StartNew();
        var failures = new List<string>();
        try
        {
            var services = AppServices.Create();
            var checker = services.Checker;
            Expect(failures, checker, "Bu kitob juda yaxshi. Oʻzbekiston Respublikasi.", 0, "lat95 clean");
            Expect(failures, checker, "Бу китоб жуда яхши. Ўзбекистон Республикаси.", 0, "cyr clean");
            Expect(failures, checker, "Bu kitob juda yaxşi. Özbekiston Respublikasi.", 0, "lat26 clean");
            Expect(failures, checker, "Bu kitb juda yaxshi.", 1, "lat95 misspelling");
            Expect(failures, checker, "Бу китб жуда яхши.", 1, "cyr misspelling");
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
