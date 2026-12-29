using DBGC.Core;
using Microsoft.Data.Sqlite;
using System.Text.Json;

namespace DBGC.Tests;

public sealed class PortabilityTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("DBGC08-");
    private string CreateGame(string folder)
    {
        var root = temp.CreateSubdirectory(folder).FullName;
        File.WriteAllText(Path.Combine(root, "PLAY.BAT"), "@echo OK");
        File.WriteAllText(Path.Combine(root, "SAVE.DAT"), "saved");
        return root;
    }

    private static object? Sql(string folder, string statement)
    {
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = Path.Combine(folder, "library.db"), Pooling = false
        }.ToString());
        db.Open();
        db.CreateCollation("HOSTPATH", StringComparer.Ordinal.Compare);
        using var command = db.CreateCommand();
        command.CommandText = statement;
        return command.ExecuteScalar();
    }

    [Fact]
    public void BackupAndRelocationKeepPrivateDataAndUseLocalCopy()
    {
        var source = temp.CreateSubdirectory("Games").FullName;
        var destination = temp.CreateSubdirectory("Restored").FullName;
        var local = CreateGame("Games/子目录/Sea");
        var outside = CreateGame("Games2/Sea");
        using var db = new GameLibrary(source);
        var a = db.Add(local, "PLAY.BAT");
        var b = db.Add(outside, "PLAY.BAT");
        db.Favorite(a, true);
        db.Record(a, DateTimeOffset.UtcNow, 0);
        db.ApplySettings(ParameterSchema.Load(), [new(db.Load(a),
            new() { ["dosbox.memsize"] = JsonSerializer.SerializeToElement(24) }, "fast")]);
        var backup = db.Backup(temp.FullName);
        db.Favorite(a, false);
        GameLibrary.Restore(backup, destination);
        Assert.Throws<IOException>(() => GameLibrary.Restore(backup, destination));
        var copy = Path.Combine(destination, "子目录", "Sea");
        foreach (var file in Directory.EnumerateFiles(local, "*", SearchOption.AllDirectories))
        {
            var output = Path.Combine(copy, Path.GetRelativePath(local, file));
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            File.Copy(file, output);
        }
        using var restored = new GameLibrary(destination);
        Assert.Equal(copy, restored.Load(a).Root);
        Assert.Equal(local, db.Load(a).Root);
        Assert.Equal(outside, restored.Load(b).Root);
        Assert.Equal("fast", restored.Binding(a));
        Assert.Equal(24, restored.Resolve(restored.Load(a)).Values["dosbox.memsize"].GetInt32());
        Assert.Equal("saved", File.ReadAllText(Path.Combine(copy, "SAVE.DAT")));
        var item = restored.Items().Single(i => i.Id == a);
        Assert.True(item.Favorite);
        Assert.Equal(1, item.Plays);
        var moved = outside + "-new";
        Directory.Move(outside, moved);
        Assert.Throws<IOException>(() => restored.Relocate(b, copy));
        restored.Relocate(b, moved);
        Assert.Equal(moved, restored.Load(b).Root);
    }

    [Fact]
    public void FailedUpgradeRollsBackAndBackupCanBeRetried()
    {
        var folder = temp.CreateSubdirectory("old").FullName;
        var root = CreateGame("old/game");
        using (var db = new GameLibrary(folder)) db.Add(root, "PLAY.BAT");
        Sql(folder, $"""
            UPDATE games SET root='{root.Replace("'", "''")}';
            PRAGMA user_version=2;
            CREATE TRIGGER block BEFORE UPDATE ON games BEGIN SELECT RAISE(ABORT,'test'); END;
            """);
        Assert.Throws<SqliteException>(() => new GameLibrary(folder));
        Assert.Equal(2L, Sql(folder, "PRAGMA user_version"));
        Assert.Equal(root, Sql(folder, "SELECT root FROM games"));
        var backup = Assert.Single(Directory.GetFiles(folder, "*.bak"));
        var retry = temp.CreateSubdirectory("retry").FullName;
        GameLibrary.Restore(backup, retry);
        Assert.Equal(2L, Sql(retry, "PRAGMA user_version"));
        Assert.Equal(root, Sql(retry, "SELECT root FROM games"));
        Sql(folder, "DROP TRIGGER block");
        using var upgraded = new GameLibrary(folder);
        Assert.Equal(4L, Sql(folder, "PRAGMA user_version"));
        Assert.Equal("./game", Sql(folder, "SELECT root FROM games"));
        Assert.Equal(root, Assert.Single(upgraded.Items()).Root);
    }

    [Fact]
    public void InvalidBackupDoesNotCreateLibrary()
    {
        var invalid = Path.Combine(temp.FullName, "bad.bak");
        File.WriteAllText(invalid, "broken");
        Assert.Throws<SqliteException>(() => GameLibrary.Restore(invalid, temp.FullName));
        Assert.False(File.Exists(Path.Combine(temp.FullName, "library.db")));
    }

    [Fact]
    public void RejectRelativeParentTraversal()
    {
        using var db = new GameLibrary(temp.FullName);
        var id = db.Add(CreateGame("local"), "PLAY.BAT");
        Sql(temp.FullName, "UPDATE games SET root='./../external'");
        Assert.Throws<InvalidDataException>(() => db.Load(id));
    }

    public void Dispose() => temp.Delete(true);
}
