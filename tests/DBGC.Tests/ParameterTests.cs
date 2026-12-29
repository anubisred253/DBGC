using System.Text.Json;
using System.Text.Json.Nodes;
using DBGC.Core;
using DBGC.Desktop;

namespace DBGC.Tests;

public sealed class ParameterTests : IDisposable
{
    private readonly string temp = Directory.CreateTempSubdirectory("DBGC03-").FullName;
    private string Library => Path.Combine(temp, "Games");
    private string Root => Path.Combine(temp, "sample");
    private static string Emulator => Environment.ProcessPath!;
    private readonly Guid id;

    public ParameterTests()
    {
        Directory.CreateDirectory(Root);
        File.Copy(Path.Combine(AppContext.BaseDirectory, "PROBE.BAT"), Path.Combine(Root, "PROBE.BAT"));
        using var lib = new GameLibrary(Library);
        id = lib.Add(Root, "PROBE.BAT");
    }

    public void Dispose() => Directory.Delete(temp, true);

    private static JsonNode Source() => JsonNode.Parse(File.ReadAllText(ParameterSchema.FilePath))!;

    [Theory]
    [InlineData("duplicate")]
    [InlineData("bounds")]
    [InlineData("missing")]
    [InlineData("cycle")]
    [InlineData("autoexec")]
    [InlineData("condition")]
    [InlineData("conflict")]
    [InlineData("default")]
    public void BrokenDefinitionsAreRejected(string problem)
    {
        var source = Source();
        var items = source["parameters"]!.AsArray();
        switch (problem)
        {
            case "duplicate": items.Add(items[0]!.DeepClone()); break;
            case "bounds": items[2]!["min"] = 4000; break;
            case "missing": items[0]!["related"] = new JsonArray("missing"); break;
            case "cycle":
                items[0]!["requires"] = new JsonArray("cpu.cpu_cycles");
                items[1]!["requires"] = new JsonArray("sdl.fullscreen");
                break;
            case "autoexec": items[0]!["section"] = "autoexec"; break;
            case "condition":
                items[0]!["visibleWhen"] = JsonNode.Parse("""{"id":"cpu.cpu_cycles","op":"eval","value":3000}""");
                break;
            case "conflict": items[0]!["conflicts"] = new JsonArray("missing"); break;
            case "default": items[3]!["default"] = "unknown"; break;
        }
        Assert.Throws<InvalidDataException>(() => ParameterSchema.Parse(source.ToJsonString()));
    }

    [Theory]
    [InlineData("cpu.cpu_cycles","49",false)]
    [InlineData("cpu.cpu_cycles","50",true)]
    [InlineData("cpu.cpu_cycles","2000000",true)]
    [InlineData("cpu.cpu_cycles","2000001",false)]
    [InlineData("cpu.cpu_cycles","max",true)]
    [InlineData("cpu.cpu_cycles","auto",false)]
    [InlineData("dosbox.memsize","0",false)]
    [InlineData("dosbox.memsize","1",true)]
    [InlineData("dosbox.memsize","3072",true)]
    [InlineData("dosbox.memsize","3073",false)]
    [InlineData("sblaster.sbtype","sbpro2",true)]
    [InlineData("sblaster.sbtype","sb16\n[autoexec]",false)]
    public void DraftValidation(string key, string text, bool valid)
    {
        var d = ParameterSchema.Load().Parameters.Single(p => p.Id == key);
        if (valid) Assert.Equal(text, d.Format(d.ParseDraft(text)));
        else Assert.Throws<InvalidDataException>(() => d.ParseDraft(text));
    }

    [Fact]
    public void InvalidDraftDoesNotModifyArchive()
    {
        using var lib = new GameLibrary(Library);
        var vm = new SettingsViewModel(lib, id, Emulator);
        Assert.DoesNotContain("[cpu]", vm.Preview);
        var field = vm.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles");
        field.Text = "12x";
        vm.Save();
        Assert.False(vm.Valid);
        Assert.NotEmpty(field.Error);
        Assert.Equal("12x", field.Text);
        Assert.Empty(lib.Load(id).Profile.Overrides);
        field.ChooseCommand.Execute("max");
        Assert.True(vm.Valid);
        vm.Save();
        Assert.Equal("max", lib.Load(id).Profile.Overrides["cpu.cpu_cycles"].GetString());
        Assert.Throws<InvalidDataException>(() => LaunchPlan.Create(Emulator, Root, "PROBE.BAT", temp,
            ParameterSchema.Load(), new Dictionary<string, JsonElement> { ["cpu.cpu_cycles"] = JsonSerializer.SerializeToElement("3000") }));
    }

