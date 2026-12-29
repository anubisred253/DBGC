using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DBGC.Core;

namespace DBGC.Desktop;

public partial class LibraryViewModel : ObservableObject, IDisposable
{
    private GameLibrary? library;
    private LocatedGame? loaded;
    private string? posterSource;
    private readonly string settings = Path.Combine(PortablePaths.Data, "machine.json");
    private record Machine(string? ExternalEmulator);
    private readonly bool isolated;

    [ObservableProperty] public partial string[] Categories { get; set; } = ["全部标签"];
    [ObservableProperty] public partial string? ActiveTag { get; set; } = "全部标签";
    public LauncherViewModel Launcher { get; } = new();
    [ObservableProperty] public partial string Folder { get; set; } = "请选择一个可写目录，用于保存 library.db";
    [ObservableProperty] public partial string Message { get; set; } = "请在游戏库管理中设置来源目录。";
    [ObservableProperty] public partial bool Opened { get; set; }
    [ObservableProperty] public partial bool Busy { get; set; }
    [ObservableProperty] public partial bool Editable { get; set; }
    [ObservableProperty] public partial bool Dirty { get; set; }
    [ObservableProperty] public partial string Query { get; set; } = "";
    [NotifyPropertyChangedFor(nameof(AllActive))]
    [ObservableProperty] public partial bool OnlyStars { get; set; }
    [NotifyPropertyChangedFor(nameof(Empty))]
    [ObservableProperty] public partial List<LibraryItem> Items { get; set; } = [];
    [ObservableProperty] public partial LibraryItem? Selected { get; set; }
    [ObservableProperty] public partial string GameTitle { get; set; } = "";
    [ObservableProperty] public partial string Entry { get; set; } = "";
    [ObservableProperty] public partial string Description { get; set; } = "";
    [ObservableProperty] public partial string Aliases { get; set; } = "";
    [ObservableProperty] public partial string Tags { get; set; } = "";
    [ObservableProperty] public partial Bitmap? Poster { get; set; }
    [ObservableProperty] public partial string StarLabel { get; set; } = "收藏";
    [ObservableProperty] public partial string Details { get; set; } = "选择一款游戏查看档案";
    [ObservableProperty] public partial List<Candidate> Pending { get; set; } = [];
    [ObservableProperty] public partial Candidate? Candidate { get; set; }
    [ObservableProperty] public partial string? Choice { get; set; }
    [ObservableProperty] public partial bool Choosing { get; set; }

    public LibraryViewModel(string? testLibrary = null)
    {
        var args = Environment.GetCommandLineArgs();
        testLibrary ??= args.Length == 3 && args[1] == "--library" ? args[2] : null;
        isolated = testLibrary != null;
        Guard(() =>
        {
            if (!isolated && File.Exists(settings))
            {
                var previous = System.Text.Json.JsonSerializer.Deserialize<Machine>(File.ReadAllText(settings));
                if (previous?.ExternalEmulator is { } path && File.Exists(Path.GetFullPath(path, PortablePaths.Root)))
                    Launcher.Emulator = Path.GetFullPath(path, PortablePaths.Root);
            }
        });
        Guard(() => Open(testLibrary ?? PortablePaths.Data));
    }

    public string Backup(string directory) => library!.Backup(directory);

    public void Remember()
    {
        if (!Opened || isolated) return;
        Directory.CreateDirectory(Path.GetDirectoryName(settings)!);
        var external = File.Exists(Launcher.Emulator) && Launcher.Emulator != LauncherViewModel.Bundled
            ? Path.GetRelativePath(PortablePaths.Root, Launcher.Emulator) : null;
        File.WriteAllText(settings, System.Text.Json.JsonSerializer.Serialize(new Machine(external)));
    }

    public void Guard(Action action)
    {
        try { action(); }
        catch (Exception ex) { Message = ex.Message; }
    }

