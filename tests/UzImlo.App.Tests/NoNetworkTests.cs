using System.Reflection;
using System.Text.RegularExpressions;

namespace UzImlo.App.Tests;

/// <summary>F-11: the shipped UzImlo code never uses the network (no telemetry, no update check).</summary>
public partial class NoNetworkTests
{
    private static readonly string[] Shipped = ["UzImlo.Core", "UzImlo"];

    [Fact]
    public void Shipped_assemblies_reference_no_networking_assembly()
    {
        foreach (string name in Shipped)
        {
            var asm = Assembly.Load(name);
            var net = asm.GetReferencedAssemblies()
                .Select(a => a.Name ?? string.Empty)
                .Where(n => n.StartsWith("System.Net", StringComparison.Ordinal) || n.Contains("Http", StringComparison.Ordinal))
                .ToList();
            Assert.True(net.Count == 0, $"{name} references {string.Join(", ", net)}");
        }
    }

    [Fact]
    public void Shipped_source_uses_no_network_api()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "UzImlo.slnx")))
        {
            dir = dir.Parent;
        }

        Assert.NotNull(dir);
        var hits = new List<string>();
        foreach (string project in new[] { "UzImlo.Core", "UzImlo.App", "UzImlo.Cli" })
        {
            foreach (string file in Directory.EnumerateFiles(Path.Combine(dir!.FullName, "src", project), "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
                {
                    continue;
                }

                foreach (Match m in NetworkApi().Matches(File.ReadAllText(file)))
                {
                    hits.Add($"{Path.GetFileName(file)}: {m.Value}");
                }
            }
        }

        Assert.True(hits.Count == 0, string.Join("\n", hits));
    }

    [GeneratedRegex(@"System\.Net\b|HttpClient|WebClient|WebRequest|TcpClient|UdpClient|Socket\b|Dns\.")]
    private static partial Regex NetworkApi();
}
