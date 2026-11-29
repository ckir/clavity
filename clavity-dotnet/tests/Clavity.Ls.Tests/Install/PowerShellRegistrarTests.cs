// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using Clavity.Ls.Install;

namespace Clavity.Ls.Tests.Install;

/// <summary>The registrar's child command line and per-call environment, proved on any OS: BuildStartInfo is
/// pure, so nothing here spawns PowerShell (ROADMAP section 116).</summary>
public sealed class PowerShellRegistrarTests
{
    private const string Exe = @"C:\ps\powershell.exe";
    private const string Script = @"C:\app\register-plugin.ps1";

    private static RegistrarRequest Req(string verb = "install", string? appDir = @"C:\app") =>
        new(verb, "clavity-dotnet", "clavity-market", appDir!, "agy");

    [Fact]
    public void BuildStartInfo_install_builds_the_exact_argument_list()
    {
        var psi = PowerShellRegistrar.BuildStartInfo(Req(), Exe, Script, null);

        Assert.Equal(Exe, psi.FileName);
        Assert.Equal(new[]
        {
            "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", Script, "-Install",
            "-PluginName", "clavity-dotnet", "-MarketplaceName", "clavity-market",
            "-AppDir", @"C:\app", "-Agent", "agy",
        }, psi.ArgumentList.ToArray());
    }

    // "uninstall" is what PluginInstaller passes (PluginInstaller.cs:32); the other casings pin that the compare
    // is not against one literal spelling.
    [Theory]
    [InlineData("uninstall")]
    [InlineData("Uninstall")]
    [InlineData("UNINSTALL")]
    public void BuildStartInfo_uninstall_passes_Uninstall_case_insensitively(string verb)
    {
        var psi = PowerShellRegistrar.BuildStartInfo(Req(verb), Exe, Script, null);

        Assert.Equal("-Uninstall", psi.ArgumentList[5]);
        Assert.DoesNotContain("-Install", psi.ArgumentList);
    }

    [Fact]
    public void BuildStartInfo_applies_the_environment_override_to_the_child()
    {
        var psi = PowerShellRegistrar.BuildStartInfo(
            Req(), Exe, Script, new Dictionary<string, string> { ["PATH"] = "x" });

        Assert.Equal("x", psi.Environment["PATH"]);
    }

    [Fact]
    public void BuildStartInfo_applies_the_override_to_the_child_only_never_to_this_process()
    {
        // A key no other test reads, so setting it process-wide cannot race a parallel test; the override of PATH
        // itself is checked by the sibling test, and the process PATH is read before and after.
        const string key = "CLAVITY_S116_CHILD_ONLY_PROBE";
        var pathBefore = Environment.GetEnvironmentVariable("PATH");

        var psi = PowerShellRegistrar.BuildStartInfo(
            Req(), Exe, Script, new Dictionary<string, string> { [key] = "child" });

        Assert.Equal("child", psi.Environment[key]);
        Assert.Null(Environment.GetEnvironmentVariable(key));
        Assert.Equal(pathBefore, Environment.GetEnvironmentVariable("PATH"));
        // An override adds to the inherited environment: the child still gets PATH (and USERPROFILE/APPDATA,
        // which register-plugin.ps1's Start-Job needs); a Clear() inside the override branch would drop them.
        Assert.Equal(pathBefore, psi.Environment["PATH"]);
    }

    [Fact]
    public void BuildStartInfo_without_an_override_leaves_the_inherited_environment()
    {
        var psi = PowerShellRegistrar.BuildStartInfo(Req(), Exe, Script, null);

        Assert.Equal(Environment.GetEnvironmentVariable("PATH"), psi.Environment["PATH"]);
        Assert.False(psi.UseShellExecute);
    }

    [Fact]
    public void BuildStartInfo_maps_a_null_AppDir_to_an_empty_argument()
    {
        var psi = PowerShellRegistrar.BuildStartInfo(Req(appDir: null), Exe, Script, null);

        var i = psi.ArgumentList.IndexOf("-AppDir");
        Assert.Equal("", psi.ArgumentList[i + 1]);
    }
}
