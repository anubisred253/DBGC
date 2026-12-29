using System.Text.Json;
using System.Text.Json.Serialization;

namespace DBGC.Core;

public sealed record GameProfile
{
    public required int SchemaVersion { get; init; }
    public required Guid Id { get; init; }
    public required string Title { get; init; }
    public required string Entry { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? DosDirectory { get; init; }
    public string[] Aliases { get; init; } = [];
    public string Description { get; init; } = "";
    public string[] Tags { get; init; } = [];
    public int? Year { get; init; }
    public string? Publisher { get; init; }
    public string? Category { get; init; }
    public string? Poster { get; init; }
    public Dictionary<string, JsonElement> Overrides { get; init; } = [];
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; init; }
}

public static class GameFiles
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.General)
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        AllowDuplicateProperties = false
    };

    public static string Root(string path)
    {
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (Path.GetPathRoot(full) == full || !Directory.Exists(full) ||
            full.Split(Path.DirectorySeparatorChar).Contains(".dbgc", StringComparer.OrdinalIgnoreCase))
            throw new IOException("请选择有效的游戏目录。");
        RejectLink(full);
        return full;
    }

    internal static FileAttributes? Attributes(string path)
    {
        try { return File.GetAttributes(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    private static void RejectLink(string path)
    {
        if (Attributes(path)?.HasFlag(FileAttributes.ReparsePoint) == true)
            throw new InvalidDataException($"不允许使用链接：{path}");
    }

    public static bool IsProgram(string file) =>
        Path.GetExtension(file).ToUpperInvariant() is ".EXE" or ".COM" or ".BAT";

    private static string Resolve(string root, string relative)
    {
        if (string.IsNullOrWhiteSpace(relative) || relative.Any(char.IsControl) ||
            relative.Contains('\\') || relative.Contains(':') || Path.IsPathRooted(relative))
            throw new InvalidDataException("档案需要使用正斜杠相对路径。");
        foreach (var part in relative.Split('/'))
        {
            if (part is "" or "." or ".." || part.EndsWith(' ') || part.EndsWith('.'))
                throw new InvalidDataException("不允许回退或含糊路径。");
            root = Path.Combine(root, part);
            RejectLink(root);
        }
        return root;
    }

    public static string EntryPath(string root, string entry)
    {
        if (!IsProgram(entry) || entry.Split('/').Contains(".dbgc", StringComparer.OrdinalIgnoreCase))
            throw new InvalidDataException("请指定游戏目录中的 EXE、COM 或 BAT。");
        return Resolve(Root(root), entry);
    }

    public static string? PosterPath(string root, GameProfile profile)
    {
        if (profile.Poster == null) return null;
        return Resolve(Root(root), ".dbgc/" + profile.Poster);
    }

    internal static string Archive(string root) => Resolve(Root(root), ".dbgc/game.json");

    internal static string ResourcePath(string root, string name) => Resolve(Root(root), ".dbgc/" + name);

    public static string NewResourceName(string root, string extension)
    {
        if (extension is not (".sf2" or ".sf3" or ".map")) throw new InvalidDataException("文件类型不支持。");
        var prefix = System.Text.RegularExpressions.Regex.Replace(Path.GetFileName(Root(root)), @"[^\p{L}\p{N}_-]", "_");
        return $"{prefix}-{Guid.NewGuid():N}{extension}";
    }

    public static async Task<string> ImportResourceAsync(string root, string source, bool mapper)
    {
        var extension = Path.GetExtension(source).ToLowerInvariant();
        if (mapper != (extension == ".map")) throw new InvalidDataException("请选择匹配的资源文件。");
        var name = NewResourceName(root, extension);
        var path = ResourcePath(root, name);
        using var input = File.OpenRead(source);
        if (input.Length == 0) throw new InvalidDataException("资源文件为空。");
        if (!mapper)
        {
            byte[] header = new byte[12];
            await input.ReadExactlyAsync(header);
            if (!header.AsSpan(0, 4).SequenceEqual("RIFF"u8) || !header.AsSpan(8).SequenceEqual("sfbk"u8))
                throw new InvalidDataException("不是有效的 SoundFont 文件。");
            input.Position = 0;
        }
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        try { await input.CopyToAsync(output); }
        catch { output.Dispose(); File.Delete(path); throw; }
        return name;
    }

    private static GameProfile Parse(string root, byte[] data)
    {
        var bytes = data.AsSpan();
        if (bytes.StartsWith(System.Text.Encoding.UTF8.Preamble)) bytes = bytes[3..];
        var game = JsonSerializer.Deserialize<GameProfile>(bytes, Json)
            ?? throw new InvalidDataException("档案为空。");
        if (game.SchemaVersion != 1) throw new InvalidDataException($"不支持档案版本 {game.SchemaVersion}。");
        if (game.Id == Guid.Empty || string.IsNullOrWhiteSpace(game.Title) || game.Overrides == null ||
            game.Description == null || game.Aliases == null || game.Tags == null ||
            game.Aliases.Concat(game.Tags).Any(x => x == null))
            throw new InvalidDataException("档案字段无效。");
        EntryPath(root, game.Entry);
        PosterPath(root, game);
        return game;
    }

    public static GameProfile Read(string root) => Parse(root, File.ReadAllBytes(Archive(root)));

    internal static GameProfile Write(string root, GameProfile game, GameProfile? original,
        string? posterSource = null)
    {
        var path = Archive(root);
        var folder = Path.GetDirectoryName(path)!;
        var bytes = JsonSerializer.SerializeToUtf8Bytes(game, Json);
        Parse(root, bytes);
        var temp = Path.Combine(folder, $"{Guid.NewGuid():N}.tmp");
        try
        {
            Directory.CreateDirectory(folder);
            using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
            {
                stream.Write(bytes);
                stream.Flush(true);
            }
            var verified = Parse(root, File.ReadAllBytes(temp));
            if (original != null)
            {
                if (original.Id != game.Id ||
                    !JsonSerializer.SerializeToUtf8Bytes(Read(root), Json)
                        .SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(original, Json)))
                    throw new InvalidDataException("档案已更改，请重新扫描。");
                if (File.GetAttributes(path).HasFlag(FileAttributes.ReadOnly))
                    throw new UnauthorizedAccessException();
            }
            string? imported = null;
            if (posterSource != null)
            {
                imported = PosterPath(root, verified)!;
                File.Copy(posterSource, imported, overwrite: false);
            }
            try { File.Move(temp, path, original != null); }
            catch
            {
                if (imported != null) File.Delete(imported);
                throw;
            }
            return verified;
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new IOException("游戏目录或档案只读，无法保存。请检查写入权限。", ex);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
}
