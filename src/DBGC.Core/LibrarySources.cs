using Microsoft.Data.Sqlite;

namespace DBGC.Core;

public sealed record LibraryUpdate(List<Candidate> Pending, List<string> Issues, int Added, int Removed, int Moved);

public sealed partial class GameLibrary
{
    public string[] Sources()
    {
        using var cmd = Command("SELECT root FROM sources ORDER BY rowid");
        using var rows = cmd.ExecuteReader();
        var result = new List<string>();
        while (rows.Read()) result.Add(ExpandRoot(rows.GetString(0)));
        return result.ToArray();
    }

    private static bool Under(string parent, string path)
    {
        var relative = Path.GetRelativePath(parent, path);
        return !Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
    }

    public void AddSource(string path)
    {
        var root = GameFiles.Root(path);
        if (pathBase != Folder && (Under(root, Folder) || Under(Folder, root)))
            throw new IOException("请选择游戏目录，不能包含程序的 Data 目录。");
        if (Sources().Any(s => Under(s, root) || Under(root, s)))
            throw new IOException("来源已存在或与已有目录重叠，请选择独立的目录。");
        Transaction("INSERT INTO sources VALUES($root)", ("root", StoreRoot(root)));
    }

    private void WriteIndex(Action action)
    {
        using var tx = db.BeginTransaction();
        settingsTransaction = tx;
        try { action(); tx.Commit(); }
        finally { settingsTransaction = null; }
    }

    public void RemoveSource(string path)
    {
        var source = Sources().Single(s => Paths.Equals(s, path));
        WriteIndex(() =>
        {
            foreach (var item in Items().Where(item => Under(source, item.Root))) Remove(item.Id);
            Transaction("DELETE FROM sources WHERE root=$root", ("root", StoreRoot(source)));
        });
    }

    public LibraryUpdate UpdateIndex(bool rebuild = false, CancellationToken token = default,
        IProgress<string>? progress = null)
    {
        var sources = Sources();
        var complete = new List<string>();
        var found = new List<LocatedGame>();
        var pending = new List<Candidate>();
        var issues = new List<string>();
        var before = Items().ToDictionary(i => i.Id);
        var indexed = before.Values.Select(i => i.Root).ToHashSet(Paths);
        foreach (var source in sources)
        {
            token.ThrowIfCancellationRequested();
            progress?.Report($"正在读取 {source}");
            ScanResult scan;
            try { scan = GameScanner.Scan(source, false, token, source: true); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                issues.Add($"来源不可用，保留索引：{source}。{ex.Message}");
                continue;
            }
            found.AddRange(scan.Games);
            issues.AddRange(scan.Issues);
            if (scan.Issues.Count == 0 && Directory.Exists(source)) complete.Add(source);
            if (rebuild) continue;
            foreach (var candidate in scan.Candidates)
            {
                token.ThrowIfCancellationRequested();
                if (scan.FailedDirectories.Any(dir => Under(candidate.Root, dir) || Under(dir, candidate.Root))
                    || scan.Games.Any(game => Under(candidate.Root, game.Root))) continue;
                if (indexed.Contains(candidate.Root))
                {
                    issues.Add($"原档案缺失，未覆盖：{candidate.Root}");
                    continue;
                }
                if (candidate.Entries.Length > 1) { pending.Add(candidate); continue; }
                try
                {
                    var entry = candidate.Entries[0];
                    if (!File.Exists(GameFiles.EntryPath(candidate.Root, entry))) continue;
                    var game = new GameProfile { SchemaVersion = 1, Id = Guid.NewGuid(),
                        Title = Path.GetFileName(candidate.Root), Entry = entry };
                    found.Add(new(candidate.Root, GameFiles.Write(candidate.Root, game, null)));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
                {
                    issues.Add($"{candidate.Root}：{ex.Message}");
                }
            }
        }

        // Resolve IDs across all sources before pruning. Offline roots and duplicate IDs stay untouched.
        bool Online(string root) => complete.Any(s => Under(s, root));
        var accepted = new List<LocatedGame>();
        var seen = new HashSet<Guid>();
        int added = 0, moved = 0, removed = 0;
        foreach (var group in found.GroupBy(g => g.Profile.Id))
        {
            token.ThrowIfCancellationRequested();
            seen.Add(group.Key);
            var item = group.First();
            var old = before.GetValueOrDefault(group.Key);
            var changed = old != null && !Paths.Equals(old.Root, item.Root);
            if (group.Skip(1).Any() || changed && !Online(old!.Root))
            {
                issues.Add($"档案 ID 重复或原来源离线，保留原关联：{string.Join("、", group.Select(g => g.Root))}");
                continue;
            }
            accepted.Add(item);
            if (old == null) added++;
            else if (changed) moved++;
        }
        token.ThrowIfCancellationRequested();
        WriteIndex(() =>
        {
            var incoming = accepted.Select(g => g.Root).ToHashSet(Paths);
            var replacing = accepted.ToDictionary(g => g.Profile.Id);
            foreach (var old in before.Values)
            {
                token.ThrowIfCancellationRequested();
                if (!Online(old.Root)) continue;
                if (replacing.TryGetValue(old.Id, out var replacement))
                {
                    if (rebuild || !Paths.Equals(old.Root, replacement.Root)) Remove(old.Id);
                }
                else if (!seen.Contains(old.Id) && (rebuild || incoming.Contains(old.Root) || !Directory.Exists(old.Root)))
                {
                    Remove(old.Id);
                    removed++;
                }
            }
            foreach (var game in accepted)
            {
                token.ThrowIfCancellationRequested();
                Index(game.Root, game.Profile);
            }
        });
        return new(pending, issues, added, removed, moved);
    }

    public string RestoreActive(string path)
    {
        using var source = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false
        }.ToString());
        source.Open();
        source.CreateCollation("HOSTPATH", (a,b) => Paths.Compare(a,b));
        using var check = source.CreateCommand();
        check.CommandText = "PRAGMA user_version";
        if ((long)check.ExecuteScalar()! != 4) throw new InvalidDataException("请选择多目录游戏库的备份。");
        check.CommandText = "PRAGMA integrity_check";
        if (check.ExecuteScalar() as string != "ok") throw new InvalidDataException("备份未通过完整性检查。");
        check.CommandText = "SELECT count(*) FROM sqlite_master WHERE type='table' AND name IN ('games','sources','settings','favorites','bindings','history')";
        if ((long)check.ExecuteScalar()! != 6) throw new InvalidDataException("备份缺少游戏库数据表。");
        var backup = Backup(Folder);
        source.BackupDatabase(db);
        return backup;
    }
}
