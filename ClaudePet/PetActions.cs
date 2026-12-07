using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace ClaudePet;

// The things the pet can do on the PC. Each returns what the pet says back.
public sealed class PetActions(Settings settings)
{
    private const string NoExplorer = "Open a folder in File Explorer first, or tell me one (like \"in mes3\").";

    public string Terminal(string target)
    {
        var folder = Folder(target);
        if (folder == null)
            return target.Length == 0 ? NoExplorer : $"I don't know the folder \"{target}\".";

        Start("wt.exe", "-d", folder);
        return $"Terminal in {folder}";
    }

    public string VsCode(string target)
    {
        var folder = Folder(target);
        if (folder == null)
            return target.Length == 0 ? NoExplorer : $"I don't know the folder \"{target}\".";
        if (!settings.Apps.TryGetValue("vs code", out var code))
            return "Add \"vs code\" to Apps in my settings first.";

        Start(code, folder);
        return $"VS Code in {folder}";
    }

    // An app, then a link, then a folder, by the name in settings.json.
    public string Open(string target)
    {
        if (target.Length > 0 && settings.Apps.TryGetValue(target, out var app))
        {
            Start(app);
            return $"Opening {target}";
        }
        if (target.Length > 0 && settings.Urls.TryGetValue(target, out var url))
        {
            Shell(url);
            return $"Opening {url}";
        }

        var folder = Folder(target);
        if (folder != null)
        {
            Start("explorer.exe", folder);
            return $"Opening {folder}";
        }
        return target.Length == 0 ? NoExplorer : $"I don't know \"{target}\". Add it to my settings.json.";
    }

    public string Screenshot() => $"Saved {CaptureScreen()}";

    // Snap screenshots stay on this PC: not in Pictures, which OneDrive syncs.
    public static string SnapsFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ClaudePet", "snaps");

