using System.Text.Json;
using DBGC.Core;
using DBGC.Desktop;

namespace DBGC.Tests;

public class DisplayTests
{
    private readonly ParameterSchema schema = ParameterSchema.Load();

    [Theory]
    [InlineData("sdl.window_size", "960x720", true)]
    [InlineData("sdl.window_size", "large", true)]
    [InlineData("sdl.window_size", "0x480", false)]
    [InlineData("sdl.window_position", "250,100", true)]
    [InlineData("sdl.window_position", "1,2,3", false)]
    [InlineData("sdl.window_transparency", "91", false)]
    [InlineData("sdl.display", "-1", false)]
    [InlineData("render.viewport", "relative 20% 300%", true)]
    [InlineData("render.viewport", "relative 19% 300%", false)]
    [InlineData("render.viewport", "relative 100% 301%", false)]
    [InlineData("render.viewport", "100%", true)]
    [InlineData("render.viewport", "101%", false)]
    [InlineData("render.viewport", "fit\n[autoexec]", false)]
    [InlineData("render.shader", "crt-auto-arcade", true)]
    [InlineData("render.shader", "../unknown.glsl", false)]
    [InlineData("render.black_level", "auto", true)]
    [InlineData("render.gamma", "-50", true)]
    [InlineData("render.color_temperature", "2999", false)]
    [InlineData("render.dedithering", "100", true)]
    [InlineData("render.blue_gain", "201", false)]
    public void Validate(string id, string text, bool legal)
    {
        var field = schema.Parameters.Single(p => p.Id == id);
        if (legal) Assert.Equal(text, field.Format(field.ParseDraft(text)));
        else Assert.Throws<InvalidDataException>(() => field.ParseDraft(text));
    }

    [Fact]
    public void CheckAllDisplayBoundaries()
    {
        foreach (var d in schema.Parameters.Where(p => p.Section is "sdl" or "render" && p.Kind != "file"))
        {
            d.Format(d.Default);
            foreach (var option in d.Choices) Assert.Equal(option, d.Format(d.ParseDraft(option)));
            if (d.Min is not int min || d.Max is not int max) continue;
            d.Format(JsonSerializer.SerializeToElement(min));
            d.Format(JsonSerializer.SerializeToElement(max));
            Assert.Throws<InvalidDataException>(() => d.ParseDraft(((long)min - 1).ToString()));
            Assert.Throws<InvalidDataException>(() => d.ParseDraft(((long)max + 1).ToString()));
        }
    }

    [Fact]
    public void SuppressConflictsWithoutDroppingValues()
    {
        var values = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>("""
            {"sdl.output":"texturenb","sdl.fullscreen":true,"sdl.window_size":"960x720",
             "sdl.fullscreen_mode":"standard","sdl.presentation_mode":"dos-rate","sdl.vsync":"on",
             "render.shader":"nearest","render.image_adjustments":true,"render.brightness":0}
            """)!;
        var config = schema.Serialize(values);
        Assert.DoesNotContain("[render]", config);
        Assert.DoesNotContain("window_size", config);
        Assert.DoesNotContain("vsync", config);
        Assert.Equal(OperatingSystem.IsWindows(), config.Contains("fullscreen_mode = standard"));
        values["sdl.output"] = JsonSerializer.SerializeToElement("opengl");
        values["sdl.fullscreen"] = JsonSerializer.SerializeToElement(false);
        values["render.image_adjustments"] = JsonSerializer.SerializeToElement(false);
        config = schema.Serialize(values);
        Assert.DoesNotContain("brightness", config);
        Assert.Contains("shader = nearest", config);
        Assert.Contains("window_size = 960x720", config);
        Assert.DoesNotContain("fullscreen_mode", config);
        values.Remove("render.image_adjustments");
        Assert.Contains("brightness = 0", schema.Serialize(values));
    }

    [Fact]
    public void DisplaySettingsPersistAndRespectInheritance()
    {
        var root = Directory.CreateTempSubdirectory("display-test-");
        try
        {
            using var library = new GameLibrary(Path.Combine(root.FullName, "Games"));
            var game = root.CreateSubdirectory("test").FullName;
            File.WriteAllText(Path.Combine(game, "TEST.BAT"), "exit");
            var id = library.Add(game, "TEST.BAT");
            var vm = new SettingsViewModel(library, id, Environment.ProcessPath!);
            ParameterItem Field(string name) => vm.Fields.Single(f => f.Definition.Id == name);
            vm.SetDisplays(1);
            Field("sdl.display").Text = "1";
            Assert.False(vm.Valid);
            vm.SetDisplays(2);
            Assert.True(vm.Valid);
            vm.Search = "色温";
            Assert.True(Field("render.color_temperature").Visible);
            vm.Search = "shader";
            Assert.True(Field("render.shader").Visible);
            Field("render.shader").Text = "nearest";
            Field("render.gamma").Text = "-5";
            Field("sdl.output").Text = "texture";
            Assert.False(Field("render.gamma").Available);
            Assert.DoesNotContain("shader =", vm.Preview);
            vm.Save();
            vm = new SettingsViewModel(library, id, Environment.ProcessPath!);
            Assert.Equal("nearest", Field("render.shader").Text);
            Assert.Equal("-5", Field("render.gamma").Text);
            Field("sdl.output").InheritCommand.Execute(null);
            Assert.Contains("gamma = -5", vm.Preview);
            vm.Category = "图像微调";
            vm.InheritAllCommand.Execute(null);
            Assert.DoesNotContain("gamma =", vm.Preview);
            Assert.Contains("shader = nearest", vm.Preview);
        }
        finally { root.Delete(true); }
    }
}
