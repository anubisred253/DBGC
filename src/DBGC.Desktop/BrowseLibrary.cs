using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DBGC.Core;

namespace DBGC.Desktop;

public sealed partial class Cover(LibraryItem item, string? path, string subtitle, int width) : ObservableObject
{
    public LibraryItem Game => item;
    public string? Path => path;
    public string Subtitle => subtitle;
    public int Width => width;
    public double Height => (width - 18) * 4d / 3 + 10;
    [ObservableProperty] public partial bool Current { get; set; }
}

public sealed record MediaFile(string File, bool Manual)
{
    public string Name => Path.GetFileName(File);
}

public partial class LibraryViewModel
{
    private readonly Dictionary<Guid, GameProfile> catalog = [];
    private CancellationTokenSource? scanSource;
    [ObservableProperty] public partial Avalonia.Controls.GridLength NameWidth { get; set; } = new(234);
    private List<LibraryItem>? wallItems;
    private int wallTile, wallColumns;
    private double viewport = 640;
    private Cover? current;
    [ObservableProperty] public partial string Year { get; set; } = "";
    [ObservableProperty] public partial string Publisher { get; set; } = "";
    [ObservableProperty] public partial string Category { get; set; } = "";
    [ObservableProperty] public partial string Summary { get; set; } = "";
    [ObservableProperty] public partial string Problem { get; set; } = "";
    [ObservableProperty] public partial string[] Genres { get; set; } = ["全部类型"];
    [ObservableProperty] public partial string? Genre { get; set; } = "全部类型";
    [NotifyPropertyChangedFor(nameof(AllActive))]
    [ObservableProperty] public partial bool Recent { get; set; }
    [ObservableProperty] public partial bool Compact { get; set; }
    [ObservableProperty] public partial bool Editing { get; set; }
    [ObservableProperty] public partial bool Scanning { get; set; }
    [ObservableProperty] public partial int SortIndex { get; set; }
    public bool Empty => Items.Count == 0;
    public bool NoGames => Total == 0;
    public bool AllActive => !Recent && !OnlyStars;
    public string EmptyText => NoGames ? "游戏库还是空的" : "没有符合条件的游戏";
    [NotifyPropertyChangedFor(nameof(NoGames), nameof(EmptyText))]
    [ObservableProperty] public partial int Total { get; set; }
    [ObservableProperty] public partial int StarCount { get; set; }
    [ObservableProperty] public partial string Heading { get; set; } = "全部游戏";
    [ObservableProperty] public partial double CoverSize { get; set; } = 166;
    [ObservableProperty] public partial Cover[][] Rows { get; set; } = [];
    [NotifyPropertyChangedFor(nameof(HasShot))]
    [ObservableProperty] public partial MediaFile[] Shots { get; set; } = [];
    public bool HasShot => Shots.Length != 0;
    public string[] Sorts { get; } = ["名称排序", "最近运行", "发行年份", "运行次数"];
    partial void OnYearChanged(string value) => DraftChanged();
    partial void OnPublisherChanged(string value) => DraftChanged();
    partial void OnCategoryChanged(string value) => DraftChanged();
    partial void OnGenreChanged(string? value) => Guard(() => Reload(Selected?.Id));
    partial void OnRecentChanged(bool value) => Guard(() => Reload(Selected?.Id));
    partial void OnSortIndexChanged(int value) => Guard(() => Reload(Selected?.Id));
    partial void OnCoverSizeChanged(double value) => ResizeWall(viewport);

    public void ResizeWall(double width)
    {
        if (width < 100) return;
        viewport = width;
        int columns = Math.Max(1, (int)(width / Math.Max(110, CoverSize)));
        int tile = (int)(width / columns);
        if (wallItems == Items && tile == wallTile && columns == wallColumns) return;
        (wallItems, wallTile, wallColumns) = (Items, tile, columns);
        Rows = Items.Select(item =>
        {
            var p = catalog.GetValueOrDefault(item.Id);
            string? path = p?.Poster == null ? null : Path.Combine(item.Root, ".dbgc", p.Poster);
            return new Cover(item, path, p == null ? "路径失效" : Caption(p), tile);
        }).Chunk(columns).ToArray();
        MarkCurrent(Selected);
    }

    private static string Caption(GameProfile game)
    {
        var parts = new[] { game.Year?.ToString(), game.Category, game.Publisher }
            .Where(s => !string.IsNullOrWhiteSpace(s));
        return string.Join("  ·  ", parts);
    }

    private void MarkCurrent(LibraryItem? item)
    {
        if (current != null) current.Current = false;
        current = item == null ? null : Rows.SelectMany(r => r).FirstOrDefault(c => c.Game.Id == item.Id);
        if (current != null) current.Current = true;
    }

    [RelayCommand]
    private void Filter(string mode)
    {
        if (Dirty || Busy) return;
        Query = "";
        ActiveTag = "全部标签";
        Genre = "全部类型";
        OnlyStars = mode == "stars";
        Recent = mode == "recent";
        if (Recent) SortIndex = 1;
    }

