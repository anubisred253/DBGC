using DBGC.Core;
using DBGC.Desktop;
using Microsoft.Data.Sqlite;
using System.Text.Json;
using Values = System.Collections.Generic.Dictionary<string, System.Text.Json.JsonElement>;

namespace DBGC.Tests;

public sealed class InheritanceTests : IDisposable
{
    private const string Cpu = "cpu.cpu_cycles";
    private const string Full = "sdl.fullscreen";
    private readonly string temp = Directory.CreateTempSubdirectory("DBGC04-").FullName;
    private readonly GameLibrary db;
    private readonly ParameterSchema schema = ParameterSchema.Load();
    private readonly Guid a, b;
    private static Values Speed(int n) => new() { [Cpu] = JsonSerializer.SerializeToElement(n) };

    public InheritanceTests()
    {
        db = new GameLibrary(Path.Combine(temp, "Games"));
        Guid Add(string name)
        {
            var folder = Directory.CreateDirectory(Path.Combine(temp, name)).FullName;
            File.WriteAllText(Path.Combine(folder, name + ".BAT"), "@echo test");
            return db.Add(folder, name + ".BAT");
        }
        a = Add("A");
        b = Add("B");
        db.SaveLayer(schema, "global", "全局", Speed(8000));
        db.ApplySettings(schema, [new(db.Load(a), [], "fast"), new(db.Load(b), [], "fast")]);
    }

    private SettingsViewModel Editor(Guid id) => new(db, id, Environment.ProcessPath!);
    private void Set(Guid id, Values values) => db.ApplySettings(schema, [new(db.Load(id), values, "fast")]);

    [Theory]
    [InlineData(1,12000,"模板")]
    [InlineData(2,16000,"游戏")]
    [InlineData(3,16000,"游戏")]
    [InlineData(4,10000,"模板")]
    [InlineData(5,6000,"本次试运行")]
    [InlineData(6,10000,"模板")]
    public void Section32(int step, int expected, string source)
    {
        if (step >= 2) Set(a, Speed(16000));
        if (step >= 3) db.SaveLayer(schema, "fast", "较快", Speed(10000));
        if (step >= 4)
        {
            var vm = Editor(a);
            vm.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").InheritCommand.Execute(null);
            vm.Save();
            Assert.Empty(db.Load(a).Profile.Overrides);
        }
        var actual = db.Resolve(db.Load(a), step == 5 ? Speed(6000) : null);
        Assert.Equal(expected, actual.Values[Cpu].GetInt32());
        Assert.Equal(source, actual.Sources[Cpu]);
        Assert.Equal(step >= 3 ? 10000 : 12000, db.Resolve(db.Load(b)).Values[Cpu].GetInt32());
        if (step != 5)
        {
            var vm = Editor(a);
            Assert.Equal(source, vm.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Origin);
            Assert.Contains($"cpu_cycles = {expected}\r\n", vm.Preview);
        }
    }

    [Fact]
    public void ExplicitFalseZeroAndEmptySurviveMerge()
    {
        var inherited = new Values { [Full] = JsonSerializer.SerializeToElement(true),
            ["x"] = JsonSerializer.SerializeToElement(1), ["y"] = JsonSerializer.SerializeToElement("abc") };
        var explicitValues = new Values { [Full] = JsonSerializer.SerializeToElement(false),
            ["x"] = JsonSerializer.SerializeToElement(0), ["y"] = JsonSerializer.SerializeToElement("") };
        var result = EffectiveSettings.Merge(inherited, null, explicitValues);
        Assert.True(GameLibrary.SameValues(explicitValues, result.Values));
        db.SaveLayer(schema, "global", "全局", inherited);
        Set(a, explicitValues);
        using var next = new GameLibrary(db.Folder);
        Assert.True(GameLibrary.SameValues(explicitValues, next.Load(a).Profile.Overrides));
        Assert.Contains("fullscreen = off", Editor(a).Preview);
    }

    [Fact]
    public void CancelInvalidAndGroupReset()
    {
        Set(a, Speed(16000));
        var cancelled = Editor(a);
        cancelled.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Text = "20000";
        cancelled.SelectedTemplate = cancelled.Templates.Single(t => t.Id == "slow");
        Assert.Equal("fast", db.Binding(a));
        var vm = Editor(a);
        Assert.Equal("16000", vm.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Text);
        vm.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Text = "1";
        vm.Save();
        Assert.False(vm.Valid);
        Assert.Equal(16000, db.Load(a).Profile.Overrides[Cpu].GetInt32());
        vm.InheritAllCommand.Execute(null);
        vm.Save();
        Assert.Empty(db.Load(a).Profile.Overrides);
        Assert.Equal("12000", vm.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Text);
    }

    [Fact]
    public void CreateCloneRenameRebindAndFreeze()
    {
        var vm = Editor(a);
        var child = vm.LayerEditor("new");
        child.Name = "一号";
        child.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Text = "9000";
        child.Save();
        vm.RefreshAfterEdit(child);
        vm.Save();
        var id = vm.BindingId!;
        Assert.Single(db.Affected(id));
        var copy = vm.LayerEditor("copy");
        copy.Name = "二号";
        copy.Save();
        vm.RefreshAfterEdit(copy);
        var second = vm.BindingId!;
        Assert.NotEqual(id, second);
        Assert.Equal(9000, db.Layer(second).Values[Cpu].GetInt32());
        db.DeleteTemplate(schema, id, false, second);
        Assert.Equal(second, db.Binding(a));
        db.SaveLayer(schema, second, "重命名", Speed(7000));
        Assert.Equal("重命名", db.Layer(second).Name);
        db.DeleteTemplate(schema, second, true, null);
        Assert.Null(db.Binding(a));
        Assert.Equal(7000, db.Load(a).Profile.Overrides[Cpu].GetInt32());
        Assert.Equal("fast", db.Binding(b));
    }

