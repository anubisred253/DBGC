using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using System.Diagnostics;

namespace DBGC.Desktop;

public partial class LibraryManager : UserControl
{
    public LibraryManager() => InitializeComponent();
    private LibraryWindow Host => (LibraryWindow)TopLevel.GetTopLevel(this)!;
    private LibraryViewModel Vm => (LibraryViewModel)DataContext!;

    private void ClosePanel(object? sender, RoutedEventArgs e) => Host.DismissLayer();

    private Task<bool> Confirm(string title, string message, string action)
    {
        var cancel = new Button { Content = "取消" };
        var yes = new Button { Content = action };
        yes.Classes.Add("primary");
        cancel.Click += (_, _) => Host.DismissLayer();
        yes.Click += (_, _) => Host.DismissLayer(true);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
            Spacing = 10, Children = { cancel, yes } };
        var heading = new TextBlock { Text = title, FontSize = 19, FontWeight = FontWeight.Bold };
        DockPanel.SetDock(heading, Dock.Top);
        DockPanel.SetDock(buttons, Dock.Bottom);
        return Host.ShowLayer(new DockPanel
        {
            Margin = new(24), Children = { heading, buttons, new ScrollViewer { Margin = new(0,16),
                Content = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap } } }
        }, 480, 250);
    }

    private async void AddSource(object? sender, RoutedEventArgs e)
    {
        try
        {
            var folders = await Host.StorageProvider.OpenFolderPickerAsync(new()
                { Title = "选择包含游戏子目录的来源", AllowMultiple = true });
            var errors = new List<string>();
            foreach (var folder in folders)
            {
                if (folder.TryGetLocalPath() is not { } path) continue;
                try { Vm.AddSource(path); }
                catch (Exception ex) { errors.Add($"{path}：{ex.Message}"); }
            }
            if (errors.Count != 0) Vm.Message = string.Join(Environment.NewLine, errors);
        }
        catch (Exception ex) { Vm.Message = ex.Message; }
    }

    private void DefaultSource(object? sender, RoutedEventArgs e) => Vm.Guard(() =>
    {
        var path = Directory.CreateDirectory(Vm.DefaultSource).FullName;
        if (Vm.Sources.Contains(path)) Vm.CurrentSource = path;
        else Vm.AddSource(path);
    });

    private void OpenSource(object? sender, RoutedEventArgs e) => Vm.Guard(() =>
    {
        if (Vm.CurrentSource is not { } path || !Directory.Exists(path)) throw new IOException("目录离线或不可用。");
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
    });

    private async void RemoveSource(object? sender, RoutedEventArgs e)
    {
        if (Vm.CurrentSource is { } path && await Confirm("移除游戏来源", $"{path}\n\n该目录中的游戏将从海报墙移出。文件、收藏、运行历史和存档均保留。", "移除目录"))
            Vm.Guard(() => Vm.RemoveSource(path));
    }

    private async void Backup(object? sender, RoutedEventArgs e)
    {
        try
        {
            var folders = await Host.StorageProvider.OpenFolderPickerAsync(new() { Title = "保存数据库备份" });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
                Vm.Message = $"备份已保存至 {Vm.Backup(path)}";
        }
        catch (Exception ex) { Vm.Message = ex.Message; }
    }

    private async void Restore(object? sender, RoutedEventArgs e)
    {
        try
        {
            var files = await Host.StorageProvider.OpenFilePickerAsync(new()
            {
                Title = "选择数据库备份",
                FileTypeFilter = [new FilePickerFileType("DBGC 数据库备份") { Patterns = ["*.bak"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path &&
                await Confirm("恢复数据库", $"{path}\n\n恢复会替换当前来源、索引、收藏、历史和设置。替换前自动保存当前数据库副本。", "恢复"))
                Vm.RestoreBackup(path);
        }
        catch (Exception ex) { Vm.Message = ex.Message; }
    }

    private async void Rebuild(object? sender, RoutedEventArgs e)
    {
        if (await Confirm("重建索引", "从可用目录的 .dbgc 档案重建索引，保留收藏、运行历史和设置。没有档案的新游戏请用「更新游戏库」收录。", "重建索引"))
            await Vm.UpdateLibrary(rebuild: true);
    }

    private async void Update(object? sender, RoutedEventArgs e) => await Vm.UpdateLibrary();
}
