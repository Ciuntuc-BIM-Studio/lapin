using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using Lapin.Platform;

namespace Lapin.Host;

/// <summary>
/// The Pythons on this computer, for Preferences → Python to pick from (<c>script.pythons {refresh?}</c>; docs/python.md,
/// *Using topologicpy*): those <see cref="ScriptHost.FindPython"/> tries, conda's, mamba's and micromamba's environments,
/// pyenv's versions, virtualenvwrapper's and Poetry's environments, and every Python a Run has used before
/// (<c>&lt;user-dir&gt;/pythons-used.json</c>). Each is only asked its version (<see cref="ScriptHost.Probe"/>, as
/// <c>python --version</c> would answer), never given anything else to run; the one program besides is <c>conda env list
/// --json</c>, when conda is on the PATH. Python 3.11 or newer is marked usable.
/// </summary>
public static class PythonFinder
{
    /// <summary>A Python to ask: where it is (a path, or a command on the PATH), where it was found, and its environment's name.</summary>
    public sealed record Candidate(string Path, string Source, string? Env = null);

    /// <summary>The folders conda, mamba and micromamba install into (each holding <c>envs/</c>), under the user's home.</summary>
    public static readonly string[] CondaRoots = ["miniconda3", "anaconda3", "miniforge3", "mambaforge", "micromamba", ".local/share/mamba", "miniconda", "anaconda"];

    /// <summary>The most Pythons remembered as used.</summary>
    public const int MaxUsed = 20;

    static JsonObject? _cache;
    static readonly SemaphoreSlim Gate = new(1, 1);

    /// <summary>
    /// What to ask, in order, each once (by its full path): the commands and places <see cref="ScriptHost.FindPython"/> tries,
    /// the conda roots and their environments (<paramref name="condaEnvs"/>: what conda lists, and the
    /// prefixes in <c>~/.conda/environments.txt</c>), pyenv's versions, virtualenvwrapper's and Poetry's environments, then the
    /// Pythons used before. Only
    /// what exists is listed. Pure but for the file system, so the tests give it a home of their own.
    /// </summary>
    public static List<Candidate> Candidates(string home, IEnumerable<string> used, IEnumerable<string> condaEnvs, bool windows)
    {
        var list = new List<Candidate>();
        var seen = new HashSet<string>(windows ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
        void Add(string path, string source, string? env = null)
        {
            if (string.IsNullOrWhiteSpace(path)) return;
            var rooted = System.IO.Path.IsPathRooted(path);
            if (rooted && !File.Exists(path)) return;
            if (!seen.Add(rooted ? System.IO.Path.GetFullPath(path) : path)) return;
            list.Add(new Candidate(path, source, env));
        }
        string InEnv(string prefix) => windows ? System.IO.Path.Combine(prefix, "python.exe") : System.IO.Path.Combine(prefix, "bin", "python");
        string InVenv(string prefix) => windows ? System.IO.Path.Combine(prefix, "Scripts", "python.exe") : System.IO.Path.Combine(prefix, "bin", "python");
        IEnumerable<string> Dirs(string dir)
        {
            try { return Directory.Exists(dir) ? Directory.GetDirectories(dir).Order(StringComparer.Ordinal) : []; }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return []; }
        }

        if (Environment.GetEnvironmentVariable("LAPIN_PYTHON") is { Length: > 0 } envPython) Add(envPython, "LAPIN_PYTHON");
        if (windows)
        {
            Add("python", "PATH");
            Add("python3", "PATH");
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            foreach (var v in new[] { "314", "313", "312", "311", "310" }) Add(System.IO.Path.Combine(local, "Programs", "Python", $"Python{v}", "python.exe"), "python.org");
        }
        else
        {
            Add("python3", "PATH");
            Add("python", "PATH");
            foreach (var f in new[] { "/opt/homebrew/bin/python3", "/usr/local/bin/python3", "/Library/Frameworks/Python.framework/Versions/Current/bin/python3", "/usr/bin/python3" })
                Add(f, f.StartsWith("/Library", StringComparison.Ordinal) ? "python.org" : f.StartsWith("/usr/bin", StringComparison.Ordinal) ? "system" : "Homebrew");
            Add(System.IO.Path.Combine(home, ".local/bin/python3"), "user");
        }

        // conda, mamba and micromamba: each root's own Python (its base) and its environments.
        var condaPrefixes = new List<string>();
        foreach (var root in CondaRoots.Select(r => System.IO.Path.Combine(home, r)).Concat(windows ? [] : ["/opt/miniconda3", "/opt/anaconda3", "/opt/homebrew/Caskroom/miniconda/base", "/opt/homebrew/Caskroom/miniforge/base"]))
        {
            if (!Directory.Exists(root)) continue;
            condaPrefixes.Add(root);
            condaPrefixes.AddRange(Dirs(System.IO.Path.Combine(root, "envs")));
        }
        condaPrefixes.AddRange(condaEnvs);
        var environments = System.IO.Path.Combine(home, ".conda", "environments.txt");
        try { if (File.Exists(environments)) condaPrefixes.AddRange(File.ReadAllLines(environments).Select(l => l.Trim()).Where(l => l.Length > 0)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        foreach (var prefix in condaPrefixes)
        {
            var name = System.IO.Path.GetFileName(prefix.TrimEnd('/', '\\'));
            var isEnv = System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(prefix.TrimEnd('/', '\\')) ?? "") == "envs";
            Add(InEnv(prefix), "conda", isEnv ? name : "base");
        }

        // pyenv's versions, virtualenvwrapper's and Poetry's environments.
        foreach (var d in Dirs(System.IO.Path.Combine(home, ".pyenv", "versions"))) Add(InEnv(d) is var p && File.Exists(p) ? p : InVenv(d), "pyenv", System.IO.Path.GetFileName(d));
        foreach (var d in Dirs(System.IO.Path.Combine(home, ".virtualenvs"))) Add(InVenv(d), "venv", System.IO.Path.GetFileName(d));
        foreach (var poetry in new[] { System.IO.Path.Combine(home, "Library", "Caches", "pypoetry", "virtualenvs"), System.IO.Path.Combine(home, ".cache", "pypoetry", "virtualenvs") })
            foreach (var d in Dirs(poetry)) Add(InVenv(d), "poetry", System.IO.Path.GetFileName(d));
        // Last, so one found above keeps the name of where it is (conda: topology), not only that it was used.
        foreach (var u in used) Add(u, "used before");
        return list;
    }

    /// <summary>The environments <c>conda env list --json</c> names, when conda is on the PATH (ten seconds at most); none otherwise.</summary>
    public static IReadOnlyList<string> CondaEnvList()
    {
        var conda = OnPath(OperatingSystem.IsWindows() ? ["conda.exe", "conda.bat"] : ["conda"]);
        if (conda == null) return [];
        try
        {
            var psi = new ProcessStartInfo(conda) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
            foreach (var a in new[] { "env", "list", "--json" }) psi.ArgumentList.Add(a);
            using var p = Process.Start(psi);
            if (p == null) return [];
            var text = p.StandardOutput.ReadToEndAsync();
            _ = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(10_000)) { try { p.Kill(true); } catch (InvalidOperationException) { } return []; }
            return JsonNode.Parse(text.Result)?["envs"] is JsonArray envs ? [.. envs.Select(e => (string?)e).OfType<string>()] : [];
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException or JsonException) { return []; }
    }