    private void Reload(Guid? select = null, bool refreshTags = false, bool cached = false)
    {
        if (library == null || refreshing) return;
        refreshing = true;
        try
        {
            var all = library.Items();
            Total = all.Count;
            StarCount = all.Count(x => x.Favorite);
            if (refreshTags)
            {
                var tag = ActiveTag;
                var genre = Genre;
                if (!cached) catalog.Clear();
                foreach (var item in all)
                {
                    if (cached) continue;
                    try
                    {
                        var p = GameFiles.Read(item.Root);
                        if (p.Id == item.Id) catalog[item.Id] = p;
                    }
                    catch (Exception) { /* Keep offline entries available for relocation. */ }
                }
                Categories = ["全部标签", .. catalog.Values.SelectMany(p => p.Tags).Distinct().Order()];
                Genres = ["全部类型", .. catalog.Values.Select(p => p.Category ?? "").Where(c => c.Length > 0).Distinct().Order()];
                ActiveTag = tag != null && Categories.Contains(tag) ? tag : Categories[0];
                Genre = genre != null && Genres.Contains(genre) ? genre : Genres[0];
            }
            Heading = Recent ? "最近运行" : OnlyStars ? "我的收藏" : "全部游戏";
            var matches = all.Where(x => (!OnlyStars || x.Favorite) && (!Recent || x.Plays > 0) &&
                x.Search.Contains(Query.Trim(), StringComparison.OrdinalIgnoreCase) &&
                (Genre is null or "全部类型" || catalog.GetValueOrDefault(x.Id)?.Category == Genre) &&
                (ActiveTag is null or "全部标签" || catalog.GetValueOrDefault(x.Id)?.Tags.Contains(ActiveTag) == true));
            Selected = null;
            Items = (SortIndex switch
            {
                1 => matches.OrderByDescending(x => x.LastPlayed),
                2 => matches.OrderByDescending(x => catalog.GetValueOrDefault(x.Id)?.Year),
                3 => matches.OrderByDescending(x => x.Plays),
                _ => matches
            }).ToList();
            ResizeWall(viewport);
            Selected = Items.FirstOrDefault(x => x.Id == select) ?? Items.FirstOrDefault();
        }
        finally { refreshing = false; }
    }
    private bool refreshing;

    public void RefreshMedia(string root)
    {
        Shots = GameMedia.List(root, false).Take(1).Select(f => new MediaFile(f, false)).ToArray();

    }

    [RelayCommand]
    private void StopScan() => scanSource?.Cancel();

    [ObservableProperty] public partial string[] Sources { get; set; } = [];
    [ObservableProperty] public partial string? CurrentSource { get; set; }
    public string DefaultSource => isolated ? Folder : PortablePaths.Games;
    public string DatabasePath => Path.Combine(Folder, "library.db");

    private void ReloadSources()
    {
        var selected = CurrentSource;
        Sources = library!.Sources();
        CurrentSource = Sources.FirstOrDefault(s => s == selected) ?? Sources.FirstOrDefault();
    }

    public void AddSource(string path)
    {
        if (Busy || Choosing) return;
        library!.AddSource(path);
        ReloadSources();
        CurrentSource = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        Message = "已添加来源。点击「更新游戏库」以收录游戏。";
    }

    public void RemoveSource(string path)
    {
        if (Busy || Choosing) return;
        library!.RemoveSource(path);
        ReloadSources();
        Reload(Selected?.Id, true);
        Message = "已移除来源。游戏、档案与存档均保留。";
    }

    public void RestoreBackup(string file)
    {
        if (Busy || Choosing) return;
        var backup = library!.RestoreActive(file);
        ReloadSources();
        FilterAfterScan();
        Reload(refreshTags: true);
        Message = $"已恢复数据库，恢复前的副本位于 {backup}";
    }

    public async Task UpdateLibrary(bool rebuild = false)
    {
        if (library == null || Busy || Dirty || Choosing) return;
        if (Sources.Length == 0) { Message = "请先添加来源目录。"; return; }
        Busy = Scanning = true;
        using var source = scanSource = new();
        var selected = Selected?.Id;
        Message = rebuild ? "正在重建索引…" : "正在更新游戏库…";
        try
        {
            var progress = new Progress<string>(status =>
            {
                if (scanSource == source) Message = status;
            });
            var folder = library.Folder;
            var result = await Task.Run(() =>
            {
                using var worker = new GameLibrary(folder, portable: !isolated);
                return worker.UpdateIndex(rebuild, source.Token, progress);
            }, source.Token);
            Pending = result.Pending;
            Candidate = Pending.FirstOrDefault();
            Choosing = Candidate != null;
            FilterAfterScan();
            Reload(selected, true);
            Message = $"{(rebuild ? "重建" : "更新")}完成 · 新增 {result.Added} · 移动 {result.Moved} · 移出索引 {result.Removed} · 待选入口 {Pending.Count}";
            if (result.Issues.Count > 0) Message += Environment.NewLine + string.Join(Environment.NewLine, result.Issues);
        }
        catch (OperationCanceledException) { Message = "已取消，索引未提交。已生成的档案将在下次更新时读取。"; }
        catch (Exception ex) { Message = $"更新失败：{ex.Message}"; }
        finally { scanSource = null; Busy = Scanning = false; }
    }

    private void FilterAfterScan()
    {
        Query = "";
        OnlyStars = Recent = false;
        ActiveTag = "全部标签";
        Genre = "全部类型";
    }
}
