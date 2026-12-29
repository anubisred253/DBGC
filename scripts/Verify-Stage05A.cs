#:property PublishAot=false
#:project ../src/DBGC.Core/DBGC.Core.csproj

using DBGC.Core;
using System.Text.Json;
using System.Text.Json.Nodes;

var temp = Directory.CreateTempSubdirectory("DBGC05A-").FullName;
Console.WriteLine(temp);
var interactive = args.Contains("--screenshots");
var emulator = Path.GetFullPath(args.FirstOrDefault(a => !a.StartsWith("--")) ?? "local/Emulators/Staging/dosbox.exe");
var source = JsonNode.Parse(File.ReadAllText("schemas/staging/0.83.json"))!;
// Fixture only: route rendered images into the same temporary folder as the log.
source["parameters"]!.AsArray().Add(JsonNode.Parse("""
    {"id":"capture.capture_dir","section":"capture","key":"capture_dir","kind":"text",
     "label":"Capture","help":"Temporary capture destination","source":"Staging 0.83.1"}
    """));
var schema = ParameterSchema.Parse(source.ToJsonString());

// Real-mode DOS test card. Set VGA mode 13h, copy a 320x200 image to A000:0000,
// wait for one key, restore text mode and exit. No game files are required.
byte[] code = [0xb8,0x13,0,0xcd,0x10,0xb8,0,0xa0,0x8e,0xc0,0x31,0xff,0xbe,0,1,
    0xb9,0,0x7d,0xfc,0xf3,0xa5,0x30,0xe4,0xcd,0x16,0xb8,3,0,0xcd,0x10,0xb8,0,0x4c,0xcd,0x21];
// Automated pass waits for the display to stabilise via BIOS INT 15h.
if (!interactive) code = [..code[..21],0xb4,0x86,0xb9,0x0f,0,0xba,0x40,0x42,0xcd,0x15,..code[25..]];
else
{
    // DOS reads a one-byte flag between BIOS waits. Once the host sees a PNG
    // it sets the flag. A key can still dismiss the card manually.
    byte[] wait = [
        0xb4,0x86,0xb9,1,0,0xba,0,0,0xcd,0x15, // wait 65 ms
        0xb4,1,0xcd,0x16,0x75,0,                // keyboard pending
        0xb8,0,0x3d,0xba,0,1,0xcd,0x21,        // open NEXT.DAT
        0x89,0xc3,0xb4,0x3f,0xb9,1,0,0xba,0xf0,0,0xcd,0x21,
        0xb4,0x3e,0xcd,0x21,                    // close
        0x80,0x3e,0xf0,0,1,0x75,0];             // loop until flag set
    wait[15] = (byte)(wait.Length - 16);
    wait[20] = (byte)(21 + wait.Length + code.Length - 25);
    wait[^1] = unchecked((byte)-wait.Length);
    code = [..code[..21],..wait,..code[25..],.."NEXT.DAT"u8,0];
}
code[13] = (byte)code.Length;
var image = new byte[64000];
for (int y = 0; y < 200; y++)
for (int x = 0; x < 320; x++)
{
    var dx = x - 160;
    var dy = (y - 100) * 1.2;
    var radius = Math.Sqrt(dx * dx + dy * dy);
    var color = x % 24 == 4 || y % 20 == 0 ? 8 : 0;
    if (radius < 95) color = 1;
    if (radius < 86) color = 7;
    if (radius is > 90 and < 93 || x is 0 or 319 || y is 0 or 199) color = 15;
    if (radius < 85 && y is >= 66 and < 99) color = new[] {15,14,11,10,13,12,9,0}[(x - 72) / 22];
    if (radius < 85 && y is >= 103 and < 133) color = x / (1 + (x-75)/42) % 2 * 15;
    if (y is >= 145 and < 155 && radius < 85) color = 16 + (x - 90) / 9;
    if (x is >= 15 and < 45 || x is >= 275 and < 305) color = y / 13;
    image[y * 320 + x] = (byte)color;
}

