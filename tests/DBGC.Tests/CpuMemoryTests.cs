using DBGC.Core;
using DBGC.Desktop;
using System.Text.Json;

namespace DBGC.Tests;

public class CpuMemoryTests
{
    private readonly ParameterSchema schema = ParameterSchema.Load();

    [Theory]
    [InlineData("cpu.cpu_cycles_protected", "auto", true)]
    [InlineData("cpu.cpu_cycles_protected", "max", true)]
    [InlineData("cpu.cpu_cycles_protected", "49", false)]
    [InlineData("cpu.cpu_cycles_protected", "50", true)]
    [InlineData("cpu.cpu_cycles_protected", "2000000", true)]
    [InlineData("cpu.cpu_cycles_protected", "2000001", false)]
    [InlineData("cpu.core", "dynamic_x86", false)]
    [InlineData("cpu.cputype", "386", true)]
    [InlineData("cpu.cputype", "pentium_mmx", true)]
    [InlineData("cpu.cputype", "486_slow", false)]
    [InlineData("cpu.cycleup", "0", false)]
    [InlineData("cpu.cycleup", "1", true)]
    [InlineData("cpu.cycledown", "1000000", true)]
    [InlineData("cpu.cycledown", "1000001", false)]
    [InlineData("dos.ems", "emsboard", true)]
    [InlineData("dos.ems", "emm386", true)]
    [InlineData("dos.ems", "true", false)]
    public void NativeOptions(string id, string text, bool valid)
    {
        var definition = schema.Parameters.Single(d => d.Id == id);
        if (valid) Assert.Equal(text, definition.Format(definition.ParseDraft(text)));
        else Assert.Throws<InvalidDataException>(() => definition.ParseDraft(text));
    }

    [Theory]
    [InlineData("max", "auto", false)]
    [InlineData("max", "max", false)]
    [InlineData("3000", "max", true)]
    [InlineData("3000", "auto", true)]
    [InlineData("max", "60000", true)]
    public void ThrottleOnlyWithFixedCycles(string real, string protect, bool active)
    {
        JsonElement Parse(string id, string text) => schema.Parameters.Single(d => d.Id == id).ParseDraft(text);
        var conf = schema.Serialize(new Dictionary<string, JsonElement>
        {
            ["cpu.cpu_cycles"] = Parse("cpu.cpu_cycles", real),
            ["cpu.cpu_cycles_protected"] = Parse("cpu.cpu_cycles_protected", protect),
            ["cpu.cpu_throttle"] = JsonSerializer.SerializeToElement(true)
        });
        Assert.Equal(active, conf.Contains("cpu_throttle = on"));
    }

    [Fact]
    public void InheritedCoreAndGameOverridesRemainIndependent()
    {
        var temp = Directory.CreateTempSubdirectory("DBGC05B-test-");
        try
        {
            var path = Path.Combine(temp.FullName, "Games");
            Guid a, b;
            using (var db = new GameLibrary(path))
            {
                Guid Add(string name)
                {
                    var root = temp.CreateSubdirectory(name).FullName;
                    File.WriteAllText(Path.Combine(root, "GAME.BAT"), "exit");
                    return db.Add(root, "GAME.BAT");
                }
                a = Add("a");
                b = Add("b");
                db.SaveLayer(schema, "global", "全局", new() { ["cpu.core"] = JsonSerializer.SerializeToElement("dynamic") });
                var vm = new SettingsViewModel(db, a, Environment.ProcessPath!);
                ParameterItem Field(string id) => vm.Fields.Single(f => f.Definition.Id == id);
                Field("cpu.cputype").Text = "386_prefetch";
                Assert.False(Field("cpu.core").Available);
                Assert.Contains("core = normal", vm.Preview);
                Assert.DoesNotContain("core = dynamic", vm.Preview);
                Field("cpu.cpu_cycles_protected").Text = "auto";
                Field("dos.ems").Text = "emm386";
                Field("dos.xms").Text = "False";
                Field("dos.umb").Text = "False";
                vm.Save();
                Field("cpu.cpu_cycles_protected").Text = "49";
                Assert.False(vm.Valid);
                vm.Save();
            }
            using var reopened = new GameLibrary(path);
            var first = new SettingsViewModel(reopened, a, Environment.ProcessPath!);
            var second = new SettingsViewModel(reopened, b, Environment.ProcessPath!);
            Assert.Contains("cpu_cycles_protected = auto", first.Preview);
            Assert.Contains("core = normal", first.Preview);
            Assert.Contains("xms = off", first.Preview);
            Assert.Contains("umb = off", first.Preview);
            Assert.Contains("core = dynamic", second.Preview);
            Assert.DoesNotContain("ems =", second.Preview);
            Assert.Empty(reopened.Load(b).Profile.Overrides);
            first.Category = "CPU";
            first.InheritAllCommand.Execute(null);
            Assert.Contains("core = dynamic", first.Preview);
            Assert.DoesNotContain("cpu_cycles_protected", first.Preview);
            Assert.Contains("ems = emm386", first.Preview);
            first.Category = "内存";
            first.InheritAllCommand.Execute(null);
            Assert.DoesNotContain("[dos]", first.Preview);
        }
        finally { temp.Delete(true); }
    }
}