    public void Open(string path)
    {
        var next = new GameLibrary(path, portable: !isolated);
        try { next.Items(); }
        catch { next.Dispose(); throw; }
        library?.Dispose();
        library = next;
        Opened = true;
        Folder = next.Folder;
        ReloadSources();
        Cancel();
        FilterAfterScan();
        Message = File.Exists(Launcher.Emulator) ? "已打开游戏库。可在「游戏库管理」中更新来源。"
            : "游戏库已就绪。首次运行前，请在「全局设置」中选择 DOSBox Staging。";
        Reload(refreshTags: true);
        Remember();
    }

    partial void OnQueryChanged(string value) => Guard(() => Reload(Selected?.Id));
    partial void OnOnlyStarsChanged(bool value) => Guard(() => Reload(Selected?.Id));
    partial void OnActiveTagChanged(string? value) => Guard(() => Reload(Selected?.Id));
    partial void OnCandidateChanged(Candidate? value) => Choice = value?.Entries.FirstOrDefault();
    partial void OnGameTitleChanged(string value) => DraftChanged();
    partial void OnEntryChanged(string value) => DraftChanged();
    partial void OnDescriptionChanged(string value) => DraftChanged();
    partial void OnAliasesChanged(string value) => DraftChanged();
    partial void OnTagsChanged(string value) => DraftChanged();

    private void DraftChanged()
    {
        if (!Editable) return;
        Dirty = true;
        Message = "有未保存的更改，请先保存档案或撤销。";
    }

    [RelayCommand]
    private void Discard() => Guard(() =>
    {
        Message = "已重新读取磁盘上的档案。";
        Reload(Selected?.Id);
    });

    public SettingsViewModel Settings() => new(library!, Selected!.Id, Launcher.Emulator);
    public SettingsViewModel GlobalSettings() => new(library!, null, Launcher.Emulator, layer: library!.Layer("global"));

    private void ShowPoster(string? path)
    {
        var old = Poster;
        Poster = null;
        old?.Dispose();
        if (path == null || !File.Exists(path)) return;
        using var stream = File.OpenRead(path);
        Poster = Bitmap.DecodeToWidth(stream, 320);
    }

    partial void OnSelectedChanged(LibraryItem? value)
    {
        MarkCurrent(value);
        Editing = false;
        Shots = [];
        Editable = false;
        Problem = Summary = Year = Category = Publisher = "";
        Dirty = false;
        loaded = null;
        posterSource = null;
        ShowPoster(null);
        GameTitle = value?.Title ?? "";
        Aliases = Tags = Entry = Description = "";
        Details = value == null ? "选择一款游戏查看档案" : $"{value.Root}   ·   运行 {value.Plays} 次";
        StarLabel = value?.Favorite == true ? "取消收藏" : "收藏";
        if (value == null) return;
        try
        {
            loaded = library!.Load(value.Id);
            var game = loaded.Profile;
            Year = game.Year?.ToString() ?? "";
            Publisher = game.Publisher ?? "";
            Category = game.Category ?? "";
            Summary = Caption(game);
            Details = $"{value.Plays} 次运行  ·  " + (value.LastPlayed?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "尚未运行");
            GameTitle = game.Title;
            Description = game.Description;
            Aliases = string.Join("，", game.Aliases);
            Tags = string.Join("，", game.Tags);
            Entry = game.Entry;
            Editable = true;
            if (!File.Exists(GameFiles.EntryPath(value.Root, Entry))) Problem = Message = "启动文件缺失，请编辑资料并重新指定入口。";
            try
            {
                var path = GameFiles.PosterPath(value.Root, game);
                ShowPoster(path);
                if (path != null && Poster == null) Message = "海报缺失，已显示空白符号。可在编辑资料中重新选择。";
            }
            catch { Message = "海报无法读取，已显示空白符号。"; }
            try { RefreshMedia(value.Root); }
            catch (Exception ex) { Problem = ex.Message; }
        }
        catch (Exception ex) { Problem = Message = $"档案不可用，请连接来源并更新游戏库。{ex.Message}"; }
    }

