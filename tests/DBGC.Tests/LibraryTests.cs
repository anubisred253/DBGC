using System.Text.Json;
using System.Text.Json.Nodes;
using DBGC.Core;
using DBGC.Desktop;
using Microsoft.Data.Sqlite;

namespace DBGC.Tests;

public sealed class LibraryTests : IDisposable
{
    private readonly string temp = Directory.CreateTempSubdirectory("DBGC-02-").FullName;
    private string Library => Path.Combine(temp, "library");
    private string Sea => Path.Combine(temp, "games", "sea2");
    private string Json => Path.Combine(Sea, ".dbgc", "game.json");

    public LibraryTests()
    {
        Directory.CreateDirectory(Path.Combine(Sea, "BIN"));
        File.Copy(Path.Combine(AppContext.BaseDirectory, "PROBE.BAT"), Path.Combine(Sea, "BIN", "Play.bAt"));
        File.WriteAllText(Path.Combine(Sea, "MAIN.Exe"), "untouched");
        File.WriteAllText(Path.Combine(Sea, "SAVE.DAT"), "save");
    }

    [Fact]
    public async Task MissingEntryRequiresExplicitRepairAndDoesNotFallBack()
    {
        using (var db = new GameLibrary(Library)) db.Add(Sea, "MAIN.Exe");
        using var vm = new LibraryViewModel(Library);
        File.Move(Path.Combine(Sea, "MAIN.Exe"), Path.Combine(Sea, "MAIN.COM"));
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Contains("MAIN.Exe", vm.Message);
        Assert.False(vm.Busy);
        Assert.Null(vm.Launcher.LastLog);
        vm.Entry = "BIN/Play.bAt";
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.True(vm.Dirty);
        vm.SaveCommand.Execute(null);
        using var reopened = new LibraryViewModel(Library);
        Assert.Equal("BIN/Play.bAt", reopened.Entry);
        Assert.Equal(0, reopened.Selected!.Plays);
        Assert.Equal("save", File.ReadAllText(Path.Combine(Sea, "SAVE.DAT")));
    }

    [Fact]
    public async Task ExternalEntryChangeRequiresAnotherClick()
    {
        using var db = new GameLibrary(Library);
        var id = db.Add(Sea, "MAIN.Exe");
        using var vm = new LibraryViewModel(Library);
        db.Edit(db.Load(id), "sea", "", [], [], "BIN/Play.bAt");
        await vm.PlayCommand.ExecuteAsync(null);
        Assert.Contains("外部更改", vm.Message);
        Assert.Equal("BIN/Play.bAt", vm.Entry);
        Assert.Null(vm.Launcher.LastLog);
        Assert.False(vm.Busy);
        Assert.Equal(0, vm.Selected!.Plays);
    }

