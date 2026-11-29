// Copyright (c) 2026 Costas Kirgoussios
//
// This software is licensed under the PolyForm Noncommercial License 1.0.0.
// You may obtain a copy of the License at:
// https://polyformproject.org/licenses/noncommercial/1.0.0/



using System.Diagnostics;

namespace Clavity.Ls.Install;

/// <summary>Runs the loose register-plugin.ps1 (shipped next to clavity-ls.exe) via Windows PowerShell 5.1
/// `-ExecutionPolicy Bypass -File` with named args — the same proven primitive the four plugin-only Inno
/// members use. (Option B, 2026-07-19: the embed+-EncodedCommand stream is infeasible — the script's base64
/// exceeds the 32767 CreateProcess command-line limit, stdin -Command - rejects the leading param(), and
/// Windows PowerShell 5.1 has no -File -.)</summary>
public static class PowerShellRegistrar
{
    /// <summary>register-plugin.ps1 sits next to the running binary (installer [Files] ships it to {app};
    /// the csproj copies it next to the build/test binary via CopyToOutputDirectory).</summary>
    public static string ScriptPath() => Path.Combine(AppContext.BaseDirectory, "register-plugin.ps1");

    /// <summary>Windows PowerShell 5.1 by explicit native-System path. The C# process is 64-bit on x64, so
    /// SpecialFolder.System is the real System32 (no WOW64 concern, unlike Inno's 32-bit setup).</summary>
    private static string PowerShellExe() =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsPowerShell", "v1.0", "powershell.exe");

    /// <summary>The shipped entry: no per-call environment, the child inherits this process's.</summary>
    public static ProcessOutcome Stream(RegistrarRequest req) => StreamWith(req, null);

    /// <summary>Pure: the exact child command line plus an optional per-call environment override, applied to the
    /// CHILD only (a test needs its own PATH without mutating the process-wide one, ROADMAP section 116).</summary>
    internal static ProcessStartInfo BuildStartInfo(
        RegistrarRequest req, string powerShellExe, string script, IReadOnlyDictionary<string, string>? environment)
    {
        var psi = new ProcessStartInfo(powerShellExe)
        {
            UseShellExecute = false,
        };
        psi.ArgumentList.Add("-NoProfile");
        psi.ArgumentList.Add("-ExecutionPolicy"); psi.ArgumentList.Add("Bypass");
        psi.ArgumentList.Add("-File"); psi.ArgumentList.Add(script);
        psi.ArgumentList.Add(req.Verb.Equals("uninstall", StringComparison.OrdinalIgnoreCase) ? "-Uninstall" : "-Install");
        psi.ArgumentList.Add("-PluginName"); psi.ArgumentList.Add(req.PluginName);
        psi.ArgumentList.Add("-MarketplaceName"); psi.ArgumentList.Add(req.MarketplaceName);
        psi.ArgumentList.Add("-AppDir"); psi.ArgumentList.Add(req.AppDir ?? "");
        psi.ArgumentList.Add("-Agent"); psi.ArgumentList.Add(req.Agent);
        if (environment is not null)
            foreach (var (key, value) in environment)
                psi.Environment[key] = value;
        return psi;
    }

    internal static ProcessOutcome StreamWith(RegistrarRequest req, IReadOnlyDictionary<string, string>? environment)
    {
        var script = ScriptPath();
        if (!File.Exists(script))
        {
            // install: hard fail (3). uninstall: fail-open (4 => treated as ok) — nothing to deregister.
            var missCode = req.Verb.Equals("uninstall", StringComparison.OrdinalIgnoreCase) ? 4 : 3;
            return new ProcessOutcome(missCode, $"register-plugin.ps1 not found next to clavity-ls ({script})");
        }
        try
        {
            var psi = BuildStartInfo(req, PowerShellExe(), script, environment);
            var r = BoundedProcess.Run(psi, TimeSpan.FromSeconds(90));
            if (r.TimedOut) return new ProcessOutcome(124, "register-plugin.ps1 timed out after 90s");
            return new ProcessOutcome(r.ExitCode, r.StdOut + r.StdErr);
        }
        catch (Exception e)
        {
            return new ProcessOutcome(127, e.Message);
        }
    }
}