    public bool HasPoster => loaded?.Profile.Poster != null;
    public void SetPoster(string? path)
    {
        if (loaded == null || !Editable || Dirty || Busy) return;
        if (path != null) ValidateImage(path);
        var id = loaded.Profile.Id;
        library!.SetPoster(loaded, path);
        Reload(id, true);
        Message = path == null ? "已删除海报。" : "已更新海报。";
    }

    public static void ValidateImage(string path)
    {
        using var stream = File.OpenRead(path);
        using var image = Bitmap.DecodeToWidth(stream, 96);
        if (image == null) throw new InvalidDataException("图片无法读取。");
    }

    public void ChoosePoster(string path)
    {
        ValidateImage(path);
        ShowPoster(path);
        posterSource = path;
        Dirty = true;
        Message = "保存档案后将导入这张海报。";
    }

    [RelayCommand]
    private void Confirm() => Guard(() =>
    {
        if (Candidate == null || Choice == null) return;
        if (!Candidate.Entries.Contains(Choice)) throw new IOException("请先选择有效的启动文件。");
        var id = library!.Add(Candidate.Root, Choice);
        Pending = Pending.Where(x => x != Candidate).ToList();
        Candidate = Pending.FirstOrDefault();
        Choosing = Candidate != null;
        FilterAfterScan();
        Reload(id, true);
        Message = "已收录，档案保存在游戏目录的 .dbgc/game.json。";
    });

    [RelayCommand]
    private void Cancel()
    {
        Candidate = null;
        Pending = [];
        Choosing = false;
        Message = "已跳过剩余入口，下次更新时可继续选择。";
    }

    private static string[] Split(string text) =>
        text.Split([',', '，'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    [RelayCommand]
    private void Save() => Guard(() =>
    {
        if (loaded == null) return;
        var game = loaded.Profile;
        int? year = null;
        if (!string.IsNullOrWhiteSpace(Year))
        {
            if (!int.TryParse(Year, out var number) || number is < 1000 or > 9999)
                throw new InvalidDataException("年份需要四位数字。");
            year = number;
        }
        library!.Edit(loaded, GameTitle, Description,
            Aliases == string.Join("，", game.Aliases) ? game.Aliases : Split(Aliases),
            Tags == string.Join("，", game.Tags) ? game.Tags : Split(Tags),
            Entry.Replace('\\', '/'), posterSource, new GameMetadata(year, Publisher, Category));
        Message = "已保存游戏档案。";
        Reload(game.Id, true);
    });

    [RelayCommand]
    private void Star() => Guard(() =>
    {
        if (Selected == null) return;
        library!.Favorite(Selected.Id, !Selected.Favorite);
        Reload(Selected.Id);
    });

    [RelayCommand]
    private async Task Play()
    {
        if (Busy || Dirty || Selected == null) return;
        var id = Selected.Id;
        Busy = true;
        try
        {
            var game = library!.Load(id);
            if (loaded?.Root != game.Root || loaded.Profile.Entry != game.Profile.Entry ||
                loaded.Profile.DosDirectory != game.Profile.DosDirectory)
            {
                Reload(id);
                Message = "游戏目录或入口已在外部更改。请核对更新后的档案，再点击运行。";
                return;
            }
            if (!File.Exists(GameFiles.EntryPath(game.Root, game.Profile.Entry)))
            {
                Message = $"启动文件缺失或不可访问（{game.Profile.Entry}）。请重新选择启动文件并保存档案。";
                return;
            }
            Message = "正在运行已保存的入口，游戏可能写回存档。";
            var start = DateTimeOffset.UtcNow;
            var effective = library.Resolve(game);
            await Launcher.LaunchGameAsync(game with { Profile = game.Profile with { Overrides = effective.Values } });
            Message = Launcher.Status;
            if (Launcher.ExitCode is int code)
            {
                library.Record(id, start, code);
                Reload(id);
            }
        }
        catch (Exception ex) { Message = ex.Message; }
        finally { Busy = false; }
    }

    public void Dispose()
    {
        Poster?.Dispose();
        library?.Dispose();
    }
}
