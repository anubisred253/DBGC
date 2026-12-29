#:property PublishAot=false
#:project ../src/DBGC.Desktop/DBGC.Desktop.csproj

using DBGC.Core;
using DBGC.Desktop;
using System.Text.Json;

var temp = Directory.CreateTempSubdirectory("DBGC04-").FullName;
Console.WriteLine(temp);
var folder = Path.Combine(temp, "Games");
var root = Directory.CreateDirectory(Path.Combine(temp, "Probe")).FullName;
var emulator = Path.GetFullPath(args.Length == 0 ? "local/Emulators/Staging/dosbox.exe" : args[0]);
var schema = ParameterSchema.Load();
File.Copy("tests/fixtures/dos/PROBE.BAT", Path.Combine(root, "PROBE.BAT"));
using var db = new GameLibrary(folder);
var id = db.Add(root, "PROBE.BAT");
var marker = Path.Combine(root, "RESULT.TXT");
void Check(string log, int expected)
{
    var config = File.ReadAllText(Path.ChangeExtension(log, ".conf"));
    var text = File.ReadAllText(log);
    if (!text.Contains("exit=0") || !config.Contains($"cpu_cycles = {expected}\r\n") ||
        File.ReadAllText(marker).Trim() != "DBGC_STAGE00_OK")
        throw new Exception(text);
    Console.WriteLine($"PASS {expected} {log}");
    File.Move(marker, Path.Combine(temp, Guid.NewGuid() + ".txt"));
}

foreach (var preset in new[] { "default", "slow", "medium", "fast" })
{
    db.ApplySettings(schema, [new(db.Load(id), [], preset)]);
    var game = db.Load(id);
    var values = db.Resolve(game).Values;
    var plan = LaunchPlan.Create(emulator, root, "PROBE.BAT", temp, schema, values);
    if (await new StagingRunner().RunAsync(plan) != 0) throw new Exception(preset);
    if (preset == "default")
    {
        if (plan.Config.Contains("cpu_cycles") || File.ReadAllText(marker).Trim() != "DBGC_STAGE00_OK")
            throw new Exception("default");
        File.Move(marker, Path.Combine(temp, "default.txt"));
        Console.WriteLine("PASS default");
    }
    else Check(StagingRunner.LogPath(plan), values["cpu.cpu_cycles"].GetInt32());
}

db.SaveLayer(schema, "global", "全局", new() { ["cpu.cpu_cycles"] = JsonSerializer.SerializeToElement(8000) });
db.SaveLayer(schema, "fast", "较快", new() { ["cpu.cpu_cycles"] = JsonSerializer.SerializeToElement(10000) });
using var vm = new LibraryViewModel(folder);
vm.Launcher.Emulator = emulator;
var editor = vm.Settings();
var cpu = editor.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles");
cpu.Text = "6000";
var trial = editor.TrialCommand.ExecuteAsync(null);
if (cpu.Origin != "本次试运行") throw new Exception(cpu.Origin);
await trial;
Check(editor.TrialLog!, 6000);
if (db.Items().Single().Plays != 0 || db.Load(id).Profile.Overrides.Count != 0 || editor.Testing)
    throw new Exception("Trial persisted");
await vm.PlayCommand.ExecuteAsync(null);
Check(vm.Launcher.LastLog!, 10000);
if (db.Items().Single().Plays != 1 || vm.Busy) throw new Exception("History");
Console.WriteLine("PASS trial -> normal, plays=1");
