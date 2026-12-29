using Avalonia.Controls;
using DBGC.Core;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace DBGC.Desktop;

public partial class LibraryWindow : Window
{
    private readonly LibraryViewModel vm = new();

    public LibraryWindow()
    {
        InitializeComponent();
        DataContext = vm;
        SetupChrome();
        InitBrowser();
        vm.Launcher.DisplayCount = () => Screens.All.Count;
        Closing += (_, e) =>
        {
            if (Layers.IsVisible) { e.Cancel = true; DismissLayer(); return; }
            e.Cancel = vm.Busy || vm.Dirty;
            if (vm.Dirty) vm.Message = "请先保存档案或撤销更改，再关闭窗口。";
        };
        Closed += (_, _) => vm.Dispose();
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = vm.Opened && !vm.Busy && !Layers.IsVisible && !vm.Choosing && e.DataTransfer.TryGetFiles()?.FirstOrDefault() is IStorageFile ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        });
        AddHandler(DragDrop.DropEvent, DropImage);
    }

    private async void DropImage(object? sender, DragEventArgs e)
    {
        e.Handled = true;
        if (Layers.IsVisible || vm.Busy || vm.Choosing) return;
        var items = e.DataTransfer.TryGetFiles()?.ToArray();
        if (items is [IStorageFile image] && image.TryGetLocalPath() is { } file)
        {
            var target = e.Source as Avalonia.Visual;
            if (target != null && (ShotView.IsVisualAncestorOf(target) || ShotEmpty.IsVisualAncestorOf(target) || target == ShotEmpty))
            {
                await SaveShot(file);
                return;
            }
            var card = (target as Control)?.DataContext as Cover ??
                target?.GetVisualAncestors().OfType<Control>().Select(c => c.DataContext).OfType<Cover>().FirstOrDefault();
            if (card == null && target != DetailPoster && (target == null || !DetailPoster.IsVisualAncestorOf(target)) && !vm.Editing)
            {
                vm.Message = "请把图片拖到对应游戏的封面或截图位置。";
                return;
            }
            vm.Guard(() =>
            {
                if (card != null && !vm.Dirty) vm.Selected = card.Game;
                if (!vm.Editable) { vm.Message = "请先选择游戏。"; return; }
                if (vm.Editing) vm.ChoosePoster(file);
                else vm.SetPoster(file);
            });
            return;
        }
        vm.Message = "请拖入一张图片。游戏来源在「游戏库管理」中设置。";
    }

    private async void ManageLibrary(object? sender, RoutedEventArgs e)
    {
        vm.Message = $"已配置 {vm.Sources.Length} 个来源，共 {vm.Total} 款游戏。";
        await ShowLayer(new LibraryManager { DataContext = vm }, 740, 568);
        if (vm.Choosing) vm.CancelCommand.Execute(null);
    }

    private async void About(object? sender, RoutedEventArgs e)
    {
        const string repository = "https://github.com/anubisred253/DBGC";
        var close = new Button { Content = "关闭" };
        close.Click += (_, _) => DismissLayer();
        await ShowLayer(new StackPanel
            {
                Margin = new(26), Spacing = 14,
                Children =
                {
                    new TextBlock { Text = "DBGC · DOSBox Game Center", FontSize = 22 },
                    new TextBlock { Text = $"v{typeof(LibraryWindow).Assembly.GetName().Version!.ToString(2)}" },
                    new HyperlinkButton { Content = repository, NavigateUri = new Uri(repository), Padding = new(0) },
                    close
                }
            }, 440, 240);
    }

    private async void GlobalSettings(object? sender, RoutedEventArgs e)
    {
        try { await ShowLayer(new SettingsWindow { DataContext = vm.GlobalSettings() }); }
        catch (Exception ex) { vm.Message = ex.Message; }
    }

    private async void Settings(object? sender, RoutedEventArgs e)
    {
        try
        {
            await ShowLayer(new SettingsWindow { DataContext = vm.Settings() });
            vm.DiscardCommand.Execute(null);
        }
        catch (Exception ex) { vm.Message = ex.Message; }
    }

    private async void DoublePlay(object? sender, TappedEventArgs e)
    {
        if (e.Source is not Avalonia.Visual source) return;
        var row = source as ListBoxItem ?? source.FindAncestorOfType<ListBoxItem>();
        if (vm.Editable && !vm.Choosing && row != null && ReferenceEquals(row.DataContext, vm.Selected))
            await vm.PlayCommand.ExecuteAsync(null);
    }

    private async void PickPoster(object? sender, RoutedEventArgs e) => await Browse(true);
    private async void PickEntry(object? sender, RoutedEventArgs e) => await Browse(false);

    private async Task Browse(bool poster)
    {
        if (vm.Selected is not { } game) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new()
            {
                Title = poster ? "选择 JPG 或 PNG 海报" : "选择游戏启动文件",
                SuggestedStartLocation = await StorageProvider.TryGetFolderFromPathAsync(game.Root),
                FileTypeFilter = [new FilePickerFileType(poster ? "海报" : "DOS")
                {
                    Patterns = poster ? ["*.png","*.jpg","*.jpeg"] : ["*.exe","*.com","*.bat","*.EXE","*.COM","*.BAT"]
                }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
            if (poster) { if (vm.Editing) vm.ChoosePoster(path); else vm.SetPoster(path); }
            else vm.Entry = Path.GetRelativePath(game.Root, path).Replace('\\','/');
        }
        catch (Exception ex) { vm.Message = ex.Message; }
    }
}
