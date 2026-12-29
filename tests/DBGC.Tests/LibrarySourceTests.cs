using DBGC.Core;
using DBGC.Desktop;

namespace DBGC.Tests;

public sealed class LibrarySourceTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("DBGC-Sources-");
    private string Db => Path.Combine(temp.FullName, "Data");
    private string Games => Path.Combine(temp.FullName, "Games");
    private string Other => Path.Combine(temp.FullName, "Other");
    public void Dispose() => temp.Delete(true);

    private static string Game(string source, string name)
    {
        var path = Directory.CreateDirectory(Path.Combine(source, name)).FullName;
        File.WriteAllText(Path.Combine(path, "PLAY.BAT"), "ver");
        return path;
    }

    [Fact]
    public void BrokenArchiveDoesNotBlockSiblingDiscovery()
    {
        var broken = Game(Games, "broken");
        Directory.CreateDirectory(Path.Combine(broken, ".dbgc"));
        var archive = Path.Combine(broken, ".dbgc", "game.json");
        File.WriteAllText(archive, "{");
        var healthy = Game(Games, "healthy");
        using var db = new GameLibrary(Db, true);
        Assert.NotEmpty(db.UpdateIndex().Issues);
        Assert.Equal(healthy, Assert.Single(db.Items()).Root);
        Assert.Equal("{", File.ReadAllText(archive));
    }

    [Fact]
    public void MultipleSourcesArePersistentAndPortable()
    {
        var a = Game(Games, "alpha");
        var b = Game(Other, "beta");
        File.WriteAllText(Path.Combine(Games, "STRAY.EXE"), "ignored");
        using (var db = new GameLibrary(Db, portable: true))
        {
            Assert.Equal(Games, Assert.Single(db.Sources()));
            db.AddSource(Other);
            Assert.Throws<IOException>(() => db.AddSource(Other));
            Assert.Throws<IOException>(() => db.AddSource(b));
            Assert.Throws<IOException>(() => db.AddSource(temp.FullName));
            Assert.Equal(2, db.UpdateIndex().Added);
            Assert.Equal(0, db.UpdateIndex().Added);
            Assert.Equal(2, db.Items().Count);
            Assert.False(File.Exists(Path.Combine(Games, ".dbgc", "game.json")));
        }
        var moved = temp.CreateSubdirectory("Portable").FullName;
        foreach (var name in new[] { "Data", "Games", "Other" })
            Directory.Move(Path.Combine(temp.FullName, name), Path.Combine(moved, name));
        using var next = new GameLibrary(Path.Combine(moved, "Data"), portable: true);
        Assert.All(next.Sources(), source => Assert.StartsWith(moved, source));
        Assert.Equal(2, next.Items().Count);
        Assert.All(next.Items(), item => Assert.True(File.Exists(Path.Combine(next.Load(item.Id).Root, "PLAY.BAT"))));
    }

    [Fact]
    public void MovesOfflineDeletionAndRebuildKeepPrivateState()
    {
        var a = Game(Games, "alpha");
        var b = Game(Other, "beta");
        using var db = new GameLibrary(Db, true);
        db.AddSource(Other);
        db.UpdateIndex();
        var id = GameFiles.Read(a).Id;
        db.Favorite(id, true);
        db.Record(id, DateTimeOffset.UtcNow, 0);
        db.ApplySettings(ParameterSchema.Load(), [new(db.Load(id), [], "fast")]);
        var target = Path.Combine(Other, "moved");
        Directory.Move(a, target);
        Assert.Equal(1, db.UpdateIndex().Moved);
        Assert.Equal(target, db.Load(id).Root);
        Directory.Move(Other, Other + "-offline");
        Assert.NotEmpty(db.UpdateIndex().Issues);
        Assert.NotEmpty(db.UpdateIndex(true).Issues);
        Assert.Equal(2, db.Items().Count);
        Directory.Move(Other + "-offline", Other);
        Directory.Delete(b, true);
        Assert.Equal(1, db.UpdateIndex().Removed);
        db.RemoveSource(Other);
        Assert.Empty(db.Items());
        Assert.Equal(id, GameFiles.Read(target).Id);
        db.AddSource(Other);
        db.UpdateIndex(true);
        var item = Assert.Single(db.Items());
        Assert.True(item.Favorite);
        Assert.Equal(1, item.Plays);
        Assert.Equal("fast", db.Binding(item.Id));
    }

    [Fact]
    public void RestoreReplacesActiveIndexAndCreatesRecoveryCopy()
    {
        Game(Other, "beta");
        using var db = new GameLibrary(Db, true);
        db.AddSource(Other);
        db.RemoveSource(Games);
        db.UpdateIndex();
        var id = db.Items().Single().Id;
        db.Favorite(id, true);
        var backup = db.Backup(temp.FullName);
        db.RemoveSource(Other);
        var undo = db.RestoreActive(backup);
        Assert.Equal(Other, Assert.Single(db.Sources()));
        Assert.True(Assert.Single(db.Items()).Favorite);
        Assert.True(File.Exists(undo));
        db.RestoreActive(undo);
        Assert.Empty(db.Items());
        Assert.Empty(db.Sources());
    }

    [Fact]
    public async Task SingleEntryIsAutomaticAndAmbiguousEntryNeedsChoice()
    {
        var alpha = Game(Games, "alpha");
        var beta = Game(Other, "beta");
        File.WriteAllText(Path.Combine(beta, "SETUP.EXE"), "");
        using var vm = new LibraryViewModel(Games);
        vm.AddSource(Other);
        await vm.UpdateLibrary();
        Assert.Equal(alpha, Assert.Single(vm.Items).Root);
        Assert.DoesNotContain("PLAY.BAT", vm.Summary);
        Assert.True(vm.Choosing);
        Assert.Equal(beta, vm.Candidate!.Root);
        Assert.False(Directory.Exists(Path.Combine(beta, ".dbgc")));
        vm.Choice = "PLAY.BAT";
        vm.ConfirmCommand.Execute(null);
        Assert.False(vm.Choosing);
        Assert.Equal(2, vm.Items.Count);
        await vm.UpdateLibrary();
        Assert.False(vm.Choosing);
        Assert.Equal("PLAY.BAT", GameFiles.Read(beta).Entry);
    }

    [Fact]
    public void DuplicateIdNeverRebindsOrCreatesAnotherRecord()
    {
        var game = Game(Games, "alpha");
        using var db = new GameLibrary(Db, true);
        db.UpdateIndex();
        var copy = Game(Other, "copy");
        Directory.CreateDirectory(Path.Combine(copy, ".dbgc"));
        File.Copy(Path.Combine(game, ".dbgc", "game.json"), Path.Combine(copy, ".dbgc", "game.json"));
        db.AddSource(Other);
        Assert.NotEmpty(db.UpdateIndex().Issues);
        Assert.Equal(game, Assert.Single(db.Items()).Root);
        Assert.NotEmpty(db.UpdateIndex(true).Issues);
        Assert.Equal(game, Assert.Single(db.Items()).Root);
    }
}