    [Fact]
    public async Task ReloadFifthFieldRestartExportAndInherit()
    {
        var path = Path.Combine(temp, "defs.json");
        var initial = Source();
        var definitions = initial["parameters"]!.AsArray();
        definitions.Remove(definitions.Single(p => (string?)p!["id"] == "dos.xms"));
        File.WriteAllText(path, initial.ToJsonString());
        using (var lib = new GameLibrary(Library))
        {
            var defs = ParameterSchema.Load();
            lib.SaveParameters(lib.Load(id), defs, new() { ["future.setting"] = JsonSerializer.SerializeToElement(0) });
            var vm = new SettingsViewModel(lib, id, Emulator, path);
            Assert.DoesNotContain(vm.Fields, f => f.Definition.Id == "dos.xms");
            Assert.All(vm.Fields, p => Assert.False(p.Custom));
            var toggle = vm.Fields.OfType<BooleanItem>().Single(f => f.Definition.Id == "sdl.fullscreen");
            toggle.Checked = true;
            toggle.Checked = false;
            vm.Fields.OfType<IntegerItem>().Single(f => f.Definition.Id == "dosbox.memsize").Text = "24";
            vm.Fields.OfType<MixedItem>().Single(f => f.Definition.Id == "cpu.cpu_cycles").Text = "12000";
            vm.Fields.OfType<ChoiceItem>().Single(f => f.Definition.Id == "sblaster.sbtype").Text = "sbpro2";
            var json = initial;
            json["parameters"]!.AsArray().Add(JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "xms.json"))));
            File.WriteAllText(path, json.ToJsonString());
            vm.Reload();
            var fifth = Assert.IsType<BooleanItem>(vm.Fields.Single(f => f.Definition.Id == "dos.xms"));
            Assert.True(fifth.Checked);
            fifth.Checked = false;
            vm.Save();
        }
        using var reopened = new GameLibrary(Library);
        var editor = new SettingsViewModel(reopened, id, Emulator, path);
        Assert.False(Assert.IsType<BooleanItem>(editor.Fields.Single(f => f.Definition.Id == "dos.xms")).Checked);
        var expected = "[cpu]\r\ncpu_cycles = 12000\r\n[dos]\r\nxms = off\r\n[dosbox]\r\nmemsize = 24\r\n" +
            "[sblaster]\r\nsbtype = sbpro2\r\n[sdl]\r\nfullscreen = off\r\n" +
            $"[autoexec]\r\nmount c \"{Root}\"\r\nc:\r\ncall PROBE.BAT\r\nexit\r\n";
        Assert.Equal(expected, editor.Preview);
        var output = Path.Combine(temp, "out.conf");
        await editor.ExportAsync(output);
        Assert.Equal(expected, File.ReadAllText(output));
        await Assert.ThrowsAsync<IOException>(() => editor.ExportAsync(output));
        editor.Fields.Single(f => f.Definition.Id == "dos.xms").InheritCommand.Execute(null);
        editor.Save();
        var data = reopened.Load(id).Profile.Overrides;
        Assert.False(data.ContainsKey("dos.xms"));
        Assert.Equal(0, data["future.setting"].GetInt32());
        Assert.False(data["sdl.fullscreen"].GetBoolean());
        Assert.Equal(12000, data["cpu.cpu_cycles"].GetInt32());
        Assert.DoesNotContain("xms =", editor.Preview);
    }

    [Fact]
    public void TagFilterUsesExactMembershipInOneLibrary()
    {
        using (var lib = new GameLibrary(Library))
            lib.Edit(lib.Load(id), "sea2", "", [], ["航海", "策略"], "PROBE.BAT");
        using var vm = new LibraryViewModel(Library);
        Assert.Contains("航海", vm.Categories);
        vm.ActiveTag = "航";
        Assert.Empty(vm.Items);
        vm.ActiveTag = "策略";
        Assert.Equal(id, Assert.Single(vm.Items).Id);
        vm.ActiveTag = "全部标签";
        Assert.Single(vm.Items);
    }
}
