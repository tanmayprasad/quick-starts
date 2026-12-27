using System.Text;
using QuickStarts.Core;
using Xunit;

namespace QuickStarts.Tests;

public sealed class ActivityTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("qs-activity").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    // ---- Windows' own record of when programs were run ----

    private static byte[] Data(long unix)
    {
        var bytes = new byte[72];
        BitConverter.GetBytes((unix + 11_644_473_600) * 10_000_000).CopyTo(bytes, 60);
        return bytes;
    }

    [Fact]
    public void Names_are_ROT13_and_the_time_is_a_filetime()
    {
        Assert.Equal("Calculator", UserAssist.Rot13("Pnyphyngbe"));
        Assert.Equal("Pnyphyngbe", UserAssist.Rot13("Calculator"));
        var parsed = UserAssist.Parse(UserAssist.Rot13(@"C:\Tools\app.exe"), Data(1_700_000_000));
        Assert.Equal((@"C:\Tools\app.exe", 1_700_000_000L), parsed);
        Assert.Null(UserAssist.Parse("x", new byte[10]));            // too short
        Assert.Null(UserAssist.Parse("x", new byte[72]));            // never run: no time
    }

    [Fact]
    public void A_known_folder_guid_stands_for_the_start_of_a_path()
    {
        var expanded = UserAssist.ExpandPath(@"{F38BF404-1D43-42F2-9305-67DE0B28FC23}\notepad.exe");
        Assert.EndsWith(@"\notepad.exe", expanded);
        Assert.DoesNotContain("{", expanded);
        Assert.Equal(@"D:\x\y.exe", UserAssist.ExpandPath(@"D:\x\y.exe"));
        Assert.Equal(@"{00000000-0000-0000-0000-000000000000}\a", UserAssist.ExpandPath(@"{00000000-0000-0000-0000-000000000000}\a"));
    }

    [Fact]
    public void An_app_is_matched_by_app_id_program_or_start_menu_shortcut()
    {
        var known = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase)
        {
            ["Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"] = 300,
            [@"C:\Program Files\Atlas\atlas.exe"] = 200,
            [@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Spotify.lnk"] = 100,
        };
        Assert.Equal(300, UserAssist.ForApp(known, "Calculator", "microsoft.windowscalculator_8wekyb3d8bbwe!app", ""));
        Assert.Equal(200, UserAssist.ForApp(known, "Atlas", "x", @"c:\program files\atlas\atlas.exe"));
        Assert.Equal(100, UserAssist.ForApp(known, "Spotify", "x", @"C:\somewhere\else.exe"));
        Assert.Equal(0, UserAssist.ForApp(known, "Never used", "x", @"C:\no.exe"));
    }

    // ---- which running apps count as "in the tray" ----

    [Theory]
    [InlineData("desktop", @"C:\Program Files\Chat\chat.exe", true)]
    [InlineData("custom", @"D:\Tools\sync.exe", true)]
    [InlineData("store", @"C:\Program Files\WindowsApps\Pkg\app.exe", false)]      // Windows keeps Store apps suspended in the background
    [InlineData("desktop", @"C:\Windows\System32\ctfmon.exe", false)]              // Windows' own
    [InlineData("desktop", @"c:\windows\explorer.exe", false)]
    [InlineData("desktop", @"C:\Program Files\WindowsApps\X\x.exe", false)]
    [InlineData("desktop", "", false)]                                             // no program to look at
    public void Only_a_users_own_desktop_programs_count_as_in_the_tray(string kind, string exe, bool counts) =>
        Assert.Equal(counts, BackgroundRules.Counts(kind, exe, @"C:\Windows"));

    [Fact]
    public void A_folder_that_only_starts_with_the_windows_name_is_not_the_windows_folder() =>
        Assert.True(BackgroundRules.Counts("desktop", @"C:\WindowsTools\app.exe", @"C:\Windows"));

    [Fact]
    public void Graphical_programs_count_and_console_programs_do_not()
    {
        var system = Environment.GetFolderPath(Environment.SpecialFolder.System);
        Assert.True(BackgroundRules.IsGraphical(Path.Combine(system, "notepad.exe")) || BackgroundRules.IsGraphical(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe")));
        Assert.False(BackgroundRules.IsGraphical(Path.Combine(system, "cmd.exe")));
        Assert.False(BackgroundRules.IsGraphical(Path.Combine(_dir, "missing.exe")));
        var notPe = Path.Combine(_dir, "text.exe");
        File.WriteAllText(notPe, "just text, not a program");
        Assert.False(BackgroundRules.IsGraphical(notPe));
    }

    // ---- when an app was last seen in use ----

    [Fact]
    public void Use_is_kept_between_runs_and_never_goes_back_in_time()
    {
        var usage = new AppUsage(_dir);
        Assert.Equal(0, usage.Get("a"));
        usage.Touch("a", 1000);
        usage.Touch("a", 900);
        Assert.Equal(1000, usage.Get("a"));
        usage.Flush();
        Assert.Equal(1000, new AppUsage(_dir).Get("a"));
    }

    [Fact]
    public void Touching_does_not_write_the_file_every_time()
    {
        var usage = new AppUsage(_dir);
        var path = Path.Combine(_dir, AppUsage.FileName);
        usage.Touch("a", 1_000_000);   // the first use is written at once
        Assert.True(File.Exists(path));
        File.Delete(path);
        usage.Touch("b", 1_000_010);   // ten seconds later: kept in memory only
        Assert.False(File.Exists(path));
        usage.Touch("c", 1_000_100);   // over a minute later: written, with all of them
        var lines = File.ReadAllLines(path);
        Assert.Equal(3, lines.Length);
    }

    [Fact]
    public void A_damaged_usage_file_is_ignored()
    {
        File.WriteAllText(Path.Combine(_dir, AppUsage.FileName), "no tab here\nid\tnot a number\ngood\t42\n");
        var usage = new AppUsage(_dir);
        Assert.Equal(42, usage.Get("good"));
        Assert.Equal(0, usage.Get("id"));
    }

    [Fact]
    public void The_app_list_carries_added_last_used_and_tray_and_older_readers_can_ignore_them()
    {
        var info = new AppInfo("a", "A", "desktop", "h", Added: 11, LastUsed: 22, Background: true);
        var json = System.Text.Json.JsonSerializer.Serialize(new List<AppInfo> { info }, Json.Default.ListAppInfo);
        Assert.Contains("\"added\":11", json);
        Assert.Contains("\"lastUsed\":22", json);
        Assert.Contains("\"background\":true", json);
        var plain = System.Text.Json.JsonSerializer.Deserialize("""[{"id":"a","name":"A","kind":"desktop","iconHash":"h"}]""", Json.Default.ListAppInfo)!;
        Assert.Equal(0, plain[0].Added);
        Assert.False(plain[0].Background);
    }
}
