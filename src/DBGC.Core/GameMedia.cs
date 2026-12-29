namespace DBGC.Core;

public static class GameMedia
{
    private static string Folder(bool manual) => manual ? "manuals" : "screenshots";
    private static bool Allowed(string name, bool manual) => Path.GetExtension(name).ToLowerInvariant() switch
    {
        ".png" or ".jpg" or ".jpeg" => true,
        ".pdf" or ".txt" => manual,
        _ => false
    };

    public static string[] List(string root, bool manual)
    {
        var directory = GameFiles.ResourcePath(root, Folder(manual));
        if (!Directory.Exists(directory)) return [];
        return Directory.EnumerateFiles(directory).Where(f => Allowed(f, manual) &&
            !File.GetAttributes(f).HasFlag(FileAttributes.ReparsePoint)).Order().ToArray();
    }

    public static string Resolve(string root, string name, bool manual)
    {
        if (Path.GetFileName(name) != name || !Allowed(name, manual))
            throw new InvalidDataException("请选择本游戏的截图或手册。");
        return GameFiles.ResourcePath(root, $"{Folder(manual)}/{name}");
    }

    public static async Task<string> ImportAsync(string root, string source, bool manual)
    {
        if (!Allowed(source, manual)) throw new InvalidDataException("不支持此资料格式。");
        var previous = manual ? null : List(root, false).FirstOrDefault();
        var directory = GameFiles.ResourcePath(root, Folder(manual));
        var prefix = Path.GetFileName(GameFiles.Root(root));
        var extension = Path.GetExtension(source).ToLowerInvariant();
        await using var input = File.OpenRead(source);
        if (input.Length == 0) throw new InvalidDataException("资料文件为空。");
        Directory.CreateDirectory(directory);
        for (var n = 1; ; n++)
        {
            var suffix = manual ? n == 1 ? "manual" : $"manual-{n}" : $"{n:000}";
            var path = Resolve(root, $"{prefix}-{suffix}{extension}", manual);
            if (File.Exists(path)) continue;
            await using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            try { await input.CopyToAsync(output); }
            catch { output.Dispose(); File.Delete(path); throw; }
            if (previous != null)
            {
                try { File.Delete(Resolve(root, Path.GetFileName(previous), false)); }
                catch { output.Dispose(); File.Delete(path); throw; }
            }
            return path;
        }
    }
}
