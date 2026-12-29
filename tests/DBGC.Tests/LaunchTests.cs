using DBGC.Core;

namespace DBGC.Tests;

public sealed class LaunchTests : IDisposable
{
    private readonly string root = Directory.CreateTempSubdirectory("DBGC test ").FullName;
    private string Emulator => Path.Combine(root, "dosbox.exe");
    private string Cache => Path.Combine(root, "cache");

    public LaunchTests()
    {
        File.Copy(Path.Combine(AppContext.BaseDirectory, "PROBE.BAT"), Path.Combine(root, "PROBE.BAT"));
        File.WriteAllText(Emulator, "not an executable");
    }

    public void Dispose() => Directory.Delete(root, true);

    [Fact]
    public void Stage00PlanMatchesFixture()
    {
        var plan = LaunchPlan.Create(Emulator, root, "PROBE.BAT", Cache);
        Assert.Equal(root, plan.WorkingDirectory);
        Assert.Equal("PROBE.BAT", plan.Entry);
        Assert.Equal(new[] { "--noprimaryconf", "--nolocalconf", "--conf", plan.ConfigPath }, plan.Arguments);
        Assert.Equal($"[autoexec]\r\nmount c \"{root}\"\r\nc:\r\ncall PROBE.BAT\r\nexit\r\n", plan.Config);
        Assert.NotEqual(plan.ConfigPath, LaunchPlan.Create(Emulator, root, plan.Entry, Cache).ConfigPath);
    }

    [Theory]
    [InlineData("海战 2")]
    [InlineData("Étoile")]
    public void UnicodeMountUsesGameRootAndEntersDosSubdirectory(string title)
    {
        var game = Path.Combine(root, title);
        var folder = Directory.CreateDirectory(Path.Combine(game, "BIN")).FullName;
        File.WriteAllText(Path.Combine(folder, "PLAY.BAT"), "echo test");
        var plan = LaunchPlan.Create(Emulator, game, "BIN/PLAY.BAT", Cache);
        Assert.Equal(game, plan.WorkingDirectory);
        Assert.Contains("mount c \".\"\r\nc:\r\ncd \\BIN\r\ncall PLAY.BAT", plan.Config);
    }

    [Theory]
    [InlineData("MAIN.EXE")]
    [InlineData("start.Com")]
    public void SubdirectoryUsesDosPath(string entry)
    {
        var folder = Directory.CreateDirectory(Path.Combine(root, "BIN")).FullName;
        var path = File.Create(Path.Combine(folder, entry));
        path.Dispose();
        var plan = LaunchPlan.Create(Emulator, root, path.Name, Cache);
        Assert.Equal(folder, plan.WorkingDirectory);
        Assert.Contains($"cd \\BIN\r\n{entry}\r\nexit", plan.Config);
    }

    [Theory]
    [InlineData("data.txt")]
    [InlineData("a&b.bat")]
    [InlineData("long name.exe")]
    [InlineData("123456789.com")]
    public void RejectUnsafeOrUnsupportedEntries(string name)
    {
        File.WriteAllText(Path.Combine(root, name), "");
        Assert.Throws<ArgumentException>(() => LaunchPlan.Create(Emulator, root, name, Cache));
    }

    [Fact]
    public void RejectOutsideRoot()
    {
        var child = Directory.CreateDirectory(Path.Combine(root, "child")).FullName;
        Assert.Throws<ArgumentException>(() => LaunchPlan.Create(Emulator, child, "../PROBE.BAT", Cache));
    }

    [Fact]
    public void MissingEmulatorIsActionable()
    {
        File.Delete(Emulator);
        var ex = Assert.Throws<FileNotFoundException>(() => LaunchPlan.Create(Emulator, root, "PROBE.BAT", Cache));
        Assert.Contains("重新选择", ex.Message);
    }

    [Fact]
    public async Task InvalidExecutableLeavesLogAndPermitsRetry()
    {
        var runner = new StagingRunner();
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var plan = LaunchPlan.Create(Emulator, root, "PROBE.BAT", Cache);
            var error = await Assert.ThrowsAsync<System.ComponentModel.Win32Exception>(
                () => runner.RunAsync(plan));
            Assert.Equal(plan.Config, File.ReadAllText(plan.ConfigPath));
            Assert.Contains(error.Message, File.ReadAllText(StagingRunner.LogPath(plan)));
        }
    }

    [Fact]
    public async Task RecheckBeforeRunAndReleaseLockAfterFailure()
    {
        var runner = new StagingRunner();
        var plan = LaunchPlan.Create(Emulator, root, "PROBE.BAT", Cache);
        File.Delete(Path.Combine(root, "PROBE.BAT"));
        await Assert.ThrowsAsync<FileNotFoundException>(() => runner.RunAsync(plan));
        Assert.Contains("启动文件", File.ReadAllText(StagingRunner.LogPath(plan)));
        File.Delete(Emulator);
        await Assert.ThrowsAsync<FileNotFoundException>(() => runner.RunAsync(plan));
        Assert.Contains("模拟器", File.ReadAllText(StagingRunner.LogPath(plan)));
    }
}
