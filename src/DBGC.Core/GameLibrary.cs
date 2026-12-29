using Microsoft.Data.Sqlite;

namespace DBGC.Core;

public sealed record GameMetadata(int? Year, string Publisher, string Category);

public sealed record LibraryItem(Guid Id, string Root, string Title, string Search, bool Favorite, long Plays)
{
    public DateTimeOffset? LastPlayed { get; init; }
    public string FolderName => Path.GetFileName(Root);
    public string LastRun => LastPlayed?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "—";
    public string Label => (Favorite ? "★  " : "") + Title;
}

public sealed partial class GameLibrary : IDisposable
{
    private readonly SqliteConnection db;
    private static readonly StringComparer Paths = OperatingSystem.IsWindows()
        ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
    public string Folder { get; }

    private readonly string pathBase;
    public GameLibrary(string folder, bool portable = false)
    {
        Folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        Directory.CreateDirectory(Folder);
        pathBase = portable ? Directory.GetParent(Folder)!.FullName : Folder;
        var path = Path.Combine(Folder, "library.db");
        var existed = File.Exists(path);
        db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Pooling = false, DefaultTimeout = 2
        }.ToString());
        try
        {
            db.Open();
            db.CreateCollation("HOSTPATH", (x, y) => Paths.Compare(x, y));
            using var version = Command("PRAGMA user_version");
            var current = (long)version.ExecuteScalar()!;
            if (current == 4) return;
            if (current is not (0 or 1 or 2 or 3)) throw new InvalidDataException($"无法打开库版本 {current}。");
            if (existed) Backup(Folder);
            using var migration = db.BeginTransaction();
            settingsTransaction = migration;
            void Migrate(string sql)
            {
                using var cmd = Command(sql);
                cmd.ExecuteNonQuery();
            }
            if (current == 0) Migrate("""
                CREATE TABLE games(id TEXT PRIMARY KEY, root TEXT UNIQUE COLLATE HOSTPATH, title TEXT, search TEXT);
                CREATE TABLE favorites(id TEXT PRIMARY KEY);
                CREATE TABLE history(id TEXT, started TEXT, ended TEXT, exitCode INTEGER);
                CREATE INDEX history_game ON history(id);
                PRAGMA user_version=1;
                """);
            if (current < 2) Migrate("""
                CREATE TABLE settings(id TEXT PRIMARY KEY, name TEXT NOT NULL UNIQUE, data TEXT NOT NULL);
                CREATE TABLE bindings(game TEXT PRIMARY KEY, template TEXT NOT NULL);
                INSERT INTO settings VALUES
                    ('global','全局','{}'),('default','默认','{}'),
                    ('slow','较慢','{"cpu.cpu_cycles":1500}'),
                    ('medium','适中','{"cpu.cpu_cycles":6000}'),
                    ('fast','较快','{"cpu.cpu_cycles":12000}');
                """);
            if (current < 3) MigrateLocations();
            Migrate("CREATE TABLE IF NOT EXISTS sources(root TEXT PRIMARY KEY COLLATE HOSTPATH)");
            if (portable) Directory.CreateDirectory(Path.Combine(pathBase, "Games"));
            Migrate(portable ? "INSERT OR IGNORE INTO sources VALUES('./Games')" : "INSERT OR IGNORE INTO sources VALUES('./')");
            Migrate("PRAGMA user_version=4");
            migration.Commit();
            settingsTransaction = null;
        }
        catch { db.Dispose(); throw; }
    }

    private SqliteCommand Command(string sql, params (string, object)[] args)
    {
        var cmd = db.CreateCommand();
        cmd.Transaction = settingsTransaction;
        cmd.CommandText = sql;
        foreach (var (key, value) in args) cmd.Parameters.AddWithValue("$" + key, value);
        return cmd;
    }

    private void Transaction(string sql, params (string, object)[] args)
    {
        if (settingsTransaction != null)
        {
            using var nested = Command(sql, args);
            nested.ExecuteNonQuery();
            return;
        }
        using var tx = db.BeginTransaction();
        using var cmd = Command(sql, args);
        cmd.Transaction = tx;
        cmd.ExecuteNonQuery();
        tx.Commit();
    }

    public List<LibraryItem> Items(string query = "")
    {
        using var cmd = Command("""
            SELECT g.id, root, title, search, f.id IS NOT NULL,
                   (SELECT count(*) FROM history h WHERE h.id=g.id),
                   (SELECT max(started) FROM history h WHERE h.id=g.id AND datetime(started) IS NOT NULL)
            FROM games g LEFT JOIN favorites f ON g.id=f.id ORDER BY title, root
            """);
        using var reader = cmd.ExecuteReader();
        var list = new List<LibraryItem>();
        while (reader.Read())
        {
            if (reader.GetString(3).Contains(query.Trim(), StringComparison.OrdinalIgnoreCase))
                list.Add(new(reader.GetGuid(0), ExpandRoot(reader.GetString(1)), reader.GetString(2),
                    reader.GetString(3), reader.GetBoolean(4), reader.GetInt64(5)) { LastPlayed = reader.IsDBNull(6) ? null : reader.GetDateTimeOffset(6) });
        }
        return list;
    }

    private string? Location(Guid id)
    {
        using var cmd = Command("SELECT root FROM games WHERE id=$id", ("id", id.ToString()));
        return cmd.ExecuteScalar() is string path ? ExpandRoot(path) : null;
    }

    public LocatedGame Load(Guid id)
    {
        var root = Location(id) ?? throw new IOException("游戏已移除。");
        var profile = GameFiles.Read(root);
        if (profile.Id != id) throw new InvalidDataException("此目录的 ID 已改变，请更新游戏库。");
        return new(root, profile);
    }

    private void Index(string root, GameProfile game)
    {
        var search = string.Join('\n', new[] { game.Title, game.Description, game.Category, game.Publisher, game.Year?.ToString() }.Concat(game.Aliases).Concat(game.Tags));
        Transaction("""
            INSERT INTO games VALUES($id,$root,$title,$search)
            ON CONFLICT(id) DO UPDATE SET root=excluded.root,title=excluded.title,search=excluded.search
            WHERE games.root COLLATE BINARY IS NOT excluded.root OR games.title IS NOT excluded.title OR games.search IS NOT excluded.search
            """, ("id", game.Id.ToString()), ("root", StoreRoot(root)), ("title", game.Title), ("search", search));
    }

    private void Save(string root, GameProfile game, GameProfile? original, string? posterSource = null)
    {
        var saved = GameFiles.Write(root, game, original, posterSource);
        try { Index(root, saved); }
        catch (SqliteException ex)
        {
            throw new IOException($"档案已保存，索引更新失败。请修复后重新扫描。{ex.Message}", ex);
        }
    }

    public Guid Add(string folder, string entry)
    {
        var root = GameFiles.Root(folder);
        if (!File.Exists(GameFiles.EntryPath(root, entry))) throw new FileNotFoundException("启动文件不存在。");
        if (Items().Any(x => Paths.Equals(x.Root, root)))
            throw new IOException("此目录已被收录，请先核对原档案。");
        var game = new GameProfile { SchemaVersion = 1, Id = Guid.NewGuid(), Title = Path.GetFileName(root), Entry = entry };
        Save(root, game, null);
        return game.Id;
    }

    public void SetPoster(LocatedGame game, string? source)
    {
        var p = game.Profile;
        if (!Paths.Equals(Location(p.Id), game.Root)) throw new IOException("游戏位置已变化。");
        var old = GameFiles.PosterPath(game.Root, p);
        if (source == null) Save(game.Root, p with { Poster = null }, p);
        else Edit(game, p.Title, p.Description, p.Aliases, p.Tags, p.Entry, source);
        if (old != null && Path.GetFileName(old) == p.Poster &&
            Path.GetExtension(old).ToLowerInvariant() is ".png" or ".jpeg" or ".jpg")
            File.Delete(old);
    }

    public void Edit(LocatedGame original, string title, string description, string[] aliases, string[] tags, string entry,
        string? posterSource = null, GameMetadata? metadata = null)
    {
        var game = original.Profile;
        if (!Paths.Equals(Location(game.Id), original.Root)) throw new IOException("关联已变更，请重新选择游戏。");
        if (entry != game.Entry && !File.Exists(GameFiles.EntryPath(original.Root, entry)))
            throw new IOException("请选择存在的启动文件。");
        var updated = game with
        {
            Title = title.Trim(), Description = description, Aliases = aliases, Tags = tags, Entry = entry
        };
        if (metadata != null)
        {
            if (metadata.Year is < 1000 or > 9999) throw new InvalidDataException("年份需要四位数字。");
            updated = updated with { Year = metadata.Year, Publisher = metadata.Publisher.Trim(), Category = metadata.Category.Trim() };
        }
        if (posterSource != null)
        {
            var extension = Path.GetExtension(posterSource).ToLowerInvariant();
            if (extension is not (".jpg" or ".jpeg" or ".png")) throw new IOException("请选择 JPG 或 PNG 海报。");
            var stem = Path.GetFileName(original.Root) + "-poster";
            var suffix = "";
            for (int n = 2; ; n++)
            {
                updated = updated with { Poster = stem + suffix + extension };
                var target = GameFiles.PosterPath(original.Root, updated)!;
                if (GameFiles.Attributes(target) == null) break;
                suffix = "-" + n;
            }
        }
        Save(original.Root, updated, game, posterSource);
    }

    public void SaveParameters(LocatedGame original, ParameterSchema schema,
        Dictionary<string, System.Text.Json.JsonElement> overrides)
    {
        if (!Paths.Equals(Location(original.Profile.Id), original.Root))
            throw new IOException("游戏位置已改变，请重新打开设置。");
        schema.Serialize(overrides);
        Save(original.Root, original.Profile with { Overrides = overrides }, original.Profile);
    }

    // A missing leaf under an accessible parent is positive evidence of a move.
    private static bool ConfirmedMissing(string root)
    {
        try
        {
            var parent = Directory.GetParent(root);
            return parent != null && GameFiles.Attributes(root) == null &&
                !parent.EnumerateFileSystemInfos().Any(x => Paths.Equals(x.FullName, root));
        }
        catch (IOException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    public List<string> Import(ScanResult scan)
    {
        var issues = new List<string>(scan.Issues);
        foreach (var group in scan.Games.GroupBy(x => x.Profile.Id))
        {
            try
            {
                var old = Location(group.Key);
                var matches = group.DistinctBy(x => x.Root, Paths).ToArray();
                if (matches.Length > 1 || old != null && !Paths.Equals(old, matches[0].Root) && !ConfirmedMissing(old))
                {
                    issues.Add($"ID 冲突 {group.Key}，保留原关联。请检查重复的游戏目录。{old} {string.Join("、", matches.Select(x => x.Root))}");
                    continue;
                }
                Relocate(group.Key, matches[0].Root);
            }
            catch (Exception ex) { issues.Add($"{group.First().Root}：索引更新失败，请重扫。{ex.Message}"); }
        }
        return issues;
    }

    public void Relocate(Guid id, string folder)
    {
        var root = GameFiles.Root(folder);
        var game = GameFiles.Read(root);
        if (game.Id != id) throw new IOException("目标档案 ID 不一致，未更改关联。");
        Index(root, game);
    }

    public void Favorite(Guid id, bool value) =>
        Transaction(value ? "INSERT OR IGNORE INTO favorites VALUES($id)" : "DELETE FROM favorites WHERE id=$id",
            ("id", id.ToString()));

    public void Record(Guid id, DateTimeOffset start, int code) =>
        Transaction("INSERT INTO history VALUES($id,$start,$end,$code)", ("id", id.ToString()),
            ("start", start.ToString("O")), ("end", DateTimeOffset.UtcNow.ToString("O")), ("code", code));

    private void Remove(Guid id) => Transaction("DELETE FROM games WHERE id=$id", ("id", id.ToString()));
    public void Dispose() => db.Dispose();
}
