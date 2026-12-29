using System.Text.Json;
using Microsoft.Data.Sqlite;
using Values = System.Collections.Generic.Dictionary<string, System.Text.Json.JsonElement>;

namespace DBGC.Core;

public sealed record SettingsLayer(string Id, string Name, Values Values)
{
    public override string ToString() => Name;
}

public sealed record EffectiveSettings(Values Values, Dictionary<string, string> Sources)
{
    public static EffectiveSettings Merge(Values global, Values? template = null,
        Values? game = null, Values? trial = null)
    {
        var result = new EffectiveSettings([], []);
        void Apply(Values? values, string source)
        {
            if (values == null) return;
            foreach (var (key, value) in values)
            {
                result.Values[key] = value;
                result.Sources[key] = source;
            }
        }
        Apply(global, "全局");
        Apply(template, "模板");
        Apply(game, "游戏");
        Apply(trial, "本次试运行");
        return result;
    }
}

public sealed record SettingsChange(LocatedGame Game, Values Overrides, string? Binding)
{
    // Template and batch operations keep the target's launch location.
    public string? DosDirectory { get; init; } = Game.Profile.DosDirectory;
}

public sealed partial class GameLibrary
{
    private SqliteTransaction? settingsTransaction;

    public List<SettingsLayer> Layers()
    {
        using var cmd = Command("SELECT id,name,data FROM settings ORDER BY rowid");
        using var rows = cmd.ExecuteReader();
        var result = new List<SettingsLayer>();
        while (rows.Read())
            result.Add(new(rows.GetString(0), rows.GetString(1),
                JsonSerializer.Deserialize<Values>(rows.GetString(2)) ?? throw new InvalidDataException("配置损坏。")));
        return result;
    }

    public SettingsLayer Layer(string id) => Layers().SingleOrDefault(x => x.Id == id)
        ?? throw new IOException("模板已不存在，请重新打开设置。");

    public string? Binding(Guid game)
    {
        using var cmd = Command("SELECT template FROM bindings WHERE game=$id", ("id", game.ToString()));
        return cmd.ExecuteScalar() as string;
    }

    public EffectiveSettings Resolve(LocatedGame game, Values? trial = null)
    {
        var binding = Binding(game.Profile.Id);
        return EffectiveSettings.Merge(Layer("global").Values, binding == null ? null : Layer(binding).Values,
            game.Profile.Overrides, trial);
    }

    public List<LibraryItem> Affected(string layer) =>
        Items().Where(i => layer == "global" || Binding(i.Id) == layer).ToList();

    public string SaveLayer(ParameterSchema schema, string? id, string name, Values values)
    {
        name = name.Trim();
        if (name.Length == 0) throw new InvalidDataException("请填写模板名称。");
        schema.Serialize(values);
        var key = id ?? Guid.NewGuid().ToString();
        if (id != null) Layer(id);
        if (id != "global") schema.Serialize(EffectiveSettings.Merge(Layer("global").Values, values).Values);
        if (Layers().Any(l => l.Name == name && l.Id != key))
            throw new InvalidDataException("模板名称重复。");
        Transaction(id == null ? "INSERT INTO settings VALUES($id,$name,$data)" :
            "UPDATE settings SET name=$name,data=$data WHERE id=$id",
            ("id", key), ("name", id == "global" ? "全局" : name), ("data", JsonSerializer.Serialize(values)));
        return key;
    }

    public void ApplySettings(ParameterSchema schema, IReadOnlyList<SettingsChange> changes) =>
        CommitChanges(schema, changes, null, null);

    public void DeleteTemplate(ParameterSchema schema, string id, bool freeze, string? replacement)
    {
        if (id == "global" || id == replacement || replacement == "global")
            throw new InvalidDataException("请选择另一个模板或不绑定。");
        Layer(id);
        if (replacement != null) Layer(replacement);
        var changes = new List<SettingsChange>();
        if (freeze)
        {
            foreach (var item in Affected(id))
            {
                var game = Load(item.Id);
                var frozen = new Values(game.Profile.Overrides);
                foreach (var (key, value) in Resolve(game).Values) frozen[key] = value;
                changes.Add(new(game, frozen, null));
            }
        }
        CommitChanges(schema, changes, id, freeze ? null : replacement);
    }

    // SQLite cannot roll back external files. Keep the exact original bytes until commit.
    private void CommitChanges(ParameterSchema schema, IReadOnlyList<SettingsChange> changes,
        string? delete, string? replacement)
    {
        if (changes.DistinctBy(c => c.Game.Profile.Id).Count() != changes.Count)
            throw new InvalidDataException("批量列表含重复游戏。");
        using var tx = db.BeginTransaction();
        settingsTransaction = tx;
        var undo = new Stack<(string Path, byte[] Original, GameProfile Written)>();
        try
        {
            var global = Layer("global").Values;
            foreach (var change in changes)
            {
                if (change.Binding == "global") throw new InvalidDataException("全局不能作为模板。");
                if (!Paths.Equals(Location(change.Game.Profile.Id), change.Game.Root))
                    throw new IOException("游戏位置已更改。");
                var template = change.Binding == null ? null : Layer(change.Binding).Values;
                schema.Serialize(EffectiveSettings.Merge(global, template, change.Overrides).Values);
            }
            foreach (var change in changes)
            {
                var (game, values, binding) = change;
                var id = game.Profile.Id.ToString();
                if (!SameValues(values, game.Profile.Overrides) || change.DosDirectory != game.Profile.DosDirectory)
                {
                    var path = GameFiles.Archive(game.Root);
                    var original = File.ReadAllBytes(path);
                    var updated = game.Profile with { Overrides = values, DosDirectory = change.DosDirectory };
                    var written = GameFiles.Write(game.Root, updated, game.Profile);
                    undo.Push((path, original, written));
                }
                using var cmd = binding == null
                    ? Command("DELETE FROM bindings WHERE game=$game", ("game", id))
                    : Command("INSERT OR REPLACE INTO bindings VALUES($game,$template)", ("game", id), ("template", binding));
                cmd.ExecuteNonQuery();
            }
            if (delete != null)
            {
                using var rebind = replacement == null
                    ? Command("DELETE FROM bindings WHERE template=$id", ("id", delete))
                    : Command("UPDATE bindings SET template=$new WHERE template=$id", ("id", delete), ("new", replacement));
                rebind.ExecuteNonQuery();
                using var remove = Command("DELETE FROM settings WHERE id=$id", ("id", delete));
                remove.ExecuteNonQuery();
            }
            tx.Commit();
        }
        catch (Exception failure)
        {
            var errors = new List<Exception> { failure };
            while (undo.TryPop(out var file))
            {
                try
                {
                    var root = Path.GetDirectoryName(Path.GetDirectoryName(file.Path)!)!;
                    if (JsonSerializer.Serialize(GameFiles.Read(root)) != JsonSerializer.Serialize(file.Written))
                        throw new IOException($"档案已被外部修改，请检查 {file.Path}");
                    var tmp = file.Path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                    try
                    {
                        File.WriteAllBytes(tmp, file.Original);
                        File.Move(tmp, file.Path, true);
                    }
                    finally { File.Delete(tmp); }
                }
                catch (Exception e) { errors.Add(e); }
            }
            if (errors.Count > 1) throw new AggregateException("部分文件回滚失败，请检查档案。", errors);
            throw;
        }
        finally { settingsTransaction = null; }
    }

    public static bool SameValues(Values a, Values b) => a.Count == b.Count &&
        a.All(x => b.TryGetValue(x.Key, out var value) && JsonElement.DeepEquals(x.Value, value));
}
