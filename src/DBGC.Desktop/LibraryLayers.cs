using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Layout;

namespace DBGC.Desktop;

public partial class LibraryWindow
{
    private readonly Stack<(Border Layer, TaskCompletionSource<bool> Result, Control? Previous)> overlays = new();
    internal LauncherViewModel GameLauncher => vm.Launcher;
    internal void SaveEmulator(string path)
    {
        vm.Launcher.Emulator = path;
        vm.Remember();
    }

    private void SetupChrome()
    {
        if (OperatingSystem.IsMacOS()) { TitleStrip.IsVisible = false; return; }
        WindowDecorations = WindowDecorations.None;
        AddHandler(PointerPressedEvent, (_, e) =>
        {
            if (WindowState != WindowState.Normal || !e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            if (ResizeEdge(e.GetPosition(this)) is not { } edge) return;
            BeginResizeDrag(edge, e);
            e.Handled = true;
        }, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        PointerMoved += (_, e) =>
        {
            var cursor = WindowState == WindowState.Normal ? ResizeEdge(e.GetPosition(this)) switch
            {
                WindowEdge.North or WindowEdge.South => StandardCursorType.SizeNorthSouth,
                WindowEdge.East or WindowEdge.West => StandardCursorType.SizeWestEast,
                WindowEdge.NorthWest or WindowEdge.SouthEast => StandardCursorType.TopLeftCorner,
                WindowEdge.NorthEast or WindowEdge.SouthWest => StandardCursorType.TopRightCorner,
                _ => (StandardCursorType?)null
            } : null;
            if (cursor != resizeCursor)
            {
                resizeCursor = cursor;
                Cursor = cursor == null ? null : new Cursor(cursor.Value);
            }
        };
        void Toggle() => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        DragArea.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            if (e.ClickCount == 2) Toggle();
            else BeginMoveDrag(e);
            e.Handled = true;
        };
        Minimize.Click += (_, _) => WindowState = WindowState.Minimized;
        Maximize.Click += (_, _) => Toggle();
        CloseWindow.Click += (_, _) => Close();
        PropertyChanged += (_, e) =>
        {
            if (e.Property == WindowStateProperty)
                SizeGlyph.Data = Geometry.Parse(WindowState == WindowState.Maximized
                    ? "M3 0H12V9H10V8H11V1H4V2H3Z M0 3H9V12H0Z M1 4V11H8V4Z"
                    : "M0 0H12V12H0Z M1 1V11H11V1Z");
        };
    }

    private StandardCursorType? resizeCursor;
    private WindowEdge? ResizeEdge(Point point)
    {
        bool left = point.X < 5, right = point.X > Bounds.Width - 5;
        if (point.Y < 5) return left ? WindowEdge.NorthWest : right ? WindowEdge.NorthEast : WindowEdge.North;
        if (point.Y > Bounds.Height - 5) return left ? WindowEdge.SouthWest : right ? WindowEdge.SouthEast : WindowEdge.South;
        return left ? WindowEdge.West : right ? WindowEdge.East : null;
    }

    internal Task<bool> ShowLayer(Control content, double width = 1060, double height = 750)
    {
        var sheet = new Border
        {
            CornerRadius = new(14), ClipToBounds = true, Background = Brush.Parse("#15202E"),
            BorderBrush = Brush.Parse("#394759"), BorderThickness = new(1),
            MaxWidth = width, MaxHeight = height, Margin = new(18), Child = content, Focusable = true
        };
        var layer = new Border { Background = Brush.Parse("#B8090E18"), Child = sheet };
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (overlays.TryPeek(out var top)) top.Layer.IsEnabled = false;
        var previous = FocusManager?.GetFocusedElement() as Control;
        LibrarySurface.IsEnabled = false;
        overlays.Push((layer, result, previous));
        Layers.IsVisible = true;
        Layers.Children.Add(layer);
        sheet.Focus();
        return result.Task;
    }

    internal void DismissLayer(bool accepted = false)
    {
        if (vm.Busy || !overlays.TryPeek(out var top) ||
            top.Layer.Child is Border { Child.DataContext: SettingsViewModel { Testing: true } }) return;
        overlays.Pop();
        Layers.Children.Remove(top.Layer);
        if (overlays.TryPeek(out var below)) below.Layer.IsEnabled = true;
        else { LibrarySurface.IsEnabled = true; Layers.IsVisible = false; }
        top.Previous?.Focus();
        top.Result.TrySetResult(accepted);
    }
}
