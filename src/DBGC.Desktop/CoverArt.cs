using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.VisualTree;

namespace DBGC.Desktop;

// A recycled row may change games while a thumbnail is decoding.
public sealed class Thumbnail : Image
{
    public static readonly StyledProperty<string?> FileProperty = AvaloniaProperty.Register<Thumbnail, string?>(nameof(File));
    public string? File { get => GetValue(FileProperty); set => SetValue(FileProperty, value); }
    private static readonly SemaphoreSlim Slots = new(3);
    private int generation;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Load(File);
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Load(null);
        base.OnDetachedFromVisualTree(e);
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == FileProperty && this.IsAttachedToVisualTree()) Load(File);
    }
    // UI-thread cache keeps decoded images alive while virtual rows regroup.
    private sealed class Artwork(Bitmap bitmap)
    {
        public Bitmap Image { get; } = bitmap;
        public int Users;
        public long Used;
    }

    private static readonly Dictionary<(string, DateTime), Artwork> Cache = [];
    private static long clock;
    private Artwork? shown;
    private void Show(Artwork? art)
    {
        if (art != null) { art.Users++; art.Used = ++clock; }
        if (shown != null) shown.Users--;
        shown = art;
        Source = art?.Image;
        if (Cache.Count <= 96) return;
        var stale = Cache.Where(pair => pair.Value.Users == 0).OrderBy(pair => pair.Value.Used).FirstOrDefault();
        if (stale.Value != null && Cache.Remove(stale.Key)) stale.Value.Image.Dispose();
    }

    private async void Load(string? path)
    {
        int ticket = ++generation;
        if (path == null) { Show(null); return; }
        try
        {
            var key = (path, System.IO.File.GetLastWriteTimeUtc(path));
            if (Cache.TryGetValue(key, out var hit)) { Show(hit); return; }
            Show(null);
            await Slots.WaitAsync();
            try
            {
                if (ticket != generation) return;
                if (Cache.TryGetValue(key, out hit)) { Show(hit); return; }
                var image = await Task.Run(() =>
                {
                    using var stream = System.IO.File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
                    return Bitmap.DecodeToWidth(stream, 360);
                });
                if (ticket != generation) { image.Dispose(); return; }
                if (!Cache.TryGetValue(key, out hit)) Cache[key] = hit = new Artwork(image);
                else image.Dispose();
                Show(hit);
            }
            finally { Slots.Release(); }
        }
        catch (Exception) { if (ticket == generation) Show(null); }
    }
}
