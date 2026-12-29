#:property PublishAot=false
#:project ../src/DBGC.Core/DBGC.Core.csproj

using DBGC.Core;
using System.Text;
using System.Text.Json;

var temp = Directory.CreateTempSubdirectory("DBGC05C-");
Console.WriteLine(temp.FullName);
var emulator = Path.GetFullPath("local/Emulators/Staging/dosbox.exe");
var schema = ParameterSchema.Load("schemas/staging/0.83.json");
var interactive = args.Contains("--setup");
var profile = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>("""
    {"sblaster.sbtype":"sb16","sblaster.sbbase":"220","sblaster.irq":"7","sblaster.dma":"1",
     "sblaster.hdma":"5","sblaster.sbmixer":true,"sblaster.oplmode":"opl3","sblaster.sb_filter":"modern",
     "sblaster.opl_filter":"auto","mixer.nosound":false,"mixer.rate":48000,"mixer.blocksize":1024,
     "mixer.prebuffer":25,"mixer.negotiate":false,"mixer.compressor":true,"mixer.crossfeed":"light",
     "mixer.reverb":"small","mixer.chorus":"off","mixer.denoiser":true,
     "midi.mididevice":"port","midi.mpu401":"intelligent","midi.raw_midi_output":false,
     "mouse.mouse_capture":"onclick","mouse.mouse_middle_release":true,"mouse.mouse_multi_display_aware":true,
     "mouse.mouse_sensitivity":100,"mouse.mouse_raw_input":true,"mouse.builtin_dos_mouse_driver":"on",
     "mouse.builtin_dos_mouse_driver_model":"2button","mouse.builtin_dos_mouse_driver_move_threshold":1,
     "sdl.keyboard_capture":false,"dos.keyboard_layout":"us","joystick.joysticktype":"auto",
     "joystick.timed":true,"joystick.swap34":false,"joystick.buttonwrap":false,"joystick.deadzone":10,
     "joystick.use_joy_calibration_hotkeys":false,"joystick.autofire":false,"joystick.circularinput":true,
     "sblaster.sbwarmup":100,"sblaster.opl_remove_dc_bias":false}
    """)!;
using var library = new GameLibrary(temp.CreateSubdirectory("Games").FullName);
async Task Run(string name, string command)
{
    var root = temp.CreateSubdirectory(name).FullName;
    if (interactive)
        foreach (var file in Directory.GetFiles("Flame Dragon Knights 2"))
            File.Copy(file, Path.Combine(root, Path.GetFileName(file)));
    var lines = new List<string> { "@echo off", "echo %BLASTER% > CARD.TXT", "mixer > MIX.TXT" };
    foreach (var key in profile.Keys)
        lines.Add($"config -get {key.Replace('.', ' ')} >> CHECK.TXT");
    lines.Add(command);
    lines.Add("echo DONE > DONE.TXT");
    File.WriteAllLines(Path.Combine(root, "RUN.BAT"), lines, Encoding.ASCII);
    var id = library.Add(root, "RUN.BAT");
    if (name == "mapped")
    {
        var source = Path.Combine(Path.GetDirectoryName(emulator)!, "resources", "mapperfiles", "xbox", "abreed.map");
        profile["sdl.mapperfile"] = JsonSerializer.SerializeToElement(await GameFiles.ImportResourceAsync(root, source, true));
        File.AppendAllText(Path.Combine(root, "RUN.BAT"), "config -get sdl mapperfile >> CHECK.TXT\r\n");
    }
    library.ApplySettings(schema, [new(library.Load(id), profile, null)]);
    var plan = LaunchPlan.Create(emulator, root, "RUN.BAT", root, schema, library.Resolve(library.Load(id)).Values);
    var runner = new StagingRunner();
    if (await runner.RunAsync(plan) != 0) throw new Exception(name);
    var log = File.ReadAllText(StagingRunner.LogPath(plan));
    if (log.Contains("Invalid value", StringComparison.OrdinalIgnoreCase)) throw new Exception(log);
    var actual = File.ReadAllLines(Path.Combine(root, "CHECK.TXT"));
    var expected = profile.Select(p => p.Key == "sdl.mapperfile" ? Path.Combine(root, ".dbgc", p.Value.GetString()!) :
        schema.Parameters.Single(d => d.Id == p.Key).Format(p.Value)).ToArray();
    if (actual.Length != expected.Length) throw new Exception("CONFIG readback length");
    for (int i = 0; i < expected.Length; i++)
        if (actual[i].Trim() != expected[i]) throw new Exception($"{profile.Keys.ElementAt(i)}: {actual[i]} != {expected[i]}");
    var card = File.ReadAllText(Path.Combine(root, "CARD.TXT")).Trim();
    if (name == "mapped" && (!log.Contains("key bindings from") || !log.Contains(expected.Last())))
        throw new Exception("Staging did not load the game map");
    if (name != "off" && !card.Contains("A220 I7 D1 H5")) throw new Exception(card);
    if (name == "off" && (card.Contains("A220") || !log.Contains("Joystick subsystem disabled") ||
        !log.Contains("MOUSE: Control is disabled"))) throw new Exception(log);
    Console.WriteLine($"PASS {name}: {actual.Length} keys, BLASTER={card}");
    if (interactive)
    {
        var game = LaunchPlan.Create(emulator, root, "FD2.EXE", root, schema, library.Resolve(library.Load(id)).Values);
        if (await runner.RunAsync(game) != 0 || !File.ReadAllText(StagingRunner.LogPath(game)).Contains("graphics mode"))
            throw new Exception("FD2 did not reach graphics mode");
        Console.WriteLine("PASS FD2 graphics. Confirm music and effects by ear.");
    }
}
await Run(interactive ? "setup" : "sb16", interactive ? "SETSOUND.EXE" : "ver");
if (!interactive)
{
    await Run("mapped", "ver");
    profile = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>("""
        {"sblaster.sbtype":"none","midi.mididevice":"none","midi.mpu401":"none","mixer.nosound":true,
         "mouse.mouse_capture":"nomouse","joystick.joysticktype":"disabled","dos.keyboard_layout":"uk"}
        """)!;
    await Run("off", "ver");
}
