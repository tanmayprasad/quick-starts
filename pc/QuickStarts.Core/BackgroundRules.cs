namespace QuickStarts.Core;

/// <summary>
/// Which running apps count as "in the tray": programs that run without any window on the taskbar. Only apps from the drawer's
/// own list are asked about, so Windows services and tasks are not in question; this also keeps Store apps (which Windows leaves
/// suspended in the background) and anything that lives in the Windows folder out.
/// </summary>
public static class BackgroundRules
{
    /// <summary>True for a program built as a Windows (graphical) program; false for console programs such as python.exe or node.exe, which are scripts running, not apps in the tray. Unknown files are not counted.</summary>
    public static bool IsGraphical(string exePath)
    {
        try
        {
            using var stream = new FileStream(exePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var head = new byte[64];
            if (stream.Read(head, 0, 64) < 64 || head[0] != 'M' || head[1] != 'Z') return false;
            var pe = BitConverter.ToInt32(head, 0x3C);
            if (pe < 0 || pe > 4096) return false;
            var header = new byte[4 + 20 + 70];
            stream.Position = pe;
            if (stream.Read(header, 0, header.Length) < header.Length || header[0] != 'P' || header[1] != 'E') return false;
            var subsystem = BitConverter.ToUInt16(header, 4 + 20 + 68);
            return subsystem == 2;   // IMAGE_SUBSYSTEM_WINDOWS_GUI
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return false; }
    }

    public static bool Counts(string kind, string exePath, string windowsDir)
    {
        if (kind == "store" || exePath.Length == 0) return false;
        if (exePath.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase)) return false;
        return windowsDir.Length == 0 || !exePath.StartsWith(windowsDir.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
    }
}
