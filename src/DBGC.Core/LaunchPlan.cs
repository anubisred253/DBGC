using System.Collections.Immutable;
using System.Text.RegularExpressions;

namespace DBGC.Core;

public sealed class LaunchPlan
{
    public string Emulator { get; }
    public string Root { get; }
    public string Entry { get; }
    public string? DosDirectory { get; }
    public string WorkingDirectory { get; }
    public string Config { get; }
    public string ConfigPath { get; }
    public ImmutableArray<string> Arguments { get; }
    public string Warning => "游戏可能将存档写回所选目录。";

    private LaunchPlan(string emulator, string root, string relative, string cache, string settings, bool mapper = false,
        string? dosDirectory = null)
    {
        Emulator = emulator;
        Root = root;
        Entry = relative;
        WorkingDirectory = Path.GetDirectoryName(Path.Combine(root, relative))!;
        ConfigPath = Path.Combine(cache, $"{Guid.NewGuid():N}.conf");
        Arguments = ["--noprimaryconf", "--nolocalconf", "--conf", ConfigPath];
        if (mapper)
        {
            Arguments = [.. Arguments, "--startmapper"];
            Config = settings + "[autoexec]\r\nexit\r\n";
            return;
        }

        var directory = Path.GetDirectoryName(relative);
        var file = Path.GetFileName(relative);
        // AUTOEXEC passes through a DOS code page. For Unicode roots the host
        // process starts in the game folder, and DOS still changes to the entry.
        var mount = root;
        DosDirectory = DosMount.Normalize(dosDirectory);
        if (DosDirectory != null)
        {
            WorkingDirectory = Path.Combine(cache, $"drive-{Path.GetFileNameWithoutExtension(ConfigPath)}");
            directory = string.IsNullOrEmpty(directory) ? DosDirectory : DosDirectory + "/" + directory;
            mount = ".";
        }
        else if (root.Any(c => c > 127))
        {
            WorkingDirectory = root;
            mount = ".";
        }
        var lines = new List<string> { "[autoexec]", $"mount c \"{mount}\"", "c:" };
        if (!string.IsNullOrEmpty(directory))
            lines.Add(@"cd \" + directory.Replace('/', '\\'));
        lines.Add(file.EndsWith(".bat", StringComparison.OrdinalIgnoreCase) ? $"call {file}" : file);
        lines.Add("exit");
        Config = settings + string.Join("\r\n", lines) + "\r\n";
    }

    public LaunchPlan Mapper(string name)
    {
        var path = GameFiles.ResourcePath(Root, name);
        if (!Regex.IsMatch(name, @"\A[\p{L}\p{N}_-]+\.map\z"))
            throw new InvalidDataException("需要游戏专用的 .map 文件。");
        return new LaunchPlan(Emulator, Root, Entry, Path.GetDirectoryName(ConfigPath)!,
            $"[sdl]\r\nmapperfile = {path}\r\n", true);
    }

    public static LaunchPlan Create(string emulator, string root, string entry, string cache,
        ParameterSchema? schema = null, IReadOnlyDictionary<string, System.Text.Json.JsonElement>? overrides = null,
        string? dosDirectory = null)
    {
        if (!Path.IsPathFullyQualified(emulator) || !File.Exists(emulator))
            throw new FileNotFoundException("找不到模拟器，请重新选择 DOSBox Staging。");
        if (!Path.IsPathFullyQualified(root) || !Directory.Exists(root))
            throw new DirectoryNotFoundException("找不到游戏目录，请重新选择。");
        root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(root));
        if (Path.GetPathRoot(root) == root || root.IndexOfAny("\"%\r\n&|<>^".ToCharArray()) >= 0)
            throw new ArgumentException("请选择单个游戏目录，避免磁盘根目录或 DOS 特殊字符。");
        if (string.IsNullOrWhiteSpace(entry))
            throw new ArgumentException("请选择启动文件。");

        var path = Path.GetFullPath(entry, root);
        var relative = Path.GetRelativePath(root, path);
        var parts = relative.Split(Path.DirectorySeparatorChar);
        if (Path.IsPathRooted(relative) || parts[0] == "..")
            throw new ArgumentException("启动文件必须位于所选游戏目录内。");
        if (Path.GetExtension(path).ToUpperInvariant() is not (".EXE" or ".COM" or ".BAT"))
            throw new ArgumentException("请选择 EXE、COM 或 BAT 文件。");
        if (!File.Exists(path))
            throw new FileNotFoundException("找不到启动文件，请重新选择。");

        var current = root;
        foreach (var part in parts)
        {
            if (!Regex.IsMatch(part, @"\A[A-Za-z0-9_~-]{1,8}(\.[A-Za-z0-9_~-]{1,3})?\z"))
                throw new ArgumentException("暂无法映射此 DOS 路径，请选择使用英文 8.3 短文件名的入口和子目录。");
            current = Path.Combine(current, part);
            if (File.GetAttributes(current).HasFlag(FileAttributes.ReparsePoint))
                throw new ArgumentException("启动路径包含链接，请直接选择实际游戏目录。");
        }
        var settings = overrides == null ? "" : (schema ?? ParameterSchema.Load()).Serialize(overrides, root);
        return new LaunchPlan(emulator, root, relative, Path.GetFullPath(cache), settings, dosDirectory: dosDirectory);
    }
}