    [Fact]
    public void CopyAndBatchOnlyChangeSettingsAfterConfirmation()
    {
        Set(a, Speed(17000));
        var vm = Editor(b);
        vm.CopyFrom(a);
        Assert.Equal("17000", vm.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Text);
        Assert.Empty(db.Load(b).Profile.Overrides);
        var source = Editor(a);
        var pending = source.PrepareBatch([b]);
        Assert.Contains("17000", source.DescribeBatch(pending));
        Assert.Contains(db.Load(b).Root, source.DescribeBatch(pending));
        Assert.Empty(db.Load(b).Profile.Overrides);
        source.ApplyBatch(pending);
        var target = db.Load(b);
        Assert.Equal("B.BAT", target.Profile.Entry);
        Assert.Equal("B", target.Profile.Title);
        Assert.Equal(b, target.Profile.Id);
        Assert.Equal(17000, target.Profile.Overrides[Cpu].GetInt32());
        Assert.Equal("fast", db.Binding(b));
    }

    [Fact]
    public void FailureOnSecondFileRollsBackFirstFileAndDatabase()
    {
        var first = db.Load(a);
        var last = db.Load(b);
        var json = Path.Combine(first.Root, ".dbgc", "game.json");
        var before = File.ReadAllBytes(json);
        Set(b, Speed(22000)); // make the second snapshot stale
        Assert.Throws<InvalidDataException>(() => db.ApplySettings(schema,
            [new(first, Speed(11000), "medium"), new(last, Speed(13000), "slow")]));
        Assert.Equal(before, File.ReadAllBytes(json));
        Assert.Equal("fast", db.Binding(a));
        Assert.Equal(22000, db.Load(b).Profile.Overrides[Cpu].GetInt32());
        Assert.Throws<InvalidDataException>(() => db.ApplySettings(schema,
            [new(first, Speed(9000), "slow"), new(db.Load(b), Speed(-1), null)]));
        Assert.Equal(before, File.ReadAllBytes(json));
    }

    [Fact]
    public void ImpactExcludesOverriddenGameAndGlobalWorksWithoutSelection()
    {
        Set(a, Speed(16000));
        var edit = Editor(b).LayerEditor("edit");
        edit.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Text = "10000";
        Assert.Contains("已绑定 2 款", edit.DescribeImpact());
        Assert.Contains("实际参数将改变 1 款", edit.DescribeImpact());
        using var empty = new LibraryViewModel(Path.Combine(temp, "empty"));
        var global = empty.GlobalSettings();
        global.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Text = "7000";
        Assert.Contains("库内 0 款", global.DescribeImpact());
        global.Save();
        Assert.Equal("7000", empty.GlobalSettings().Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Text);
    }

    [Fact]
    public void FailingSqlWriteRestoresGameAndTemplate()
    {
        var first = db.Load(a);
        using var conn = new SqliteConnection($"Data Source={db.Folder}/library.db;Pooling=False");
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "CREATE TRIGGER fail BEFORE DELETE ON settings BEGIN SELECT RAISE(ABORT,'blocked'); END";
        cmd.ExecuteNonQuery();
        Assert.Throws<SqliteException>(() => db.DeleteTemplate(schema, "fast", true, null));
        Assert.Equal("fast", db.Binding(a));
        Assert.Equal("fast", db.Binding(b));
        Assert.Empty(db.Load(first.Profile.Id).Profile.Overrides);
        Assert.Empty(db.Load(b).Profile.Overrides);
        Assert.Equal("较快", db.Layer("fast").Name);
    }

    [Fact]
    public void MigrationPreservesVersionOneGamesAndHistory()
    {
        var folder = Directory.CreateDirectory(Path.Combine(temp, "v1")).FullName;
        using (var conn = new SqliteConnection($"Data Source={folder}/library.db;Pooling=False"))
        {
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = """
                CREATE TABLE games(id TEXT PRIMARY KEY, root TEXT, title TEXT, search TEXT);
                CREATE TABLE favorites(id TEXT PRIMARY KEY);
                CREATE TABLE history(id TEXT, started TEXT, ended TEXT, exitCode INTEGER);
                INSERT INTO games VALUES($id,'root','title','title');
                INSERT INTO history VALUES($id,'start','end',0);
                INSERT INTO favorites VALUES($id);
                PRAGMA user_version=1;
                """;
            cmd.Parameters.AddWithValue("$id", a.ToString());
            cmd.ExecuteNonQuery();
        }
        using var migrated = new GameLibrary(folder);
        Assert.Single(Directory.GetFiles(folder, "*.bak"));
        var item = Assert.Single(migrated.Items());
        Assert.True(item.Favorite);
        Assert.Equal(1, item.Plays);
        Assert.Equal(5, migrated.Layers().Count);
    }

    public void Dispose()
    {
        db.Dispose();
        Directory.Delete(temp, true);
    }
}
