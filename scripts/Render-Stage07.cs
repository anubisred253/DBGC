#:property PublishAot=false
#:project ../src/DBGC.Desktop/DBGC.Desktop.csproj

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using DBGC.Desktop;

if (args is not ["--library", var folder] || !File.Exists(Path.Combine(folder, "library.db")))
    throw new ArgumentException("请指定 Verify-Stage07 生成的测试库。");
var builder = AppBuilder.Configure<Application>().UsePlatformDetect();
if (OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("DBGC_TEST_96DPI") == "1")
    builder.With(new Win32PlatformOptions { DpiAwareness = Win32DpiAwareness.Unaware });
builder.SetupWithoutStarting();
Application.Current!.Styles.Add(new FluentTheme());
var window = new LibraryWindow();
var vm = (LibraryViewModel)window.DataContext!;
if (vm.Folder != Path.GetFullPath(folder)) throw new InvalidOperationException(vm.Message);
window.ShowActivated = false;
window.Show();
Console.WriteLine("Screen scales " + string.Join(", ", window.Screens.All.Select(s => s.Scaling)));
var output = Directory.CreateTempSubdirectory("DBGC07-layout-");
Console.WriteLine($"Display scale {window.RenderScaling}, output {output.FullName}");
foreach (var (width, height, scale, compact) in new[] { (1280,820,1d,false), (940,620,1.5,true), (940,620,1.5,false) })
{
    vm.Compact = compact;
    window.Width = width;
    window.Height = height;
    Dispatcher.UIThread.RunJobs();
    window.UpdateLayout();
    var visual = (Control)window.Content!;
    var size = PixelSize.FromSize(visual.Bounds.Size, scale);
    using var bitmap = new RenderTargetBitmap(size, new Vector(96*scale,96*scale));
    bitmap.Render(visual);
    bitmap.Save(Path.Combine(output.FullName, $"{width}-{compact}.png"), new PngBitmapEncoderOptions());
    Console.WriteLine($"{size} {vm.Items.Count} games");
}
window.Close();
