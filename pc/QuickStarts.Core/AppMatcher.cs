namespace QuickStarts.Core;

/// <summary>Decides whether an open window belongs to an app from the Applications folder.</summary>
public static class AppMatcher
{
    public const string CustomPrefix = "custom:";

    /// <summary>Programs that draw their windows from a helper process: the app's program, then the helper.</summary>
    private static readonly (string Program, string Helper)[] Helpers = [("steam.exe", "steamwebhelper.exe")];

    /// <summary>A known helper, run from inside the app's own folder. Matched by name, so what the app starts for you (a game) does not count.</summary>
    private static bool IsHelper(string target, string exePath) => Helpers.Any(h =>
        Same(Path.GetFileName(target), h.Program) && Same(Path.GetFileName(exePath), h.Helper) &&
        Path.GetDirectoryName(target) is { Length: > 0 } folder && exePath.StartsWith(folder + @"\", StringComparison.OrdinalIgnoreCase));

    /// <param name="parsingName">The app's entry in the Applications folder; for Store apps its application id.</param>
    /// <param name="target">The program its shortcut points to, or empty.</param>
    /// <param name="windowId">The application id the window declares, or empty.</param>
    /// <param name="processId">The application id of the window's process, or empty.</param>
    /// <param name="exePath">The window's program, or empty.</param>
    /// <param name="processName">A program name the user set for apps that start through a launcher, or empty.</param>
    public static bool Matches(string parsingName, string target, string windowId, string processId, string exePath, string processName = "")
    {
        if (processName.Length > 0 && Same(Path.GetFileNameWithoutExtension(exePath), Path.GetFileNameWithoutExtension(processName))) return true;
        if (IsHelper(target, exePath)) return true;
        // An entry the user added is known only by its program.
        if (parsingName.StartsWith(CustomPrefix, StringComparison.Ordinal)) return exePath.Length > 0 && (Same(exePath, target) || IsVersioned(parsingName, target, exePath));
        // A window that says which app it is, is believed: one program can host several apps (browser web apps).
        if (windowId.Length > 0) return Same(windowId, parsingName);
        if (processId.Length > 0) return Same(processId, parsingName);
        if (exePath.Length == 0) return false;
        // Folder windows carry no id, and the File Explorer entry names no program.
        if (Same(parsingName, "Microsoft.Windows.Explorer")) return exePath.EndsWith(@"\explorer.exe", StringComparison.OrdinalIgnoreCase);
        return Same(exePath, target) || Same(exePath, parsingName) || IsVersioned(parsingName, target, exePath);
    }

    /// <summary>
    /// Self-updating installs (Discord, Slack and others) keep each version in <c>app-1.2.3</c> under the folder their
    /// shortcut points to, and run from there.
    /// </summary>
    private static bool IsVersioned(string parsingName, string target, string exePath)
    {
        var version = Path.GetDirectoryName(exePath);
        var name = Path.GetFileName(version);
        if (name is not { Length: > 4 } || !name.StartsWith("app-", StringComparison.OrdinalIgnoreCase) || !char.IsAsciiDigit(name[4])) return false;
        if (Path.GetDirectoryName(target) is not { Length: > 0 } root || !Same(Path.GetDirectoryName(version)!, root)) return false;
        if (Same(Path.GetFileName(exePath), Path.GetFileName(target))) return true;
        // A shortcut to the updater names the program only in the app's id.
        return Same(Path.GetFileName(target), "Update.exe") && parsingName.StartsWith("com.squirrel.", StringComparison.OrdinalIgnoreCase)
            && parsingName.EndsWith("." + Path.GetFileNameWithoutExtension(exePath), StringComparison.OrdinalIgnoreCase);
    }

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}
