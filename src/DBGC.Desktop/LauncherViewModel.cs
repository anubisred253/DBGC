using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DBGC.Core;

namespace DBGC.Desktop;

public partial class LauncherViewModel : ObservableObject
{
    private readonly StagingRunner runner = new();
    private readonly string cache = PortablePaths.Cache;
    private static readonly string Sample = Path.Combine(AppContext.BaseDirectory, "Sample", "PROBE.BAT");
    private LaunchPlan? plan;
    public int? ExitCode { get; private set; }
    public Func<int>? DisplayCount { get; set; }

    public async Task LaunchGameAsync(LocatedGame game)
    {
        if (DisplayCount?.Invoke() is > 0 and var count &&
            game.Profile.Overrides.TryGetValue("sdl.display", out var display) &&
            display.ValueKind == System.Text.Json.JsonValueKind.Number && display.TryGetInt32(out var index) && index >= count)
            throw new IOException($"未检测到显示器 {index}，请在运行设置中重新选择显示器。");
        Root = game.Root;
        Entry = game.Profile.Entry;
        Refresh(game.Profile);
        if (!Ready) throw new IOException(Status);
        await RunAsync();
    }

    public bool HasSample => File.Exists(Sample);
    [ObservableProperty] public partial string Emulator { get; set; } = "";
    [ObservableProperty] public partial string Root { get; set; } = "";
    [ObservableProperty] public partial string Entry { get; set; } = "";
    [ObservableProperty] public partial string Preview { get; set; } = "";
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial string? LastLog { get; set; }
    [ObservableProperty] public partial bool Busy { get; set; }
    [ObservableProperty] public partial bool Ready { get; set; }
    [ObservableProperty] public partial string RunLabel { get; set; } = "运行游戏";

    internal static string Bundled => OperatingSystem.IsMacOS()
        ? Path.Combine(PortablePaths.Root, "Emulators", "Staging", "DOSBox Staging.app", "Contents", "MacOS", "dosbox")
        : Path.Combine(AppContext.BaseDirectory, "Emulators", "Staging", OperatingSystem.IsWindows() ? "dosbox.exe" : "dosbox");

    public LauncherViewModel()
    {
        if (File.Exists(Bundled)) Emulator = Bundled;
        Refresh();
    }

    partial void OnEmulatorChanged(string value) => Refresh();
    partial void OnEntryChanged(string value) => Refresh();
    partial void OnRootChanged(string value)
    {
        Entry = "";
        Refresh();
    }

    private void Refresh(GameProfile? profile = null)
    {
        plan = null;
        Preview = "";
        Ready = false;
        try
        {
            if (Emulator.Length == 0) { Status = "请在「启动工具」中选择 DOSBox Staging。"; return; }
            if (File.Exists(Emulator) && Root.Length == 0) { Status = "请选择游戏目录或载入测试样本。"; return; }
            plan = LaunchPlan.Create(Emulator, Root, Entry, cache, overrides: profile?.Overrides,
                dosDirectory: profile?.DosDirectory);
            Preview = plan.Config;
            Ready = true;
            Status = plan.Warning;
        }
        catch (Exception ex) { Status = ex.Message; }
    }

    [RelayCommand]
    private void LoadSample()
    {
        try
        {
            var folder = Directory.CreateDirectory(Path.Combine(cache, "Samples", Guid.NewGuid().ToString("N")));
            File.Copy(Sample, Path.Combine(folder.FullName, "PROBE.BAT"));
            Root = folder.FullName;
            Entry = "PROBE.BAT";
        }
        catch (Exception ex) { Status = ex.Message; }
    }

    [RelayCommand]
    private async Task RunAsync()
    {
        if (Busy || plan is not { } current) return;
        Busy = true;
        ExitCode = null;
        Ready = false;
        LastLog = null;
        RunLabel = "运行中…";
        Status = "正在运行 DOSBox Staging，请在模拟器中退出。";
        try
        {
            var code = await runner.RunAsync(current);
            ExitCode = code;
            Status = code == 0 ? "模拟器已退出，退出码 0。" : $"模拟器异常退出，退出码 {code}，请查看日志。";
        }
        catch (Exception ex) { Status = $"启动失败，请检查模拟器和游戏路径。{ex.Message}"; }
        finally
        {
            if (File.Exists(StagingRunner.LogPath(current))) LastLog = StagingRunner.LogPath(current);
            var result = Status;
            Refresh();
            if (Ready) Status = result;
            Busy = false;
            RunLabel = "运行游戏";
        }
    }
}
