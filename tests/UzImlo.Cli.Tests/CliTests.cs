using UzImlo.Cli;

namespace UzImlo.Cli.Tests;

public class CliTests
{
    private static (int Code, string Out, string Err) Run(string stdin, params string[] args)
    {
        var o = new StringWriter();
        var e = new StringWriter();
        int code = Program.Run(args, new StringReader(stdin), o, e);
        return (code, o.ToString(), e.ToString());
    }

    [Fact]
    public void Check_reports_misspellings_with_line_and_column()
    {
        var (code, output, _) = Run("Bu kitob yaxshi.\nBu kitb yomon.\n", "check");
        Assert.Equal(1, code);
        Assert.Contains("2:4: imlo xatosi [lat95] kitb", output, StringComparison.Ordinal);
    }

    [Fact]
    public void Check_exits_zero_for_clean_text()
    {
        var (code, output, _) = Run("Бу китоб жуда яхши.", "check");
        Assert.Equal(0, code);
        Assert.Equal(string.Empty, output);
    }

    [Fact]
    public void Check_tsv_format()
    {
        var (_, output, _) = Run("китб", "check", "--format", "tsv");
        Assert.Equal("1\t1\tSpelling\tcyr\tкитб\t", output.TrimEnd('\r', '\n'));
    }

    [Fact]
    public void Translit_between_latin_alphabets()
    {
        Assert.Equal("Özbekiston şahri", Run("Oʻzbekiston shahri", "translit", "--to", "lat26").Out);
        Assert.Equal("Oʻzbekiston shahri", Run("Özbekiston şahri", "translit", "--to", "lat95").Out);
    }

    [Fact]
    public void Stats_lists_every_script()
    {
        var (code, output, _) = Run(string.Empty, "stats");
        Assert.Equal(0, code);
        Assert.Contains("cyr", output, StringComparison.Ordinal);
        Assert.Contains("lat95", output, StringComparison.Ordinal);
        Assert.Contains("lat26", output, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("bogus")]
    [InlineData("check", "--nope")]
    [InlineData("check", "--script", "greek")]
    public void Usage_errors_exit_two(params string[] args) => Assert.Equal(2, Run(string.Empty, args).Code);

    [Fact]
    public void Version_and_help()
    {
        Assert.StartsWith("uzimlo-cli ", Run(string.Empty, "--version").Out, StringComparison.Ordinal);
        Assert.Contains("Usage", Run(string.Empty, "--help").Out, StringComparison.Ordinal);
    }
}