    // Every monitor, saved under Pictures\Screenshots (or `dir`); returns the file. The caller hides the pet first.
    public string CaptureScreen(string? dir = null)
    {
        var area = System.Windows.Forms.SystemInformation.VirtualScreen;   // real pixels (per-monitor DPI aware)
        using var bitmap = new System.Drawing.Bitmap(area.Width, area.Height);
        using (var g = System.Drawing.Graphics.FromImage(bitmap))
            g.CopyFromScreen(area.Left, area.Top, 0, 0, area.Size);

        dir ??= Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "Screenshots");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"ClaudePet-{DateTime.Now:yyyyMMdd-HHmmss}.png");
        bitmap.Save(file, System.Drawing.Imaging.ImageFormat.Png);
        return file;
    }

    // The folders inside `folder`, by name - without hidden and system ones ($Recycle.Bin, System
    // Volume Information...) or ones you can't open. Empty when the folder itself can't be read.
    public static List<string> Subfolders(string folder)
    {
        try
        {
            return new DirectoryInfo(folder).EnumerateDirectories()
                .Where(d => (d.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                .OrderBy(d => d.Name, StringComparer.OrdinalIgnoreCase)
                .Select(d => d.FullName)
                .ToList();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            return [];
        }
    }

    // The code folder for a Claude session, or why there isn't one.
    public (string? Folder, string? Problem) ClaudeFolder(string target)
    {
        var folder = Folder(target);
        return folder != null ? (folder, null) : (null, target.Length == 0 ? NoExplorer : $"I don't know the folder \"{target}\".");
    }

    // A new Windows Terminal window in the folder, running `claude` (your login, your settings, your
    // default model) with the first message. Its own window, so it never lands as a tab beside
    // another session.
    public static void StartClaude(string folder, Guid sessionId, string firstMessage)
    {
        var settings = Path.Combine(Path.GetDirectoryName(SnapsFolder)!, "snap-settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
        File.WriteAllText(settings, ClaudeSession.Settings);
        Start("wt.exe", "-w", "new", "-d", folder, "pwsh", "-NoExit", "-EncodedCommand",
            ClaudeSession.Encode(ClaudeSession.LaunchScript(sessionId, settings, firstMessage)));
    }

    public string Snip()
    {
        Shell("ms-screenclip:");
        return "Snip away!";
    }

    public string Lock()
    {
        Native.LockWorkStation();
        return "Locked. See you!";
    }

    // Lid close = do nothing, idle sleep = never, on battery and plugged in. It's the Windows power
    // plan, so it holds after the pet sleeps, quits or restarts, until "stop never sleep".
    // The state is always read from Windows (no flag file), so a restarted pet reports what's real.
    // "Stop" writes fixed values rather than restoring saved ones: those used to put back "never"
    // when another keep-awake app had already set it, so stop never actually stopped.
    // ponytail: fixed sleep defaults (lid=sleep, idle 30 min AC / 15 min DC); add a setting if you want others.
    public string NeverSleep()
    {
        var now = ReadSleep();
        if (now.IsNeverSleep)
            return $"Never sleep is already on.\n{now}";
        SetPower("SUB_BUTTONS", "LIDACTION", 0, 0);
        SetPower("SUB_SLEEP", "STANDBYIDLE", 0, 0);
        PowerCfg("/setactive", "SCHEME_CURRENT");
        return $"Never sleep on (say \"stop never sleep\").\n{ReadSleep()}";
    }

    public string AllowSleep()
    {
        var now = ReadSleep();
        if (!now.AnyNever)
            return $"Never sleep is already off.\n{now}";
        SetPower("SUB_BUTTONS", "LIDACTION", 1, 1);           // 1 = sleep
        SetPower("SUB_SLEEP", "STANDBYIDLE", 30 * 60, 15 * 60);
        PowerCfg("/setactive", "SCHEME_CURRENT");
        return $"Never sleep off. Your laptop can sleep again.\n{ReadSleep()}";
    }

    private static SleepState ReadSleep()
    {
        var lid = PowerValues("SUB_BUTTONS", "LIDACTION");
        var idle = PowerValues("SUB_SLEEP", "STANDBYIDLE");
        return new(lid[0], lid[1], idle[0], idle[1]);
    }

    // The last two hex values powercfg prints are the current AC and DC ones.
    private static uint[] PowerValues(string sub, string setting) =>
        System.Text.RegularExpressions.Regex.Matches(PowerCfg("/qh", "SCHEME_CURRENT", sub, setting), @"0x([0-9a-fA-F]{8})")
            .TakeLast(2).Select(m => Convert.ToUInt32(m.Groups[1].Value, 16)).ToArray() is { Length: 2 } v
            ? v : throw new InvalidOperationException($"Couldn't read {setting} from powercfg.");

    // Lid action and idle-sleep seconds, plugged in (Ac) and on battery (Dc), as Windows has them.
    internal readonly record struct SleepState(uint LidAc, uint LidDc, uint IdleAc, uint IdleDc)
    {
        public bool IsNeverSleep => LidAc == 0 && LidDc == 0 && IdleAc == 0 && IdleDc == 0;
        public bool AnyNever => LidAc == 0 || LidDc == 0 || IdleAc == 0 || IdleDc == 0;

        public override string ToString() =>
            $"Plugged in: lid {Lid(LidAc)}, sleep {Idle(IdleAc)}\nBattery: lid {Lid(LidDc)}, sleep {Idle(IdleDc)}";

        // Index names as powercfg lists them for LIDACTION.
        private static string Lid(uint v) => v switch
        {
            0 => "does nothing", 1 => "sleeps", 2 => "hibernates", 3 => "shuts down", _ => $"#{v}",
        };

        private static string Idle(uint seconds) => seconds == 0 ? "never" : $"after {seconds / 60} min";
    }

    private static void SetPower(string sub, string setting, uint ac, uint dc)
    {
        PowerCfg("/setacvalueindex", "SCHEME_CURRENT", sub, setting, ac.ToString());
        PowerCfg("/setdcvalueindex", "SCHEME_CURRENT", sub, setting, dc.ToString());
    }

    private static string PowerCfg(params string[] args)
    {
        var info = new ProcessStartInfo("powercfg.exe") { UseShellExecute = false, RedirectStandardOutput = true, CreateNoWindow = true };
        foreach (var a in args)
            info.ArgumentList.Add(a);
        using var p = Process.Start(info)!;
        var output = p.StandardOutput.ReadToEnd();
        p.WaitForExit();
        if (p.ExitCode != 0)
            throw new InvalidOperationException($"powercfg {args[0]} failed.");
        return output;
    }

    private string? Folder(string target) =>
        CommandParser.ResolveFolder(target, settings.Folders, FrontMostExplorerFolder, Directory.Exists);

    private static void Start(string file, params string[] args)
    {
        var info = new ProcessStartInfo(file) { UseShellExecute = false };
        foreach (var a in args)
            info.ArgumentList.Add(a);
        Process.Start(info);
    }

    private static void Shell(string target) => Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });

    // The folder shown in the File Explorer window nearest the front, or null when none is open.
    // Explorer windows come from Shell.Application; z-order decides which one is "this folder".
    public static string? FrontMostExplorerFolder()
    {
        var type = Type.GetTypeFromProgID("Shell.Application");
        if (type == null)
            return null;

        dynamic shell = Activator.CreateInstance(type)!;
        var byWindow = new Dictionary<IntPtr, string>();
        try
        {
            foreach (dynamic w in shell.Windows())
            {
                try
                {
                    string path = w.Document.Folder.Self.Path;
                    if (Directory.Exists(path))   // skips "This PC", Recycle Bin and other virtual folders
                        byWindow[new IntPtr(Convert.ToInt64(w.HWND))] = path;
                }
                catch (Exception)
                {
                    // not a folder window
                }
            }
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }

        foreach (var hWnd in Native.WindowsFrontToBack())
            if (byWindow.TryGetValue(hWnd, out var path))
                return path;
        return null;
    }
}
