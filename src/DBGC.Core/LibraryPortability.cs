using Microsoft.Data.Sqlite;

namespace DBGC.Core;

public sealed partial class GameLibrary
{
    // Only ./ paths follow the database. An external absolute path is never
    // guessed from a similarly named folder when a library moves.
    private string StoreRoot(string root)
    {
        if (!Path.IsPathFullyQualified(root)) return root;
        var relative = Path.GetRelativePath(pathBase, root);
        if (Path.IsPathRooted(relative) || relative == ".." ||
            relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            return root;
        return relative == "." ? "./" : "./" + relative.Replace(Path.DirectorySeparatorChar, '/');
    }

    private string ExpandRoot(string stored)
    {
        if (!stored.StartsWith("./", StringComparison.Ordinal)) return stored;
        if (stored == "./") return pathBase;
        var relative = stored[2..];
        if (relative.Contains('\\') || relative.Contains(':') ||
            relative.Split('/').Any(part => part is "" or "." or ".." || part.EndsWith(' ') || part.EndsWith('.')))
            throw new InvalidDataException("库内游戏路径无效，请从备份恢复索引。");
        return Path.GetFullPath(relative, pathBase);
    }

    private void MigrateLocations()
    {
        using var query = Command("SELECT id,root FROM games");
        var changes = new List<(string Id,string Path)>();
        using (var rows = query.ExecuteReader())
        {
            while (rows.Read())
            {
                var root = rows.GetString(1);
                var path = StoreRoot(root);
                if (path != root) changes.Add((rows.GetString(0),path));
            }
        }
        foreach (var (id, path) in changes)
        {
            using var update = Command("UPDATE games SET root=$path WHERE id=$id", ("path",path), ("id",id));
            update.ExecuteNonQuery();
        }
    }

    public string Backup(string directory)
    {
        var file = Path.Combine(directory, $"library.db.{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}.bak");
        Snapshot(db, file);
        return file;
    }

    public static void Restore(string backup, string directory)
    {
        var target = Path.Combine(directory, "library.db");
        if (File.Exists(target)) throw new IOException("目标已有 library.db，请另选目录，原库不会被覆盖。");
        using var source = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = backup, Mode = SqliteOpenMode.ReadOnly, Pooling = false
        }.ToString());
        source.Open();
        using var check = source.CreateCommand();
        check.CommandText = "PRAGMA user_version";
        if ((long)check.ExecuteScalar()! is not (1 or 2 or 3 or 4)) throw new InvalidDataException("不支持的备份版本。");
        check.CommandText = "SELECT id,root,title,search FROM games LIMIT 0";
        check.ExecuteNonQuery();
        Snapshot(source, target);
    }

    private static void Snapshot(SqliteConnection source, string file)
    {
        var temp = file + $".{Guid.NewGuid():N}.tmp";
        try
        {
            using (var copy = new SqliteConnection(new SqliteConnectionStringBuilder
            {
                DataSource = temp, Pooling = false
            }.ToString()))
            {
                copy.Open();
                copy.CreateCollation("HOSTPATH", (x,y) => Paths.Compare(x,y));
                source.BackupDatabase(copy);
                using var check = copy.CreateCommand();
                check.CommandText = "PRAGMA integrity_check";
                if ((string?)check.ExecuteScalar() != "ok") throw new InvalidDataException("数据库完整性检查失败。");
            }
            File.Move(temp, file, overwrite: false);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