    private string CopyGame()
    {
        var copy = Path.Combine(temp, "copy", "sea2");
        foreach (var file in Directory.EnumerateFiles(Sea, "*", SearchOption.AllDirectories))
        {
            var target = Path.Combine(copy, Path.GetRelativePath(Sea, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        return copy;
    }

    public void Dispose() => Directory.Delete(temp, true);

    [Fact]
    public async Task ConfirmCancelSaveAndReopenThroughViewModel()
    {
        using (var vm = new LibraryViewModel(Library))
        {
            vm.AddSource(Path.GetDirectoryName(Sea)!);
            await vm.UpdateLibrary();
            Assert.True(vm.Choosing);
            vm.CancelCommand.Execute(null);
            Assert.False(File.Exists(Json));
            await vm.UpdateLibrary();
            Assert.Equal(Sea, vm.Candidate!.Root);
            vm.Choice = "BIN/Play.bAt";
            vm.ConfirmCommand.Execute(null);
            Assert.False(vm.Choosing);
            Assert.Equal("BIN/Play.bAt", vm.Entry);
            vm.GameTitle = "测试航海";
            vm.Aliases = "sea2，KOUKAI";
            Assert.True(vm.Dirty);
            vm.SaveCommand.Execute(null);
            Assert.False(vm.Dirty);
            vm.StarCommand.Execute(null);
            vm.Launcher.Emulator = Path.Combine(temp, "missing.exe");
            await vm.PlayCommand.ExecuteAsync(null);
            Assert.Contains("找不到模拟器", vm.Message);
            Assert.False(vm.Busy);
        }
        using var reopened = new LibraryViewModel(Library);
        reopened.Query = "koukai";
        reopened.OnlyStars = true;
        Assert.Equal("测试航海", Assert.Single(reopened.Items).Title);
        Assert.Equal(0, reopened.Selected!.Plays);
        Assert.NotNull(reopened.Selected);
    }

    [Fact]
    public void PreserveLegacyPosterAndAvoidOverwritingAssets()
    {
        using var lib = new GameLibrary(Library);
        var id = lib.Add(Sea, "MAIN.Exe");
        var node = JsonNode.Parse(File.ReadAllText(Json))!;
        node["poster"] = "poster.jpg";
        File.WriteAllText(Json, node.ToJsonString());
        var folder = Path.GetDirectoryName(Json)!;
        var old = Path.Combine(folder, "poster.jpg");
        var existing = Path.Combine(folder, "sea2-poster.jpg");
        File.WriteAllText(old, "original");
        File.WriteAllText(existing, "previous");
        lib.Edit(lib.Load(id), "中文名", "", [], [], "MAIN.Exe");
        Assert.Equal("poster.jpg", lib.Load(id).Profile.Poster);
        lib.Edit(lib.Load(id), "中文名", "", [], [], "MAIN.Exe", old);
        Assert.Equal("sea2-poster-2.jpg", lib.Load(id).Profile.Poster);
        Assert.Equal("previous", File.ReadAllText(existing));
        Assert.Equal("original", File.ReadAllText(old));
    }

    [Fact]
    public void ExternalChangePreventsStaleSaveAndOrphanPoster()
    {
        using var lib = new GameLibrary(Library);
        var id = lib.Add(Sea, "MAIN.Exe");
        var stale = lib.Load(id);
        var node = JsonNode.Parse(File.ReadAllText(Json))!;
        node["title"] = "外部修改";
        File.WriteAllText(Json, node.ToJsonString(), new System.Text.UTF8Encoding(true));
        var image = Path.Combine(temp, "poster.png");
        File.WriteAllText(image, "image");
        Assert.Throws<InvalidDataException>(() => lib.Edit(stale, "旧标题", "", [], [], "MAIN.Exe", image));
        Assert.Equal("外部修改", lib.Load(id).Profile.Title);
        Assert.Single(Directory.GetFileSystemEntries(Path.GetDirectoryName(Json)!));
    }

    [Fact]
    public void VersionZeroMigrationBacksUpAndNewerLibraryIsNotModified()
    {
        Directory.CreateDirectory(Library);
        using var db = new SqliteConnection($"Data Source={Library}/library.db;Pooling=False");
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "CREATE TABLE legacy(name TEXT)";
        cmd.ExecuteNonQuery();
        using (var lib = new GameLibrary(Library)) Assert.Empty(lib.Items());
        Assert.Single(Directory.GetFiles(Library, "*.bak"));
        cmd.CommandText = "PRAGMA user_version=99";
        cmd.ExecuteNonQuery();
        Assert.Throws<InvalidDataException>(() => new GameLibrary(Library));
        cmd.CommandText = "PRAGMA user_version";
        Assert.Equal(99L, cmd.ExecuteScalar());
    }

    [Fact]
    public void ScanIsReadOnlyAndConfirmationCreatesOnlyArchive()
    {
        using var lib = new GameLibrary(Library);
        var candidate = Assert.Single(GameScanner.Scan(Sea, true).Candidates);
        Assert.Equal(["BIN/Play.bAt", "MAIN.Exe"], candidate.Entries);
        Assert.False(Directory.Exists(Path.Combine(Sea, ".dbgc")));
        Assert.Empty(lib.Items());
        var id = lib.Add(Sea, candidate.Entries[0]);
        Assert.Equal(Json, Assert.Single(Directory.GetFileSystemEntries(Path.Combine(Sea, ".dbgc"))));
        Assert.Equal("untouched", File.ReadAllText(Path.Combine(Sea, "MAIN.Exe")));
        Assert.False(File.Exists(Path.Combine(Sea, "BIN", "RESULT.TXT")));
        var data = lib.Load(id).Profile;
        Assert.Null(data.Poster);
        Assert.Empty(data.Overrides);
        Assert.Equal("sea2", data.Title);
        Assert.DoesNotContain(temp, File.ReadAllText(Json));
        Assert.Throws<IOException>(() => lib.Add(Sea, "MAIN.Exe"));
        Assert.Empty(GameScanner.Scan(Sea, true).Candidates);
    }

    [Fact]
    public void RescanAndNewDatabaseRecoverPortableFieldsOnly()
    {
        Guid id;
        using (var lib = new GameLibrary(Library))
        {
            id = lib.Add(Sea, "BIN/Play.bAt");
            var node = JsonNode.Parse(File.ReadAllText(Json))!;
            node["overrides"] = JsonNode.Parse("""{"cpu.cpu_cycles":12000,"x":false,"y":0,"z":""}""");
            node["future"] = JsonNode.Parse("""{"flag":true}""");
            File.WriteAllText(Json, node.ToJsonString());
            var image = Path.Combine(temp, "source.png");
            File.WriteAllBytes(image, Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII="));
            lib.Edit(lib.Load(id), "大航海时代Ⅱ", "介绍", ["SEA2"], ["航海"], "BIN/Play.bAt", image);
            lib.Favorite(id, true);
            lib.Record(id, DateTimeOffset.UtcNow, 0);
        }
        using var reopened = new GameLibrary(Library);
        for (var i = 0; i < 2; i++) Assert.Empty(reopened.Import(GameScanner.Scan(Sea, false)));
        Assert.Equal(id, Assert.Single(reopened.Items("sea2")).Id);
        Assert.Equal("大航海时代Ⅱ", Assert.Single(reopened.Items("航海")).Title);
        var copy = CopyGame();
        using var other = new GameLibrary(Path.Combine(temp, "empty"));
        Assert.Empty(other.Import(GameScanner.Scan(copy, true)));
        var item = Assert.Single(other.Items());
        Assert.False(item.Favorite);
        Assert.Equal(0, item.Plays);
        var game = other.Load(id);
        Assert.Equal(copy, game.Root);
        Assert.Equal("介绍", game.Profile.Description);
        Assert.Equal("sea2-poster.png", game.Profile.Poster);
        Assert.True(File.Exists(GameFiles.PosterPath(copy, game.Profile)));
        Assert.Equal(Path.Combine(copy, "BIN", "Play.bAt"), GameFiles.EntryPath(copy, game.Profile.Entry));
        Assert.True(game.Profile.Extra!["future"].GetProperty("flag").GetBoolean());
        Assert.Equal(12000, game.Profile.Overrides["cpu.cpu_cycles"].GetInt32());
        Assert.False(game.Profile.Overrides["x"].GetBoolean());
        Assert.Equal(0, game.Profile.Overrides["y"].GetInt32());
        Assert.Equal("", game.Profile.Overrides["z"].GetString());
    }

    [Fact]
    public void ConflictsMovesAndReindexPreservePrivateData()
    {
        using var lib = new GameLibrary(Library);
        var id = lib.Add(Sea, "MAIN.Exe");
        lib.Favorite(id, true);
        lib.Record(id, DateTimeOffset.UtcNow, 0);
        var copy = CopyGame();
        Assert.NotEmpty(lib.Import(GameScanner.Scan(copy, true)));
        Assert.Equal(Sea, lib.Load(id).Root);
        var moved = Sea + "-renamed";
        Directory.Move(Sea, moved);
        Assert.NotEmpty(lib.Import(GameScanner.Scan(temp, false)));
        Assert.Equal(Sea, lib.Items().Single().Root);
        Assert.Empty(lib.Import(GameScanner.Scan(moved, true)));
        Assert.Equal(moved, lib.Load(id).Root);
        lib.Relocate(id, copy);
        Assert.Equal(copy, lib.Load(id).Root);
        lib.AddSource(copy);
        lib.RemoveSource(copy);
        Assert.Empty(lib.Items());
        Assert.Equal("save", File.ReadAllText(Path.Combine(copy, "SAVE.DAT")));
        Assert.True(File.Exists(Path.Combine(copy, "MAIN.Exe")));
        Assert.Equal(id, GameFiles.Read(copy).Id);
        Assert.Empty(lib.Import(GameScanner.Scan(copy, true)));
        var item = Assert.Single(lib.Items());
        Assert.True(item.Favorite);
        Assert.Equal(1, item.Plays);
    }

    [Fact]
    public void OfflineParentDoesNotRelink()
    {
        using var lib = new GameLibrary(Library);
        lib.Add(Sea, "MAIN.Exe");
        var copy = CopyGame();
        Directory.Move(Path.Combine(temp, "games"), Path.Combine(temp, "offline"));
        Assert.NotEmpty(lib.Import(GameScanner.Scan(copy, true)));
        Assert.Equal(Sea, Assert.Single(lib.Items()).Root);
    }

    [Fact]
    public void SameNamesMissingFilesAndRepair()
    {
        using var lib = new GameLibrary(Library);
        var copy = CopyGame();
        var id = lib.Add(Sea, "MAIN.Exe");
        var second = lib.Add(copy, "MAIN.Exe");
        Assert.NotEqual(id, second);
        Assert.Equal(2, lib.Items().Count);
        var node = JsonNode.Parse(File.ReadAllText(Json))!;
        node["poster"] = "missing.png";
        File.WriteAllText(Json, node.ToJsonString());
        File.Delete(Path.Combine(Sea, "MAIN.Exe"));
        var game = lib.Load(id);
        Assert.False(File.Exists(GameFiles.PosterPath(Sea, game.Profile)));
        Assert.Throws<FileNotFoundException>(() => LaunchPlan.Create(Environment.ProcessPath!, Sea, game.Profile.Entry, temp));
        lib.Edit(game, "修复", "", [], [], "BIN/Play.bAt");
        var plan = LaunchPlan.Create(Environment.ProcessPath!, Sea, lib.Load(id).Profile.Entry, temp);
        Assert.Contains("call Play.bAt", plan.Config);
        Assert.Equal("MAIN.Exe", lib.Load(second).Profile.Entry);
    }

    [Theory]
    [InlineData("entry", "../other.exe")]
    [InlineData("entry", "C:/OTHER.EXE")]
    [InlineData("poster", "../x.jpg")]
    [InlineData("schemaVersion", "2")]
    [InlineData("invalid", "")]
    public void InvalidArchiveIsPreserved(string field, string input)
    {
        using var lib = new GameLibrary(Library);
        var id = lib.Add(Sea, "MAIN.Exe");
        var original = lib.Load(id);
        var node = JsonNode.Parse(File.ReadAllText(Json))!;
        node[field] = field == "schemaVersion" ? JsonValue.Create(2) : JsonValue.Create(input);
        var text = field == "invalid" ? "{" : node.ToJsonString();
        File.WriteAllText(Json, text);
        var scan = GameScanner.Scan(Sea, true);
        Assert.NotEmpty(scan.Issues);
        Assert.Empty(scan.Candidates);
        Assert.ThrowsAny<Exception>(() => lib.Edit(original, "覆盖", "", [], [], "MAIN.Exe"));
        Assert.Equal(text, File.ReadAllText(Json));
    }

    [Fact]
    public void ReadOnlyArchiveCanBeIndexedButNotEdited()
    {
        using var lib = new GameLibrary(Library);
        var id = lib.Add(Sea, "MAIN.Exe");
        var original = File.ReadAllText(Json);
        File.SetAttributes(Json, FileAttributes.ReadOnly);
        try
        {
            Assert.Empty(lib.Import(GameScanner.Scan(Sea, false)));
            Assert.Throws<IOException>(() => lib.Edit(lib.Load(id), "覆盖", "", [], [], "MAIN.Exe"));
            Assert.Equal(original, File.ReadAllText(Json));
        }
        finally { File.SetAttributes(Json, FileAttributes.Normal); }
    }

    [Fact]
    public void IndexFailureRollsBackAndRescanRepairs()
    {
        using var lib = new GameLibrary(Library);
        var id = lib.Add(Sea, "MAIN.Exe");
        using var db = new SqliteConnection($"Data Source={Library}/library.db;Pooling=False");
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "CREATE TRIGGER stop AFTER UPDATE ON games BEGIN SELECT RAISE(ABORT,'test'); END";
        cmd.ExecuteNonQuery();
        var old = lib.Load(id);
        var failure = Assert.Throws<IOException>(() => lib.Edit(old, "新名字", "", [], [], "MAIN.Exe"));
        Assert.Contains("重新扫描", failure.Message);
        Assert.Equal("sea2", Assert.Single(lib.Items()).Title);
        Assert.Equal("新名字", GameFiles.Read(Sea).Title);
        Assert.Throws<InvalidDataException>(() => lib.Edit(old, "旧值", "", [], [], "MAIN.Exe"));
        cmd.CommandText = "DROP TRIGGER stop";
        cmd.ExecuteNonQuery();
        Assert.Empty(lib.Import(GameScanner.Scan(Sea, true)));
        Assert.Equal("新名字", Assert.Single(lib.Items()).Title);
    }
}
