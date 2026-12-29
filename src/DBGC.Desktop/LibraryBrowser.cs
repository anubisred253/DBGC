using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DBGC.Core;

namespace DBGC.Desktop;

public partial class LibraryWindow
{
    private sealed record Layout(int X, int Y, double Width, double Height, bool Compact, double Size, int Sort, double NameWidth = 234);
    private string LayoutFile => Path.Combine(Environment.GetCommandLineArgs().Contains("--library") ?
        vm.Folder : PortablePaths.Data, "layout.json");

    private void InitBrowser()
    {
        AddHandler(KeyDownEvent, Shortcuts, RoutingStrategies.Tunnel);
        try
        {
            if (File.Exists(LayoutFile) && JsonSerializer.Deserialize<Layout>(File.ReadAllText(LayoutFile)) is { } p)
            {
                vm.NameWidth = new(Math.Clamp(p.NameWidth, 112, 540));
                vm.Compact = p.Compact;
                vm.CoverSize = Math.Clamp(p.Size, 118, 238);
                vm.SortIndex = Math.Clamp(p.Sort, 0, vm.Sorts.Length - 1);
                var pos = new PixelPoint(p.X, p.Y);
                if (Screens.ScreenFromPoint(pos) is { } screen)
                {
                    var area = screen.WorkingArea;
                    Width = Math.Clamp(p.Width, MinWidth, Math.Max(MinWidth, area.Width / screen.Scaling));
                    Height = Math.Clamp(p.Height, MinHeight, Math.Max(MinHeight, area.Height / screen.Scaling));
                    WindowStartupLocation = WindowStartupLocation.Manual;
                    Position = new(Math.Clamp(p.X, area.X, Math.Max(area.X, area.Right-(int)(Width*screen.Scaling))),
                        Math.Clamp(p.Y, area.Y, Math.Max(area.Y, area.Bottom-(int)(Height*screen.Scaling))));
                }
            }
        }
        catch (Exception) { vm.Message = "无法恢复上次布局，使用默认布局。"; }
        Closing += (_, e) =>
        {
            if (vm.Busy || vm.Dirty || !vm.Opened) return;
            try
            {
                var layout = new Layout(Position.X, Position.Y, Width, Height, vm.Compact, vm.CoverSize, vm.SortIndex, vm.NameWidth.Value);
                File.WriteAllText(LayoutFile, JsonSerializer.Serialize(layout));
            }
            catch (Exception ex) { Debug.WriteLine(ex); }
        };
        vm.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(vm.Selected)) DetailScroll.ScrollToHome();
            if (e.PropertyName is nameof(vm.Rows) or nameof(vm.Compact) or nameof(vm.Selected))
                Dispatcher.UIThread.Post(Reveal, DispatcherPriority.Loaded);
        };
    }
    private void Reveal()
    {
        if (vm.Selected is not { } item) return;
        if (vm.Compact) Table.ScrollIntoView(item);
        else
        {
            var row = vm.Rows.FirstOrDefault(r => r.Any(c => c.Game.Id == item.Id));
            if (row != null) Wall.ScrollIntoView(row);
        }
    }
    private void WallResized(object? sender, SizeChangedEventArgs e)
    {
        vm.ResizeWall(e.NewSize.Width - 18);
        if (e.NewSize.Width >= 340 && vm.NameWidth.Value > e.NewSize.Width - 208)
            vm.NameWidth = new(e.NewSize.Width - 208);
    }
    private void ListMode(object? sender, RoutedEventArgs e) => vm.Compact = true;
    private void WallMode(object? sender, RoutedEventArgs e) => vm.Compact = false;
    private void Edit(object? sender, RoutedEventArgs e)
    {
        vm.Editing = true;
        DetailScroll.ScrollToHome();
    }

    private async void SelectCard(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control { DataContext: Cover card } control || vm.Dirty || vm.Busy || vm.Choosing) return;
        var sameGame = vm.Selected?.Id == card.Game.Id;
        vm.Selected = card.Game;
        if (e.ClickCount == 2 && sameGame && vm.Editable && e.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
            await vm.PlayCommand.ExecuteAsync(null);
    }

    private async void Shortcuts(object? sender, KeyEventArgs e)
    {
        if (Layers.IsVisible)
        {
            if (e.Key == Key.Escape && e.Source is not ComboBox { IsDropDownOpen: true })
            {
                DismissLayer();
                e.Handled = true;
            }
            return;
        }
        if (vm.Busy || vm.Choosing || vm.Dirty || vm.Editing) return;
        if (e.Key == Key.F && (e.KeyModifiers & (KeyModifiers.Control | KeyModifiers.Meta)) != 0)
        {
            Search.Focus();
            Search.SelectAll();
            e.Handled = true;
        }
        if (e.Source is not Visual v || !Browser.IsVisualAncestorOf(v)) return;
        if (!vm.Compact && e.Key == Key.Space && v is Control { DataContext: Cover focused })
        {
            vm.Selected = focused.Game;
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Enter && vm.Editable)
        {
            e.Handled = true;
            await vm.PlayCommand.ExecuteAsync(null);
        }
        if (vm.Compact || vm.Rows.Length == 0) return;
        int columns = vm.Rows[0].Length;
        int delta = e.Key switch { Key.Left => -1, Key.Right => 1, Key.Up => -columns, Key.Down => columns, _ => 0 };
        if (delta == 0) return;
        e.Handled = true;
        vm.Selected = vm.Items[Math.Clamp(vm.Items.IndexOf(vm.Selected!) + delta, 0, vm.Items.Count - 1)];
    }

    private void GameMenu(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control control || vm.Busy || vm.Dirty || vm.Choosing) return;
        vm.Selected = control.DataContext is Cover card ? card.Game : control.DataContext as LibraryItem;
        if (vm.Selected == null) return;
        var run = new MenuItem { Header = "运行游戏", Command = vm.PlayCommand, IsEnabled = vm.Editable };
        var settings = new MenuItem { Header = "运行设置", IsEnabled = vm.Editable };
        settings.Click += Settings;
        var edit = new MenuItem { Header = "编辑资料", IsEnabled = vm.Editable };
        edit.Click += Edit;
        var folder = new MenuItem { Header = "打开目录" };
        folder.Click += OpenFolder;
        var menu = new ContextMenu { ItemsSource = new[] { run, settings, edit, folder,
            new MenuItem { Header = vm.StarLabel, Command = vm.StarCommand }, PosterAction(), DeletePosterAction() } };
        menu.Open(control);
        e.Handled = true;
    }

    private static void OpenLocal(string path) =>
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    private void OpenFolder(object? sender, RoutedEventArgs e) =>
        vm.Guard(() => OpenLocal(GameFiles.Root(vm.Selected!.Root)));
    private void OpenMedia(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: MediaFile media } && vm.Selected is { } item)
            vm.Guard(() => OpenLocal(GameMedia.Resolve(item.Root, media.Name, media.Manual)));
    }
    private MenuItem PosterAction()
    {
        var item = new MenuItem { Header = vm.HasPoster ? "更换海报" : "添加海报", IsEnabled = vm.Editable };
        item.Click += async (_, _) => await Browse(true);
        return item;
    }
    private MenuItem DeletePosterAction()
    {
        var item = new MenuItem { Header = "删除海报", IsEnabled = vm.Editable && vm.HasPoster };
        item.Click += (_, _) => vm.Guard(() => vm.SetPoster(null));
        return item;
    }

    private void PosterMenu(object? sender, ContextRequestedEventArgs e)
    {
        new ContextMenu { ItemsSource = new[] { PosterAction(), DeletePosterAction() } }.Open(DetailPoster);
        e.Handled = true;
    }

    private async void PickDetailPoster(object? sender, TappedEventArgs e)
    {
        if (vm.Editable) await Browse(true);
    }

    private void ShotMenu(object? sender, ContextRequestedEventArgs e)
    {
        if (sender is not Control { DataContext: MediaFile shot } target || vm.Selected is not { } game) return;
        var change = new MenuItem { Header = "更换截图" };
        change.Click += ImportShot;
        var remove = new MenuItem { Header = "删除截图" };
        remove.Click += (_, _) => vm.Guard(() =>
        {
            File.Delete(GameMedia.Resolve(game.Root, shot.Name, false));
            vm.RefreshMedia(game.Root);
            vm.Message = "已删除截图。";
        });
        new ContextMenu { ItemsSource = new[] { change, remove } }.Open(target);
        e.Handled = true;
    }

    private async void ImportShot(object? sender, RoutedEventArgs e)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new()
            {
                Title = "选择截图", AllowMultiple = false,
                FileTypeFilter = [new FilePickerFileType("截图") { Patterns = ["*.png","*.jpg","*.jpeg"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) await SaveShot(path);
        }
        catch (Exception ex) { vm.Message = ex.Message; }
    }

    private async Task SaveShot(string path)
    {
        if (vm.Selected is not { } item || !vm.Editable || vm.Busy) return;
        vm.Busy = true;
        try
        {
            LibraryViewModel.ValidateImage(path);
            await GameMedia.ImportAsync(item.Root, path, false);
            vm.RefreshMedia(item.Root);
            vm.Message = "已更新截图。";
        }
        catch (Exception ex) { vm.Message = ex.Message; }
        finally { vm.Busy = false; }
    }
}
