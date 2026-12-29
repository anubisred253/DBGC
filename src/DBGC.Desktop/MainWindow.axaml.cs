using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using System.Diagnostics;

namespace DBGC.Desktop;

public partial class MainWindow : Window
{
    private readonly LauncherViewModel vm;

    public MainWindow() : this(new LauncherViewModel()) { }

    public MainWindow(LauncherViewModel launcher)
    {
        vm = launcher;
        InitializeComponent();
        DataContext = vm;
        Closing += (_, e) =>
        {
            if (!vm.Busy) return;
            e.Cancel = true;
            vm.Status = "请先退出模拟器，再关闭 DBGC。";
        };
    }

    private async void PickRoot(object? sender, RoutedEventArgs e)
    {
        try
        {
            var items = await StorageProvider.OpenFolderPickerAsync(new() { Title = "选择游戏目录" });
            if (items.FirstOrDefault()?.TryGetLocalPath() is { } path) vm.Root = path;
        }
        catch (Exception ex) { vm.Status = ex.Message; }
    }

    private async void PickEmulator(object? sender, RoutedEventArgs e) => await PickFile(true);
    private async void PickEntry(object? sender, RoutedEventArgs e) => await PickFile(false);

    private async Task PickFile(bool emulator)
    {
        try
        {
            var folder = emulator ? Path.GetDirectoryName(vm.Emulator) : vm.Root;
            var items = await StorageProvider.OpenFilePickerAsync(new()
            {
                Title = emulator ? "选择 DOSBox Staging" : "选择游戏启动文件",
                SuggestedStartLocation = Directory.Exists(folder)
                    ? await StorageProvider.TryGetFolderFromPathAsync(folder) : null,
                FileTypeFilter = emulator ? null : [new FilePickerFileType("DOS") { Patterns = ["*.exe", "*.com", "*.bat", "*.EXE", "*.COM", "*.BAT"] }]
            });
            if (items.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
            if (emulator)
            {
                if (OperatingSystem.IsMacOS() && path.EndsWith(".app", StringComparison.OrdinalIgnoreCase))
                {
                    var bin = Path.Combine(path, "Contents", "MacOS");
                    path = new[] { "dosbox", "dosbox-staging" }.Select(n => Path.Combine(bin, n))
                        .FirstOrDefault(File.Exists) ?? throw new IOException("未找到 Staging，请指定应用包 Contents/MacOS 中的可执行文件。");
                }
                vm.Emulator = path;
            }
            else
            {
                if (vm.Root.Length == 0) vm.Root = Path.GetDirectoryName(path)!;
                vm.Entry = Path.GetRelativePath(vm.Root, path);
            }
        }
        catch (Exception ex) { vm.Status = ex.Message; }
    }

    private void OpenLog(object? sender, RoutedEventArgs e)
    {
        if (vm.LastLog is not { } path) return;
        try { Process.Start(new ProcessStartInfo(path) { UseShellExecute = true }); }
        catch (Exception ex) { vm.Status = $"无法打开日志。{ex.Message}"; }
    }
}
