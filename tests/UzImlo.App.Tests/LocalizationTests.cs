using System.Text.RegularExpressions;
using UzImlo.App.Localization;
using UzImlo.Core;
using UzImlo.Core.Checking;

namespace UzImlo.App.Tests;

public partial class LocalizationTests
{
    [Fact]
    public void Every_key_used_by_the_interface_exists()
    {
        var l = Localizer.Instance;
        string src = Path.Combine(FindRepo(), "src", "UzImlo.App");
        var used = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string file in Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories).Where(f => f.EndsWith(".axaml", StringComparison.Ordinal) || f.EndsWith(".cs", StringComparison.Ordinal)))
        {
            if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            {
                continue;
            }

            string text = File.ReadAllText(file);
            foreach (Match m in XamlKey().Matches(text))
            {
                used.Add(m.Groups[1].Value);
            }

            foreach (Match m in CodeKey().Matches(text))
            {
                used.Add(m.Groups[1].Value);
            }
        }

        Assert.True(used.Count > 60, $"only {used.Count} keys found");
        var missing = used.Where(k => !l.Keys.Contains(k) && !k.EndsWith('.')).ToList();
        Assert.True(missing.Count == 0, "missing strings: " + string.Join(", ", missing));
    }

    [Theory]
    [InlineData("lat95", Script.Latin95)]
    [InlineData("lat26", Script.Latin26)]
    [InlineData("cyr", Script.Cyrillic)]
    public void Every_Uzbek_string_passes_UzImlos_own_checker(string language, Script script)
    {
        var l = Localizer.Instance;
        var checker = TestServices.Create().Checker;
        var options = CheckerOptions.Default with { LatinOrthography = script == Script.Cyrillic ? null : script, StrictTypography = true };
        var problems = new List<string>();
        foreach (string key in l.Keys)
        {
            // Check only the converted parts: `backtick` segments are names kept as written.
            string[] parts = l.Source(key).Split('`');
            for (int i = 0; i < parts.Length; i += 2)
            {
                string text = l.Generate(parts[i], language).Replace("_", string.Empty, StringComparison.Ordinal);
                foreach (var issue in checker.Check(text, 0, text.Length, options, null))
                {
                    problems.Add($"{key}: {issue.Word} ({issue.Kind})");
                }

                if (script == Script.Cyrillic && text.Any(c => c is (>= 'a' and <= 'z') or (>= 'A' and <= 'Z')))
                {
                    problems.Add($"{key}: Latin letters in Cyrillic text: {text}");
                }
            }
        }

        Assert.True(problems.Count == 0, string.Join("\n", problems));
    }

    // UI thread: open windows from other tests are bound to the shared localizer.
    [Avalonia.Headless.XUnit.AvaloniaFact]
    public void Switching_language_updates_strings_and_unknown_ids_fall_back()
    {
        var l = Localizer.Instance;
        try
        {
            l.SetLanguage("cyr");
            Assert.Equal("_Файл", l["menu.file"]);
            Assert.Equal("UzImlo — имло текшируви", l["app.title"]);
            l.SetLanguage("lat26");
            Assert.Equal("Şaxsiy luğat…", l["menu.check.dictionary"]);
            l.SetLanguage("en");
            Assert.Equal("Personal dictionary…", l["menu.check.dictionary"]);
            Assert.Equal("Errors: 3", l.Format("status.errors", 3));
            l.SetLanguage("xx");
            Assert.Equal("lat95", l.Language);
            Assert.Equal("no.such.key", l["no.such.key"]);
        }
        finally
        {
            l.SetLanguage("lat95");
        }
    }

    private static string FindRepo()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UzImlo.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("repository root");
    }

    [GeneratedRegex(@"\{loc:(?:Tr|Tip) ([a-zA-Z0-9.]+)[,}]")]
    private static partial Regex XamlKey();

    [GeneratedRegex(@"(?:_l|L)(?:\[|\.Format\()""([a-zA-Z0-9.]+)""")]
    private static partial Regex CodeKey();
}
