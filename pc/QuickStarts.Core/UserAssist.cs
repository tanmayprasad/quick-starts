using System.Text;

namespace QuickStarts.Core;

/// <summary>
/// Windows keeps when each program or shortcut was last run, per user, in the UserAssist registry key. Names are ROT13, with
/// a known-folder GUID standing in for the start of a path; the data holds the last run time (a FILETIME at byte 60).
/// This reads it, so "recently used" also knows what was opened on the PC itself.
/// </summary>
public static class UserAssist
{
    // The two lists: programs (.exe and app ids) and shortcuts (.lnk).
    private static readonly string[] Lists = ["{CEBFF5CD-ACE2-4F4F-9178-9926F41749EA}", "{F4E57C4B-2036-45F0-A9AB-443BCFE33D9F}"];
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist";

    public static string Rot13(string text)
    {
        var chars = text.ToCharArray();
        for (var i = 0; i < chars.Length; i++)
        {
            var c = chars[i];
            if (c is >= 'a' and <= 'z') chars[i] = (char)('a' + (c - 'a' + 13) % 26);
            else if (c is >= 'A' and <= 'Z') chars[i] = (char)('A' + (c - 'A' + 13) % 26);
        }
        return new string(chars);
    }

    private static readonly Dictionary<string, Func<string?>> KnownFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        ["{6D809377-6AF0-444B-8957-A3773F02200E}"] = () => Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetEnvironmentVariable("ProgramFiles"),
        ["{905E63B6-C1BF-494E-B29C-65B732D3D21A}"] = () => Environment.GetEnvironmentVariable("ProgramFiles"),
        ["{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}"] = () => Environment.GetEnvironmentVariable("ProgramFiles(x86)"),
        ["{F38BF404-1D43-42F2-9305-67DE0B28FC23}"] = () => Environment.GetEnvironmentVariable("SystemRoot"),
        ["{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}"] = () => Environment.GetFolderPath(Environment.SpecialFolder.System),
        ["{F1B32785-6FBA-4FCF-9D55-7B8E7F157091}"] = () => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        ["{3EB685DB-65F9-4CF6-A03A-E3EF65729F3D}"] = () => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        ["{A77F5D77-2E2B-44C3-A6A2-ABA601054A51}"] = () => Environment.GetFolderPath(Environment.SpecialFolder.Programs),
        ["{0139D44E-6AFE-49F2-8690-3DAFCAE6FFB8}"] = () => Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
        ["{B4BFCC3A-DB2C-424C-B029-7FE99A87C641}"] = () => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
    };

    /// <summary>The decoded name with a leading known-folder GUID turned into its folder; anything else is returned as it is.</summary>
    public static string ExpandPath(string decoded)
    {
        if (decoded.Length > 38 && decoded[0] == '{' && decoded[37] == '}' && decoded[38] is '\\' or '/' && KnownFolders.TryGetValue(decoded[..38], out var folder) && folder?.Invoke() is { Length: > 0 } root)
            return Path.Combine(root, decoded[39..]);
        return decoded;
    }

    /// <summary>One value: the name as stored (ROT13) and its data. Null when there is no usable time.</summary>
    public static (string Key, long Unix)? Parse(string storedName, byte[] data)
    {
        if (data.Length < 68) return null;
        var filetime = BitConverter.ToInt64(data, 60);
        if (filetime <= 0) return null;
        var unix = filetime / 10_000_000 - 11_644_473_600;
        if (unix <= 0) return null;
        return (ExpandPath(Rot13(storedName)), unix);
    }

    /// <summary>Everything Windows remembers, keyed by lower-case path or app id; the newest time wins.</summary>
    public static Dictionary<string, long> Read()
    {
        var result = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(KeyPath);
            if (root == null) return result;
            foreach (var list in Lists)
            {
                using var count = root.OpenSubKey(list + @"\Count");
                if (count == null) continue;
                foreach (var name in count.GetValueNames())
                    if (count.GetValue(name) is byte[] data && Parse(name, data) is var (key, unix))
                        result[key] = Math.Max(result.GetValueOrDefault(key), unix);
            }
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { }
        return result;
    }

    /// <summary>The newest time any of the app's names, program path or shortcut matches; 0 when Windows has no record.</summary>
    public static long ForApp(IReadOnlyDictionary<string, long> known, string name, string parsingName, string target)
    {
        long best = 0;
        void Try(string key) { if (key.Length > 0 && known.TryGetValue(key, out var t) && t > best) best = t; }
        Try(parsingName);
        Try(target);
        // A shortcut in the Start menu is remembered by its own file name.
        foreach (var e in known)
            if (e.Key.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && Path.GetFileNameWithoutExtension(e.Key).Equals(name, StringComparison.OrdinalIgnoreCase) && e.Value > best) best = e.Value;
        return best;
    }
}
