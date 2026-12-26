using QuickStarts.Core;
using Xunit;

namespace QuickStarts.Tests;

public sealed class CategoryTests
{
    [Theory]
    [InlineData("Google Chrome", "C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe", "browsers")]
    [InlineData("Microsoft Edge", "C:\\Program Files (x86)\\Microsoft\\Edge\\Application\\msedge.exe", "browsers")]
    [InlineData("Discord", "C:\\Users\\a\\AppData\\Local\\Discord\\Update.exe", "chat")]
    [InlineData("Spotify", "C:\\Users\\a\\AppData\\Roaming\\Spotify\\Spotify.exe", "media")]
    [InlineData("Visual Studio Code", "C:\\Users\\a\\AppData\\Local\\Programs\\Microsoft VS Code\\Code.exe", "dev")]
    [InlineData("Word", "C:\\Program Files\\Microsoft Office\\root\\Office16\\WINWORD.EXE", "office")]
    [InlineData("Calculator", "", "tools")]
    [InlineData("Steam", "C:\\Program Files (x86)\\Steam\\steam.exe", "games")]
    [InlineData("Some Shooter", "D:\\SteamLibrary\\steamapps\\common\\Shooter\\shooter.exe", "games")]
    [InlineData("Some Shooter", "steam://rungameid/12345", "games")]
    [InlineData("Quiet Utility", "C:\\Tools\\quiet.exe", "other")]
    public void Common_apps_are_recognised(string name, string target, string expected) =>
        Assert.Equal(expected, AppCategories.Classify(name, target));

    [Fact]
    public void A_short_word_does_not_match_inside_a_longer_one()
    {
        // "arc" is a browser, but not part of "Search"; "word" is Office, but not part of "Crossword".
        Assert.Equal("other", AppCategories.Classify("Search Helper", "C:\\x\\helper.exe"));
        Assert.Equal("other", AppCategories.Classify("Crossword Maker", "C:\\x\\maker.exe"));
    }

    [Fact]
    public void Every_answer_is_one_the_phone_knows()
    {
        foreach (var name in new[] { "", "x", "Chrome", "Game Bar", "Notepad" })
            Assert.Contains(AppCategories.Classify(name, ""), AppCategories.All.Select(c => c.Id));
    }

    [Fact]
    public void The_users_choice_beats_the_guess_and_a_bad_choice_is_ignored()
    {
        var user = new Customizations([], [], [], Category: new() { ["a1"] = "media", ["a2"] = "nonsense" });
        Assert.Equal("media", CategoryRules.For(user, "a1", "Steam", "steam.exe", ""));
        // An unknown id falls back to the guess.
        Assert.Equal("games", CategoryRules.For(user, "a2", "Steam", "steam.exe", ""));
        Assert.Equal("games", CategoryRules.For(user, "a3", "Steam", "steam.exe", ""));
    }

    [Fact]
    public void A_choice_is_saved_and_an_old_file_without_one_still_loads()
    {
        var dir = Directory.CreateTempSubdirectory("qs-cat").FullName;
        try
        {
            new Customizations([], [], [], Category: new() { ["a1"] = "tools" }).Save(dir);
            Assert.Equal("tools", Customizations.Load(dir).Category!["a1"]);

            File.WriteAllText(Path.Combine(dir, Customizations.FileName), "{\"hidden\":[],\"custom\":[],\"processNames\":{}}");
            Assert.Null(Customizations.Load(dir).Category);
        }
        finally { Directory.Delete(dir, true); }
    }
}

public sealed class StartMenuTests
{
    [Theory]
    [InlineData("Some Tool", "C:\\x\\t.exe", "Steam", "games")]
    [InlineData("Character Map", "", "Windows Tools", "tools")]
    [InlineData("Python 3.12", "C:\\p\\python.exe", "Python 3.12", "dev")]
    [InlineData("Quiet Utility", "C:\\Tools\\quiet.exe", "Quiet Co", "other")]
    [InlineData("Zoom Workplace", "C:\\z\\zoom.exe", "", "chat")]
    public void The_start_menu_folder_helps_when_the_name_does_not(string name, string target, string folder, string expected) =>
        Assert.Equal(expected, AppCategories.Classify(name, target, "", folder));

    [Fact]
    public void The_name_still_wins_over_the_folder()
    {
        Assert.Equal("browsers", AppCategories.Classify("Google Chrome", "C:\\c\\chrome.exe", "", "Steam"));
    }

    private const string Layout = """
        {"pinnedList":[
          {"desktopAppLink":"%ALLUSERSPROFILE%\\Microsoft\\Windows\\Start Menu\\Programs\\Google Chrome.lnk"},
          {"packagedAppId":"Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"},
          {"desktopAppLink":"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\Steam\\Steam.lnk"},
          {"desktopAppLink":"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\Gone.lnk"},
          {"desktopAppLink":"%APPDATA%\\Microsoft\\Windows\\Start Menu\\Programs\\Steam\\Steam.lnk"}
        ]}
        """;

    [Fact]
    public void Start_pins_are_read_in_order_and_matched_to_scanned_apps_without_repeats()
    {
        var pins = StartPins.Parse(Layout);
        Assert.Equal(5, pins.Count);
        Assert.DoesNotContain("%", pins[0].ShortcutPath);

        var apps = new List<ScanEntry>
        {
            new("s1", "Steam", "desktop", "", "S", "C:\\steam.exe"),
            new("c1", "Calculator", "store", "", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", ""),
            new("g1", "Google Chrome", "desktop", "", "G", "C:\\chrome.exe"),
            new("x1", "Steam", "custom", "", "custom:x1", "C:\\mine.exe"),
        };
        Assert.Equal(["g1", "c1", "s1"], StartPins.Match(pins, apps));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"pinnedList\":3}")]
    public void A_missing_or_odd_layout_gives_no_pins(string json) => Assert.Empty(StartPins.Parse(json));
}
