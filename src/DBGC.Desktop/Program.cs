using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Themes.Fluent;

namespace DBGC.Desktop;

internal class Program : Application
{
    [STAThread]
    public static void Main(string[] args) =>
        AppBuilder.Configure<Program>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);

    public override void Initialize() => Styles.Add(new FluentTheme());

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
            desktop.MainWindow = new LibraryWindow();
        base.OnFrameworkInitializationCompleted();
    }
}