    static string? OnPath(string[] names)
    {
        foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(System.IO.Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            foreach (var n in names)
            {
                var f = System.IO.Path.Combine(dir, n);
                if (File.Exists(f)) return f;
            }
        return null;
    }

    /// <summary>The Pythons a Run has used, newest first (<c>&lt;user-dir&gt;/pythons-used.json</c>).</summary>
    public static List<string> Used(string? userDir)
    {
        if (userDir == null) return [];
        var f = System.IO.Path.Combine(userDir, "pythons-used.json");
        try
        {
            return File.Exists(f) && JsonNode.Parse(File.ReadAllText(f))?["used"] is JsonArray a ? [.. a.Select(n => (string?)n).OfType<string>()] : [];
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { return []; }
    }

    /// <summary>The Python a kernel was started with, remembered first (a venv the user named stays listed when the preference changes).</summary>
    public static void Remember(string? userDir, string executable)
    {
        if (userDir == null || string.IsNullOrWhiteSpace(executable) || !System.IO.Path.IsPathRooted(executable)) return;
        var list = Used(userDir).Where(u => u != executable).Prepend(executable).Take(MaxUsed).ToList();
        try
        {
            Directory.CreateDirectory(userDir);
            AtomicFile.WriteText(System.IO.Path.Combine(userDir, "pythons-used.json"),
                new JsonObject { ["used"] = new JsonArray([.. list.Select(u => (JsonNode)u)]) }.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        _cache = null;
    }

    /// <summary>
    /// <c>script.pythons</c>: <c>{pythons: [{path, executable, version, usable, source, env?}], minimum}</c>, each Python once (by
    /// the executable it says it is), in the order found. Kept until <paramref name="refresh"/> or a new Python is used.
    /// </summary>
    public static async Task<JsonObject> List(string? userDir, bool refresh)
    {
        await Gate.WaitAsync();
        try
        {
            if (_cache != null && !refresh) return (JsonObject)_cache.DeepClone();
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var candidates = Candidates(home, Used(userDir), await Task.Run(CondaEnvList), OperatingSystem.IsWindows());
            using var slots = new SemaphoreSlim(8);
            var probed = await Task.WhenAll(candidates.Select(async c =>
            {
                await slots.WaitAsync();
                try { return (c, Found: await Task.Run(() => ScriptHost.Probe(c.Path, []))); }
                finally { slots.Release(); }
            }));
            var seen = new HashSet<string>(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            var rows = new JsonArray();
            foreach (var (c, found) in probed)
            {
                if (found == null || !seen.Add(found.Executable)) continue;
                rows.Add((JsonNode)new JsonObject
                {
                    ["path"] = System.IO.Path.IsPathRooted(c.Path) ? c.Path : found.Executable,
                    ["executable"] = found.Executable,
                    ["version"] = found.Version.ToString(),
                    ["usable"] = found.Version >= ScriptHost.Minimum,
                    ["source"] = c.Source,
                    ["env"] = c.Env,
                });
            }
            _cache = new JsonObject { ["pythons"] = rows, ["minimum"] = ScriptHost.Minimum.ToString() };
            return (JsonObject)_cache.DeepClone();
        }
        finally { Gate.Release(); }
    }
}