var profiles = new Dictionary<string, string>
{
    ["square"] = """{"sdl.output":"opengl","sdl.window_size":"960x720","sdl.display":0,"sdl.fullscreen":false,"render.aspect":"square-pixels","render.integer_scaling":"off","render.shader":"nearest","render.image_adjustments":false}""",
    ["corrected"] = """{"sdl.output":"opengl","sdl.window_size":"960x720","sdl.display":0,"sdl.fullscreen":false,"render.aspect":"auto","render.integer_scaling":"off","render.viewport":"fit","render.shader":"sharp","render.image_adjustments":false}""",
    ["crt"] = """{"sdl.output":"opengl","sdl.window_size":"960x720","sdl.display":0,"sdl.fullscreen":false,"render.aspect":"auto","render.integer_scaling":"auto","render.shader":"crt-auto-arcade","render.image_adjustments":true,"render.crt_color_profile":"p22","render.brightness":50,"render.color_temperature":6500}""",
    ["fullscreen"] = """{"sdl.output":"texturenb","sdl.fullscreen":true,"sdl.fullscreen_mode":"standard","sdl.display":0,"sdl.presentation_mode":"dos-rate","sdl.vsync":"on","render.aspect":"auto","render.integer_scaling":"vertical","render.viewport":"80%","render.shader":"crt-auto","render.brightness":65}"""
};
if (!interactive)
{
    profiles["color"] = """
        {"sdl.output":"opengl","sdl.display":0,"sdl.window_size":"medium","sdl.window_position":"50,50",
        "sdl.window_decorations":true,"sdl.window_transparency":5,"sdl.presentation_mode":"host-rate","sdl.vsync":"on",
        "render.shader":"interpolation/catmull-rom","render.aspect":"stretch","render.viewport":"relative 100% 90%",
        "render.color_space":"srgb","render.image_adjustments":true,"render.crt_color_profile":"trinitron",
        "render.brightness":42,"render.contrast":70,"render.gamma":-3,"render.digital_contrast":5,"render.black_level":4,
        "render.saturation":3,"render.color_temperature":7000,"render.color_temperature_luma_preserve":5,
        "render.red_gain":95,"render.green_gain":99,"render.blue_gain":102,"render.deinterlacing":"light","render.dedithering":35}
        """;
}
foreach (var (name, json) in profiles)
{
    if (args.Contains("--remaining") && name == "square") continue;
    var folder = Directory.CreateDirectory(Path.Combine(temp, name)).FullName;
    File.WriteAllBytes(Path.Combine(folder, "CARD.COM"), [..code, ..image]);
    var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json)!;
    values["capture.capture_dir"] = JsonSerializer.SerializeToElement(folder);
    var plan = LaunchPlan.Create(emulator, folder, "CARD.COM", folder, schema, values);
    var flag = Path.Combine(folder, "NEXT.DAT");
    File.WriteAllBytes(flag, [0]);
    if (interactive) Console.WriteLine($"{name}: Alt+F5 for rendered screenshot.");
    var run = new StagingRunner().RunAsync(plan);
    if (interactive)
    {
        while (!run.IsCompleted && !Directory.EnumerateFiles(folder, "*.png").Any()) await Task.Delay(250);
        await Task.Delay(750);
        for (int retry = 0; retry < 20 && !run.IsCompleted; retry++)
        {
            try { File.WriteAllBytes(flag, [1]); break; }
            catch (IOException) { await Task.Delay(50); }
        }
    }
    if (await run != 0) throw new Exception(name);
    var log = File.ReadAllText(StagingRunner.LogPath(plan));
    if (!log.Contains("320x200") || log.Contains("Invalid value", StringComparison.OrdinalIgnoreCase) ||
        (interactive && !Directory.EnumerateFiles(folder, "*.png", SearchOption.AllDirectories).Any()))
        throw new Exception($"Check capture and log: {folder}");
    Console.WriteLine($"PASS {name}");
}
