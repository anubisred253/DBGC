using DBGC.Core;
using DBGC.Desktop;

namespace DBGC.Tests;

public sealed class PortableUiTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("DBGC-Portable-");
    public void Dispose() => temp.Delete(true);

    [Fact]
    public void ProgramOwnsLibraryAndWritableFolders()
    {
        Assert.Equal(Path.Combine(PortablePaths.Root, "Games"), PortablePaths.Games);
        Assert.Equal(Path.Combine(PortablePaths.Root, "Data", "Cache"), PortablePaths.Cache);
        Assert.Equal(temp.FullName, PortablePaths.GetRoot(temp.FullName));
        Assert.Equal(temp.FullName, PortablePaths.GetRoot(Path.Combine(temp.FullName, "DBGC.app", "Contents", "MacOS")));
    }

    [Fact]
    public async Task ImagesReplaceAndDeleteOnlyTheirImportedCopies()
    {
        var root = temp.CreateSubdirectory("sea2").FullName;
        File.WriteAllText(Path.Combine(root, "PLAY.BAT"), "ver");
        var source = Path.Combine(temp.FullName, "sample.png");
        File.WriteAllText(source, "source bytes");
        using var db = new GameLibrary(temp.CreateSubdirectory("Games").FullName);
        var id = db.Add(root, "PLAY.BAT");
        db.SetPoster(db.Load(id), source);
        var first = GameFiles.PosterPath(root, db.Load(id).Profile)!;
        Assert.True(File.Exists(first));
        db.SetPoster(db.Load(id), source);
        Assert.False(File.Exists(first));
        var next = GameFiles.PosterPath(root, db.Load(id).Profile)!;
        db.SetPoster(db.Load(id), null);
        Assert.Null(db.Load(id).Profile.Poster);
        Assert.False(File.Exists(next));
        var oldShot = await GameMedia.ImportAsync(root, source, false);
        var shot = await GameMedia.ImportAsync(root, source, false);
        Assert.False(File.Exists(oldShot));
        Assert.Equal(shot, Assert.Single(GameMedia.List(root, false)));
        await Assert.ThrowsAsync<InvalidDataException>(() => GameMedia.ImportAsync(root, "bad.exe", false));
        Assert.True(File.Exists(shot));
        File.Delete(GameMedia.Resolve(root, Path.GetFileName(shot), false));
        Assert.Empty(GameMedia.List(root, false));
        Assert.Equal("source bytes", File.ReadAllText(source));
    }

    [Fact]
    public void WallOnlyRegroupsWhenGeometryChanges()
    {
        var root = temp.CreateSubdirectory("sample").FullName;
        File.WriteAllText(Path.Combine(root, "PLAY.BAT"), "ver");
        var path = temp.CreateSubdirectory("Games").FullName;
        using (var db = new GameLibrary(path)) db.Add(root, "PLAY.BAT");
        using var vm = new LibraryViewModel(path);
        vm.ResizeWall(720);
        var rows = vm.Rows;
        vm.CoverSize = 170;
        Assert.Same(rows, vm.Rows);
        vm.CoverSize = 210;
        Assert.NotSame(rows, vm.Rows);
        var card = vm.Rows.Single().Single();
        Assert.True(card.Current);
        Assert.Equal(3d / 4, (card.Width - 18) / (card.Height - 10), 5);
    }
}
