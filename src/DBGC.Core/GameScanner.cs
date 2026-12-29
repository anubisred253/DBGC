namespace DBGC.Core;

public sealed record Candidate(string Root, string[] Entries)
{
    public override string ToString() => $"{Path.GetFileName(Root)}  ·  {Entries.Length} 个入口";
}
public sealed record LocatedGame(string Root, GameProfile Profile);
public sealed class ScanResult
{
    public List<Candidate> Candidates { get; } = [];
    public List<LocatedGame> Games { get; } = [];
    internal List<string> FailedDirectories { get; } = [];
    public List<string> Issues { get; } = [];
}

public static class GameScanner
{
    public static ScanResult Scan(string folder, bool single, CancellationToken token = default, IProgress<int>? progress = null, bool source = false)
    {
        token.ThrowIfCancellationRequested();
        var visited = 0;
        var result = new ScanResult();
        var root = GameFiles.Root(folder);
        var files = new List<string>();
        Visit(root);
        var groups = files.GroupBy(file =>
        {
            var relative = Path.GetRelativePath(root, file);
            var parts = relative.Split(Path.DirectorySeparatorChar);
            return single || parts.Length == 1 ? root : Path.Combine(root, parts[0]);
        });
        foreach (var group in groups)
        {
            token.ThrowIfCancellationRequested();
            var entries = group.Select(file => Path.GetRelativePath(group.Key, file).Replace('\\', '/'))
                .Order(StringComparer.OrdinalIgnoreCase).ToArray();
            result.Candidates.Add(new(group.Key, entries));
        }
        return result;

        void Visit(string dir)
        {
            token.ThrowIfCancellationRequested();
            if (++visited % 32 == 0) progress?.Report(visited);
            try
            {
                var archive = GameFiles.Archive(dir);
                if ((!source || dir != root) && GameFiles.Attributes(archive) != null)
                {
                    result.Games.Add(new(dir, GameFiles.Read(dir)));
                    return;
                }
                foreach (var item in new DirectoryInfo(dir).EnumerateFileSystemInfos())
                {
                    token.ThrowIfCancellationRequested();
                    if (item.Name.Equals(".dbgc", StringComparison.OrdinalIgnoreCase) ||
                        item.Attributes.HasFlag(FileAttributes.ReparsePoint)) continue;
                    if (item is DirectoryInfo) Visit(item.FullName);
                    else if ((!source || dir != root) && GameFiles.IsProgram(item.Name)) files.Add(item.FullName);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                result.FailedDirectories.Add(dir);
                result.Issues.Add($"{dir}：{ex.Message}");
            }
        }
    }
}
