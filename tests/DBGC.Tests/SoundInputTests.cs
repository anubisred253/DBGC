using DBGC.Core;
using DBGC.Desktop;

namespace DBGC.Tests;

public sealed class SoundInputTests : IDisposable
{
    private readonly DirectoryInfo temp = Directory.CreateTempSubdirectory("DBGC05C-test-");
    private readonly GameLibrary db;
    private readonly Guid id;
    private readonly string root;
    private readonly SettingsViewModel vm;
    public SoundInputTests()
    {
        db = new GameLibrary(temp.CreateSubdirectory("Games").FullName);
        root = temp.CreateSubdirectory("FD 2").FullName;
        File.WriteAllText(Path.Combine(root, "GAME.BAT"), "ver");
        id = db.Add(root, "GAME.BAT");
        vm = new SettingsViewModel(db, id, Environment.ProcessPath!);
    }
    public void Dispose()
    {
        db.Dispose();
        temp.Delete(true);
    }

    private ParameterItem Field(string key) => vm.Fields.Single(f => f.Definition.Id == key);

    [Theory]
    [InlineData("sblaster.sbbase", "2a0", true)]
    [InlineData("sblaster.sbbase", "221", false)]
    [InlineData("sblaster.irq", "8", false)]
    [InlineData("sblaster.dma", "2", false)]
    [InlineData("sblaster.hdma", "4", false)]
    [InlineData("mixer.rate", "7999", false)]
    [InlineData("mixer.rate", "96000", true)]
    [InlineData("mixer.blocksize", "8193", false)]
    [InlineData("mixer.prebuffer", "101", false)]
    [InlineData("midi.midiconfig", "0\n[autoexec]", false)]
    [InlineData("joystick.deadzone", "0", true)]
    [InlineData("joystick.deadzone", "101", false)]
    [InlineData("mouse.mouse_sensitivity", "-100", true)]
    [InlineData("mouse.builtin_dos_mouse_driver_move_threshold", "10", false)]
    [InlineData("dos.keyboard_layout", "bogus", false)]
    [InlineData("fluidsynth.soundfont", "../x.sf2", false)]
    [InlineData("fluidsynth.soundfont", "x.map", false)]
    [InlineData("sdl.mapperfile", "C:/x.map", false)]
    [InlineData("sdl.mapperfile", "bad.sf3", false)]
    public void Validate(string key, string text, bool legal)
    {
        var definition = Field(key).Definition;
        if (legal) Assert.Equal(text, definition.Format(definition.ParseDraft(text)));
        else Assert.Throws<InvalidDataException>(() => definition.ParseDraft(text));
    }

    [Theory]
    [InlineData("sblaster.sbtype","none","sblaster.irq","5")]
    [InlineData("sblaster.sbtype","off","sblaster.opl_filter","sb2")]
    [InlineData("sblaster.sbtype","sbpro2","sblaster.hdma","6")]
    [InlineData("mixer.nosound","True","mixer.rate","44100")]
    [InlineData("midi.mididevice","none","midi.midiconfig","2")]
    [InlineData("joystick.joysticktype","disabled","joystick.deadzone","17")]
    [InlineData("mouse.mouse_capture","nomouse","mouse.builtin_dos_mouse_driver_model","wheel")]
    public void DisabledValuesPersistButAreOmitted(string parent, string disabled, string child, string value)
    {
        var key = Field(child).Definition.Key + " = ";
        Field(child).Text = value;
        Assert.Contains(key + value, vm.Preview);
        Field(parent).Text = disabled;
        Assert.False(Field(child).Available);
        Assert.DoesNotContain(key, vm.Preview);
        vm.Save();
        var next = new SettingsViewModel(db, id, Environment.ProcessPath!);
        Assert.Equal(value, next.Fields.Single(f => f.Definition.Id == child).Text);
        next.Fields.Single(f => f.Definition.Id == parent).InheritCommand.Execute(null);
        Assert.Contains(key + value, next.Preview);
    }

    [Fact]
    public async Task SoundfontIsRelativeAndCheckedOnlyWhenNeeded()
    {
        Field("midi.mididevice").Text = "fluidsynth";
        Assert.False(vm.Valid);
        Assert.Contains("音色库", vm.Status);
        var source = Path.Combine(temp.FullName, "fixture.sf2");
        File.WriteAllBytes(source, "RIFF0000sfbk"u8.ToArray()); // test only the container signature
        var sf = (ResourceItem)Field("fluidsynth.soundfont");
        await vm.ImportAsync(sf, source);
        Assert.True(vm.Valid);
        Assert.DoesNotContain("/", sf.Text);
        var stored = Path.Combine(root, ".dbgc", sf.Text);
        Assert.Contains(stored, vm.Preview);
        vm.Save();
        Assert.Equal(sf.Text, db.Load(id).Profile.Overrides["fluidsynth.soundfont"].GetString());
        File.Delete(stored);
        var missing = new SettingsViewModel(db, id, Environment.ProcessPath!);
        Assert.False(missing.Valid);
        Assert.Contains("重新选择", missing.Status);
        missing.Fields.Single(f => f.Definition.Id == "midi.mididevice").Text = "port";
        Assert.True(missing.Valid);
        Assert.DoesNotContain("soundfont =", missing.Preview);
    }

    [Fact]
    public async Task MapperToolDoesNotRunGameOrChangeEntry()
    {
        var source = Path.Combine(temp.FullName, "custom.map");
        File.WriteAllText(source, "key_a \"key 4\"");
        var map = (ResourceItem)Field("sdl.mapperfile");
        await vm.ImportAsync(map, source);
        Assert.Contains("mapperfile = ", vm.Preview);
        var mapper = vm.Plan!.Mapper(map.Text);
        Assert.Contains("--startmapper", mapper.Arguments);
        Assert.DoesNotContain("GAME.BAT", mapper.Config);
        Assert.DoesNotContain("mount c", mapper.Config);
        Assert.Throws<InvalidDataException>(() => vm.Plan.Mapper("../file.map"));
        vm.Save();
        Assert.Equal("GAME.BAT", db.Load(id).Profile.Entry);
        Assert.Throws<InvalidDataException>(() => vm.PrepareBatch([id]));
    }
}
