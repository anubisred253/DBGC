#:property PublishAot=false
#:project ../src/DBGC.Desktop/DBGC.Desktop.csproj

using DBGC.Core;
using DBGC.Desktop;
using System.IO.Compression;
using System.Text.Json;

var work = Directory.CreateTempSubdirectory("DBGC08-");
var zip = Path.GetFullPath(args.Contains("--local") ? "artifacts/DBGC-win-x64-local.zip" : "artifacts/DBGC-win-x64.zip");
ZipFile.ExtractToDirectory(zip, work.FullName);
var app = Path.Combine(work.FullName, "DBGC");
var emulator = Path.Combine(app, "Emulators", "Staging", "dosbox.exe");
var original = work.CreateSubdirectory("Games").FullName;
var root = Directory.CreateDirectory(Path.Combine(original, "航海 demo")).FullName;
var bin = Directory.CreateDirectory(Path.Combine(root, "BIN")).FullName;
var entry = Path.Combine(bin, "PLAY.BAT");
File.WriteAllText(entry, "@echo off\r\nconfig -get dosbox memsize > RAM.TXT\r\nif exist SAVE.DAT type SAVE.DAT > READ.TXT\r\necho DBGC08> SAVE.DAT\r\n", System.Text.Encoding.ASCII);
using (var vm = new LibraryViewModel(original))
{
    vm.Launcher.Emulator = emulator;
    await vm.UpdateLibrary();
    if (vm.Entry != "BIN/PLAY.BAT") throw new Exception(vm.Message);
    vm.StarCommand.Execute(null);
    var settings = vm.Settings();
    var ram = settings.Fields.Single(f => f.Definition.Id == "dosbox.memsize");
    ram.Text = "24";
    ram.Custom = true;
    settings.Save();
}

async Task Run(string library, int pass)
{
    using var vm = new LibraryViewModel(library);
    vm.Launcher.Emulator = emulator;
    var dir = Path.Combine(library, "航海 demo");
    if (vm.Selected?.Root != dir || !vm.Selected.Favorite) throw new Exception("Location mismatch");
    await vm.PlayCommand.ExecuteAsync(null);
    string Read(string file) => File.ReadAllText(Path.Combine(dir, "BIN", file)).Trim();
    if (vm.Selected?.Plays != pass || vm.Launcher.ExitCode != 0 || Read("RAM.TXT") != "24" ||
        Read(pass == 1 ? "SAVE.DAT" : "READ.TXT") != "DBGC08")
        throw new InvalidDataException(vm.Message);
    Console.WriteLine($"{pass}: {dir} 24 MB {vm.Launcher.LastLog}");
}

await Run(original, 1);
File.Delete(Path.Combine(bin, "RAM.TXT"));
await Run(original, 2);
var destination = Path.GetFullPath(Path.Combine("artifacts", work.Name, "Games"));
Directory.CreateDirectory(destination);
using (var db = new GameLibrary(original))
    GameLibrary.Restore(db.Backup(work.FullName), destination);
foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
{
    if (Path.GetFileName(file) is "RAM.TXT" or "READ.TXT") continue;
    var path = Path.Combine(destination, Path.GetRelativePath(original, file));
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.Copy(file, path);
}
await Run(destination, 3);
if (args.Contains("--games"))
{
    var game = work.CreateSubdirectory("Sea2").FullName;
    foreach (var file in Directory.GetFiles("game-KOUKAI2"))
        File.Copy(file, Path.Combine(game, Path.GetFileName(file)));
    using var db = new GameLibrary(original);
    var id = db.Add(game, "KOUKAI2.COM");
    db.ApplySettings(ParameterSchema.Load(), [new(db.Load(id), new()
        { ["dosbox.memsize"] = JsonSerializer.SerializeToElement(8) }, null)]);
}
Console.WriteLine($"{Path.Combine(app, "DBGC.exe")} --library \"{original}\"");
