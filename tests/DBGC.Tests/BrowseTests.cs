using DBGC.Core;
using DBGC.Desktop;

namespace DBGC.Tests;

public sealed class BrowseTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("DBGC07-test-");
    private string Library => Path.Combine(temp.FullName, "Games");
    private string Sample(string title)
    {
        var root = temp.CreateSubdirectory(title).FullName;
        File.WriteAllText(Path.Combine(root, "PLAY.BAT"), "@echo off");
        return root;
    }

    [Fact]
    public void MetadataSurvivesRescanAndFiltersCombine()
    {
        var root = Sample("Sea");
        using (var db = new GameLibrary(Library)) db.Add(root, "PLAY.BAT");
        using (var vm = new LibraryViewModel(Library))
        {
            vm.Year = "1994";
            vm.Publisher = "工作室";
            vm.Category = "冒险";
            vm.Tags = "航海，策略";
            vm.Aliases = "ocean";
            vm.SaveCommand.Execute(null);
            Assert.False(vm.Dirty);
        }
        var second = Path.Combine(temp.FullName, "Second");
        using (var db = new GameLibrary(second)) Assert.Empty(db.Import(GameScanner.Scan(root, true)));
        using var reopened = new LibraryViewModel(second);
        Assert.Equal("1994", reopened.Year);
        reopened.ActiveTag = "策略";
        reopened.Genre = "冒险";
        foreach (var query in new[] { "1994", "工作室", "OCEAN" })
        {
            reopened.Query = query;
            Assert.Single(reopened.Items);
        }
        reopened.OnlyStars = true;
        Assert.True(reopened.Empty);
        Assert.False(reopened.NoGames);
        reopened.FilterCommand.Execute("all");
        Assert.Single(reopened.Items);
    }

    [Fact]
    public void InvalidYearKeepsDraftAndExistingArchive()
    {
        var root = Sample("Sea");
        using (var db = new GameLibrary(Library)) db.Add(root, "PLAY.BAT");
        using var vm = new LibraryViewModel(Library);
        vm.Year = "bad";
        vm.SaveCommand.Execute(null);
        Assert.Contains("年份", vm.Message);
        Assert.True(vm.Dirty);
        Assert.Null(GameFiles.Read(root).Year);
    }

    [Fact]
    public void RecentSortingAndWallSelectionUseStableIds()
    {
        using var db = new GameLibrary(Library);
        var a = db.Add(Sample("A"), "PLAY.BAT");
        var b = db.Add(Sample("B"), "PLAY.BAT");
        db.Add(Sample("C"), "PLAY.BAT");
        db.Record(a, DateTimeOffset.UtcNow.AddDays(-2), 0);
        db.Record(a, DateTimeOffset.UtcNow.AddDays(-1), 0);
        db.Record(b, DateTimeOffset.UtcNow, 0);
        using var vm = new LibraryViewModel(Library);
        vm.FilterCommand.Execute("recent");
        Assert.Equal(new[] { b, a }, vm.Items.Select(i => i.Id));
        vm.Selected = vm.Items[0];
        vm.SortIndex = 3;
        Assert.Equal(a, vm.Items[0].Id);
        vm.ResizeWall(180);
        Assert.Equal(2, vm.Rows.Length);
        vm.ResizeWall(700);
        Assert.Equal(b, Assert.Single(Assert.Single(vm.Rows), c => c.Current).Game.Id);
    }

    [Fact]
    public async Task LocalMediaDoesNotOverwriteOrEscape()
    {
        var root = Sample("Sea");
        using var db = new GameLibrary(Library);
        db.Add(root, "PLAY.BAT");
        var source = Path.Combine(temp.FullName, "guide.txt");
        await File.WriteAllTextAsync(source, "original");
        var path = await GameMedia.ImportAsync(root, source, true);
        await File.WriteAllTextAsync(source, "revision");
        Assert.NotEqual(path, await GameMedia.ImportAsync(root, source, true));
        Assert.Equal("original", await File.ReadAllTextAsync(path));
        Assert.Equal(2, GameMedia.List(root, true).Length);
        Assert.Empty(GameMedia.List(root, false));
        Assert.Throws<InvalidDataException>(() => GameMedia.Resolve(root, "../guide.txt", true));
        await Assert.ThrowsAsync<InvalidDataException>(() => GameMedia.ImportAsync(root, source, false));
        await Assert.ThrowsAsync<InvalidDataException>(() => GameMedia.ImportAsync(root, "PLAY.BAT", true));
        var shot = Path.Combine(temp.FullName, "sample.png");
        await File.WriteAllBytesAsync(shot, [137, 80, 78, 71]);
        Assert.EndsWith("Sea-001.png", await GameMedia.ImportAsync(root, shot, false));
        Assert.Single(GameMedia.List(root, false));
    }

    [Fact]
    public void CancelStopsTraversalBeforeConfirmation()
    {
        var root = Sample("Sea");
        using var source = new CancellationTokenSource();
        source.Cancel();
        Assert.Throws<OperationCanceledException>(() => GameScanner.Scan(root, true, source.Token));
        Assert.False(Directory.Exists(Path.Combine(root, ".dbgc")));
    }

    [Fact]
    public async Task UpdateFindsRenamedGameById()
    {
        var root = Sample("Games/Sea");
        using (var db = new GameLibrary(Library)) db.Add(root, "PLAY.BAT");
        var newPath = root + "-moved";
        Directory.Move(root, newPath);
        using var vm = new LibraryViewModel(Library);
        Assert.Contains("更新游戏库", vm.Problem);
        Assert.False(vm.Editable);
        await vm.UpdateLibrary();
        Assert.True(vm.Editable);
        Assert.Empty(vm.Problem);
    }

    public void Dispose() => temp.Delete(true);
}
