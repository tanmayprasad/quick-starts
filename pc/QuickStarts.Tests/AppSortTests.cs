using QuickStarts.Core;
using Xunit;

namespace QuickStarts.Tests;

public sealed class AppSortTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("qs-sort").FullName;
    public void Dispose() => Directory.Delete(_dir, true);

    private static readonly (string Name, string Source, long Created)[] Apps =
    [
        ("Chrome", "Desktop app", 300), ("discord", "Desktop app", 500), ("Calculator", "Store app", 0), ("Notes", "Added by you", 500),
    ];

    private static string[] Sorted(SortKey key, bool desc) =>
        [.. AppSort.Order(Apps, key, desc, a => a.Name, a => a.Source, a => a.Created).Select(a => a.Name)];

    [Fact]
    public void The_default_is_newest_first()
    {
        Assert.Equal((SortKey.Added, true), AppSort.Default);
        Assert.Equal(["discord", "Notes", "Chrome", "Calculator"], Sorted(SortKey.Added, true));
    }

    [Fact]
    public void Oldest_first_still_puts_apps_with_no_date_last()
    {
        Assert.Equal(["Chrome", "discord", "Notes", "Calculator"], Sorted(SortKey.Added, false));
    }

    [Fact]
    public void Name_sorts_without_caring_about_case()
    {
        Assert.Equal(["Calculator", "Chrome", "discord", "Notes"], Sorted(SortKey.Name, false));
        Assert.Equal(["Notes", "discord", "Chrome", "Calculator"], Sorted(SortKey.Name, true));
    }

    [Fact]
    public void Source_ties_are_broken_by_name()
    {
        Assert.Equal(["Notes", "Chrome", "discord", "Calculator"], Sorted(SortKey.Source, false));
    }

    [Fact]
    public void The_choice_is_remembered_and_a_damaged_file_means_the_default()
    {
        Assert.Equal(AppSort.Default, AppSort.Load(_dir));
        AppSort.Save(_dir, SortKey.Name, false);
        Assert.Equal((SortKey.Name, false), AppSort.Load(_dir));
        File.WriteAllText(Path.Combine(_dir, AppSort.FileName), "nonsense");
        Assert.Equal(AppSort.Default, AppSort.Load(_dir));
    }
}
