using DBGC.Core;
using DBGC.Desktop;

namespace DBGC.Tests;

public sealed class DosDirectoryTests
{
    [Theory]
    [InlineData(@"..\OTHER")]
    [InlineData(@"D:\GAME")]
    [InlineData(@"A\\B")]
    [InlineData("TOOLONG99")]
    [InlineData("CON.TXT")]
    [InlineData("A&EXIT")]
    [InlineData("A\nB")]
    public void RejectsUnsafePaths(string path) =>
        Assert.Throws<InvalidDataException>(() => DosMount.Normalize(path));

    [Fact]
    public void DirectoryOnlyEditPersistsAndSurvivesTemplateChanges()
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            using var db = new GameLibrary(Path.Combine(temp.FullName, "Library"));
            var root = temp.CreateSubdirectory("Game").FullName;
            File.WriteAllText(Path.Combine(root, "PLAY.BAT"), "");
            var id = db.Add(root, "PLAY.BAT");
            var vm = new SettingsViewModel(db, id, Environment.ProcessPath!) { DosDirectory = "dra4" };
            Assert.Contains(@"cd \DRA4", vm.Preview);
            Assert.False(Directory.Exists(vm.Plan!.WorkingDirectory));
            vm.Save();
            db.ApplySettings(ParameterSchema.Load(), [new(db.Load(id), [], "fast")]);
            Assert.Equal("DRA4", GameFiles.Read(root).DosDirectory);
            vm = new SettingsViewModel(db, id, Environment.ProcessPath!);
            Assert.Equal("DRA4", vm.DosDirectory);
            vm.DosDirectory = "../BAD";
            vm.Save();
            Assert.False(vm.Valid);
            Assert.Null(vm.Plan);
            Assert.Equal("DRA4", GameFiles.Read(root).DosDirectory);
            vm.DosDirectory = "";
            vm.Save();
            Assert.Equal(root, vm.Plan!.WorkingDirectory);
            Assert.DoesNotContain("dosDirectory", File.ReadAllText(Path.Combine(root, ".dbgc", "game.json")));
        }
        finally { temp.Delete(true); }
    }

    [Theory]
    [InlineData("DRA4", "PLAY.BAT", @"DRA4")]
    [InlineData(@"C:\koei\sea2", "BIN/PLAY.BAT", @"KOEI\SEA2")]
    public async Task IsolatedDriveWritesToActualGame(string input, string entry, string path)
    {
        var temp = Directory.CreateTempSubdirectory();
        try
        {
            var root = temp.CreateSubdirectory("实际目录").FullName;
            File.WriteAllText(Path.Combine(temp.CreateSubdirectory("OTHER").FullName, "SECRET.TXT"), "");
            File.WriteAllText(Path.Combine(root, "UNIT.DAT"), "OK\r\n");
            Directory.CreateDirectory(Path.GetDirectoryName(Path.Combine(root, entry))!);
            File.WriteAllText(Path.Combine(root, entry), string.Join("\r\n",
                "@echo off", @"if not exist C:\OTHER\SECRET.TXT goto ready", "echo BAD>LEAK.TXT", ":ready",
                $@"type C:\{path}\UNIT.DAT > C:\{path}\FLAG0", ""));
            var emulator = Environment.GetEnvironmentVariable("DBGC_TEST_STAGING");
            var plan = LaunchPlan.Create(emulator ?? Environment.ProcessPath!, root, entry,
                Path.Combine(temp.FullName, "Cache"), dosDirectory: input);
            Assert.Contains(@"cd \" + path + (entry.Contains('/') ? @"\BIN" : "") + "\r\n", plan.Config);
            using (DosMount.Prepare(plan))
            {
                Assert.False(Directory.Exists(Path.Combine(plan.WorkingDirectory, "OTHER")));
                File.WriteAllText(Path.Combine(plan.WorkingDirectory, plan.DosDirectory!, "TEST.SAV"), "saved");
            }
            Assert.False(Directory.Exists(plan.WorkingDirectory));
            Assert.Equal("saved", File.ReadAllText(Path.Combine(root, "TEST.SAV")));
            if (emulator != null)
            {
                Assert.Equal(0, await new StagingRunner().RunAsync(plan));
                Assert.False(Directory.Exists(plan.WorkingDirectory));
                Assert.Equal("OK", File.ReadAllText(Path.Combine(root, "FLAG0")).Trim());
                Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(Path.Combine(root, entry))!, "LEAK.TXT")));
            }
        }
        finally { temp.Delete(true); }
    }
}
