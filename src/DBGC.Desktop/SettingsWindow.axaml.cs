using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia;
using Avalonia.Layout;
using Avalonia.Media;
using DBGC.Core;

namespace DBGC.Desktop;

public partial class SettingsWindow : UserControl
{
    private SettingsViewModel Vm => (SettingsViewModel)DataContext!;

    private LibraryWindow Host => (LibraryWindow)TopLevel.GetTopLevel(this)!;
    private IStorageProvider StorageProvider => Host.StorageProvider;

    public SettingsWindow()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) =>
        {
            var screens = Host.Screens;
            Vm.SetDisplays(screens.All.Count);
            screens.Changed += DisplaysChanged;
            DetachedFromVisualTree += Detach;
            void Detach(object? sender, VisualTreeAttachmentEventArgs e)
            {
                screens.Changed -= DisplaysChanged;
                DetachedFromVisualTree -= Detach;
            }
            EmulatorPath.Text = Host.GameLauncher.Emulator;
            ToolTip.SetTip(EmulatorPath, EmulatorPath.Text);
        };
    }

    private void DisplaysChanged(object? sender, EventArgs e) => Vm.SetDisplays(Host.Screens.All.Count);

    private void SetEmulator(string path)
    {
        if (!File.Exists(path)) { Vm.Status = "未找到内置模拟器，请选择 DOSBox Staging。"; return; }
        Host.SaveEmulator(path);
        EmulatorPath.Text = path;
        ToolTip.SetTip(EmulatorPath, path);
        Vm.Status = "已保存模拟器位置，全部游戏共用。";
    }

    private async void PickEmulator(object? sender, RoutedEventArgs e)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new() { Title = "选择 DOSBox Staging 主程序" });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path) SetEmulator(path);
        }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private void Bundled(object? sender, RoutedEventArgs e)
    {
        try { SetEmulator(LauncherViewModel.Bundled); }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private void Logs(object? sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(PortablePaths.Cache);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(PortablePaths.Cache) { UseShellExecute = true });
        }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private async Task<bool> Confirm(string title, string message, string action, Control? content = null)
    {
        var cancel = new Button { Content = "取消" };
        var accept = new Button { Content = action };
        cancel.Click += (_, _) => Host.DismissLayer();
        accept.Click += (_, _) => Host.DismissLayer(true);
        var panel = new DockPanel { Margin = new Thickness(20) };
        var heading = new TextBlock { Text = title, FontSize = 20, Margin = new(0,0,0,14) };
        DockPanel.SetDock(heading, Dock.Top);
        panel.Children.Add(heading);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12,
            HorizontalAlignment = HorizontalAlignment.Right, Children = { cancel, accept } };
        DockPanel.SetDock(buttons, Dock.Bottom);
        panel.Children.Add(buttons);
        var text = new TextBlock { Text = message, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,12) };
        if (content != null)
        {
            DockPanel.SetDock(text, Dock.Top);
            panel.Children.Add(text);
            panel.Children.Add(content);
        }
        else panel.Children.Add(new ScrollViewer { Content = text });
        return await Host.ShowLayer(panel, 550, content == null ? 360 : 480);
    }

    private async void Layer(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (!Vm.Valid) { Vm.Status = "请先修正参数。"; return; }
            var child = Vm.LayerEditor((string)((Button)sender!).Tag!);
            await Host.ShowLayer(new SettingsWindow { DataContext = child });
            Vm.SetEmulator(Host.GameLauncher.Emulator);
            Vm.RefreshAfterEdit(child);
        }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private async void SaveSettings(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (Vm.GameScope || await Confirm("确认影响范围", Vm.DescribeImpact() + "\n\n" + Vm.Preview, "确认保存"))
                Vm.Save();
        }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private async void Trial(object? sender, RoutedEventArgs e)
    {
        if (await Confirm("试运行", "仅使用当前草稿，不保存配置或记录游玩时间。游戏仍可能将存档写回原目录。", "开始试运行"))
            await Vm.TrialCommand.ExecuteAsync(null);
    }

    private async void DeleteTemplate(object? sender, RoutedEventArgs e)
    {
        try
        {
            var choices = Vm.Templates.Where(t => t != Vm.SelectedTemplate).ToList();
            var select = new ComboBox { ItemsSource = choices, SelectedIndex = 0, HorizontalAlignment = HorizontalAlignment.Stretch };
            var freeze = new CheckBox { Content = "固化当前有效覆盖到每款游戏并解除绑定" };
            freeze.IsCheckedChanged += (_, _) => select.IsEnabled = freeze.IsChecked != true;
            var box = new StackPanel { Spacing = 12, Children = { freeze, new TextBlock { Text = "或重新绑定到" }, select } };
            if (!await Confirm("删除模板", Vm.DeleteImpact + "\n将重新读取游戏档案，未保存的草稿会被丢弃。", "删除并应用", box)) return;
            var id = (select.SelectedItem as SettingsLayer)?.Id;
            Vm.DeleteSelected(freeze.IsChecked == true, string.IsNullOrEmpty(id) ? null : id);
        }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private async Task<Guid[]> ChooseGames(bool multiple)
    {
        var games = Vm.Others;
        if (games.Count == 0) { Vm.Status = "请先收录另一款游戏。"; return []; }
        var list = new ListBox
        {
            ItemsSource = games.Select(g => $"{g.Title}  ·  {g.Root}").ToArray(),
            SelectionMode = multiple ? SelectionMode.Multiple | SelectionMode.Toggle : SelectionMode.Single
        };
        if (!await Confirm(multiple ? "批量设置" : "复制设置", multiple ?
            "选择目标游戏。仅应用当前游戏的显式覆盖，保留其他参数、模板和入口。" :
            "选择来源。只载入参数到草稿，不复制位置和启动文件。", multiple ? "预览更改" : "载入草稿", list))
            return [];
        return list.Selection.SelectedIndexes.Select(i => games[i].Id).ToArray();
    }

    private async void CopyFrom(object? sender, RoutedEventArgs e)
    {
        try { if (await ChooseGames(false) is [var source]) Vm.CopyFrom(source); }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private async void Batch(object? sender, RoutedEventArgs e)
    {
        try
        {
            var targets = await ChooseGames(true);
            if (targets.Length == 0) return;
            var changes = Vm.PrepareBatch(targets);
            if (changes.Count == 0) { Vm.Status = "所选游戏无需更改。"; return; }
            if (await Confirm($"将更新 {changes.Count} 款游戏", Vm.DescribeBatch(changes), "确认写入"))
                Vm.ApplyBatch(changes);
        }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private void Dismiss(object? sender, RoutedEventArgs e) => Host.DismissLayer();

    private async void ImportResource(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: ResourceItem item }) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new()
            {
                Title = item.Definition.Label,
                FileTypeFilter = [new FilePickerFileType(item.Definition.Label)
                    { Patterns = item.Mapper ? ["*.map"] : ["*.sf2", "*.sf3"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
            if (await Confirm("导入游戏资源", $"将 {Path.GetFileName(path)} 复制到当前游戏的 .dbgc 目录。关闭设置后副本仍会保留，保存设置后才会绑定。", "导入"))
                await Vm.ImportAsync(item, path);
        }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private async void OpenMapper(object? sender, RoutedEventArgs e)
    {
        try
        {
            if (await Confirm("按键映射", "在模拟器中点 Save 保存到游戏专用映射文件，再点 Exit。已有的专用映射会被更新。返回后请保存游戏设置。", "打开映射器"))
                await Vm.RunToolAsync();
        }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private async void OpenSetup(object? sender, RoutedEventArgs e)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new()
            {
                Title = "选择当前游戏的声音或硬件设置程序",
                SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(new Uri(Vm.GameRoot)),
                FileTypeFilter = [new FilePickerFileType("DOS 程序") { Patterns = ["*.exe", "*.com", "*.bat"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
            if (await Confirm("运行设置程序", $"使用当前草稿运行 {Path.GetFileName(path)}。程序可能修改游戏目录中的文件。启动入口保持不变。", "运行"))
                await Vm.RunToolAsync(path);
        }
        catch (Exception ex) { Vm.Status = ex.Message; }
    }

    private async void Export(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not SettingsViewModel vm || !vm.Valid) return;
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new()
            {
                Title = "导出本机配置副本", SuggestedFileName = "launch.conf", DefaultExtension = "conf",
                ShowOverwritePrompt = true
            });
            if (file?.TryGetLocalPath() is not { } path) return;
            await vm.ExportAsync(path);
        }
        catch (Exception ex) { vm.Status = ex.Message; }
    }
}
