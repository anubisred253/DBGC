#:property PublishAot=false
#:project ../src/DBGC.Desktop/DBGC.Desktop.csproj

using DBGC.Core;
using DBGC.Desktop;
using System.Text;
using System.Text.Json;

var temp = Directory.CreateTempSubdirectory("DBGC05B-");
Console.WriteLine(temp.FullName);
var emulator = Path.GetFullPath("local/Emulators/Staging/dosbox.exe");
var library = Path.Combine(temp.FullName, "Games");
var schema = ParameterSchema.Load();
var games = args.Contains("--games");
var sea = temp.CreateSubdirectory("sea2").FullName;
var second = temp.CreateSubdirectory(games ? "fd2" : "dash").FullName;
if (games)
{
    CopyGame("game-KOUKAI2", sea);
    CopyGame("Flame Dragon Knights 2", second);
}
else File.WriteAllBytes(Path.Combine(second, "DASH.COM"), Dash());

static void CopyGame(string source, string target)
{
    foreach (var file in Directory.GetFiles(source))
        File.Copy(file, Path.Combine(target, Path.GetFileName(file)));
}
var slow = Profile("""
    {"cpu.core":"normal","cpu.cputype":"386","cpu.cpu_cycles":3000,"cpu.cpu_cycles_protected":"auto",
     "cpu.cpu_throttle":false,"cpu.cycleup":10,"cpu.cycledown":20,"cpu.cpu_idle":true,
     "dosbox.memsize":8,"dos.xms":false,"dos.ems":"off","dos.umb":false}
    """);
var fast = Profile("""
    {"cpu.core":"dynamic","cpu.cputype":"486","cpu.cpu_cycles":12000,"cpu.cpu_cycles_protected":80000,
     "cpu.cpu_throttle":true,"cpu.cycleup":500,"cpu.cycledown":100,"cpu.cpu_idle":false,
     "dosbox.memsize":24,"dos.xms":true,"dos.ems":"emm386","dos.umb":true}
    """);
Dictionary<string, JsonElement> Profile(string json) => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;
Guid Add(GameLibrary db, string root, string command, Dictionary<string, JsonElement> values)
{
    // Query Staging itself before handing control to the game.
    var lines = new List<string> { "@echo off", "mem > MEM.TXT" };
    foreach (var id in values.Keys)
        lines.Add($"config -get {id.Replace('.', ' ')} >> CHECK.TXT");
    lines.Add(command);
    lines.Add("echo DONE > DONE.TXT");
    File.WriteAllLines(Path.Combine(root, "RUN.BAT"), lines, Encoding.ASCII);
    var idGame = db.Add(root, "RUN.BAT");
    var editor = new SettingsViewModel(db, idGame, emulator);
    foreach (var (key, value) in values)
    {
        var item = editor.Fields.Single(f => f.Definition.Id == key);
        item.Text = value.ToString();
        item.Custom = true;
    }
    if (!editor.Valid) throw new Exception(editor.Status);
    editor.Save();
    return idGame;
}
Guid a, b;
using (var db = new GameLibrary(library))
{
    a = Add(db, sea, games ? "KOUKAI2.COM" : "ver", slow);
    b = Add(db, second, games ? "FD2.EXE" : "DASH.COM", fast);
}
using var reopened = new GameLibrary(library);
LaunchPlan Check(Guid id, Dictionary<string, JsonElement> expected)
{
    var game = reopened.Load(id);
    var values = reopened.Resolve(game).Values;
    if (values.Count != expected.Count || expected.Any(p => !JsonElement.DeepEquals(p.Value, values[p.Key])))
        throw new Exception($"Profile mismatch {id}");
    return LaunchPlan.Create(emulator, game.Root, game.Profile.Entry, game.Root, schema, values);
}
async Task Run(Guid id, Dictionary<string, JsonElement> expected)
{
    var plan = Check(id, expected);
    Console.WriteLine(plan.ConfigPath);
    if (await new StagingRunner().RunAsync(plan) != 0) throw new Exception("Staging failed");
    var log = File.ReadAllText(StagingRunner.LogPath(plan));
    if (log.Contains("Invalid value", StringComparison.OrdinalIgnoreCase)) throw new Exception(log);
    var actual = File.ReadAllLines(Path.Combine(plan.Root, "CHECK.TXT")).Select(s => s.Trim()).Where(s => s != "");
    var wanted = expected.Select(p => schema.Parameters.Single(d => d.Id == p.Key).Format(p.Value));
    if (!actual.SequenceEqual(wanted)) throw new Exception("Staging readback: " + string.Join(", ", actual));
    var mem = File.ReadAllText(Path.Combine(plan.Root, "MEM.TXT"));
    foreach (var label in new[] { "Upper (UMB)", "Extended (XMS)", "Expanded (EMS)" })
        if (mem.Contains(label) != (id == b)) throw new Exception(mem);
    if (!log.Contains($"({expected["dosbox.memsize"]} MB)")) throw new Exception("Memory mismatch");
    if (games && !log.Contains("graphics mode")) throw new Exception("No graphics mode detected");
    if (!games && !File.Exists(Path.Combine(plan.Root, "DONE.TXT"))) throw new Exception("Sample did not finish");
    Console.WriteLine($"PASS {plan.Root}");
}
Check(b, fast);
await Run(a, slow);
await Run(b, fast);
Check(a, slow);
Check(b, fast);
Console.WriteLine("PASS both profiles after restart and both launches");

// Original DOS timing game. An 80-column marker moves at a CPU-dependent speed.
// Press any key as it crosses the green zone. No key means a miss and automatic exit.
static byte[] Dash()
{
    var code = new List<byte>();
    void Emit(params byte[] bytes) => code.AddRange(bytes);
    void Back(byte op, int target) => Emit(op, unchecked((byte)(target - code.Count - 2)));
    void Print(string text)
    {
        foreach (var ch in text) Emit(0xb4, 0x0e, 0xb0, (byte)ch, 0xcd, 0x10);
    }
    Emit(0xb8,3,0,0xcd,0x10,0x31,0xdb); // 80x25, page 0
    Print("DASH - Press a key on green!\r\n");
    Emit(0xb8,0,0xb8,0x8e,0xc0,0xfc); // ES = B800
    Emit(0xbf,0xc0,7,0xb8,0x20,0x20,0xb9,16,0,0xf3,0xab); // row 12, columns 32-47
    Emit(0xbf,0x80,7);
    int frame = code.Count;
    Emit(0xb8,0xdb,0x0f,0xab,0xba,4,0);
    int delay = code.Count;
    Emit(0x31,0xc9,0xe2,0xfe,0x4a);
    Back(0x75, delay);
    Emit(0xb4,1,0xcd,0x16,0x75,8); // BIOS key pending
    Emit(0x81,0xff,0x20,8);
    Back(0x72, frame);
    Emit(0xeb,4,0x30,0xe4,0xcd,0x16); // consume the key if present
    Emit(0x81,0xff,0xc2,7,0x72,6,0x81,0xff,0xe0,7,0x76,26);
    Print("MISS");
    Emit(0xeb,18);
    Print("HIT");
    Emit(0xb4,0x86,0xb9,0x0f,0,0xba,0x40,0x42,0xcd,0x15,0xb8,0,0x4c,0xcd,0x21);
    return code.ToArray();
}
