#:property PublishAot=false
#:project ../src/DBGC.Desktop/DBGC.Desktop.csproj

using DBGC.Core;
using DBGC.Desktop;
using System.Text;

var temp = Directory.CreateTempSubdirectory("DBGC06-");
var library = Path.Combine(temp.FullName, "Games");
var emulator = Path.GetFullPath("local/Emulators/Staging/dosbox.exe");
Console.WriteLine(library);

Guid Add(GameLibrary db, string name, string entry, int memory, string? source = null)
{
    var root = temp.CreateSubdirectory(name);
    if (source != null)
    {
        foreach (var file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(root.FullName, Path.GetFileName(file)));
    }
    else
    {
        var bin = root.CreateSubdirectory("BIN").FullName;
        File.WriteAllText(Path.Combine(bin, "DATA.TXT"), name, Encoding.ASCII);
        File.WriteAllLines(Path.Combine(bin, "PLAY.BAT"), [
            "@echo off", "if exist SAVE.DAT goto load", "copy DATA.TXT SAVE.DAT", "goto done",
            ":load", "type SAVE.DAT > READ.TXT", ":done", "config -get dosbox memsize >> RAM.TXT"
        ], Encoding.ASCII);
    }
    var id = db.Add(root.FullName, entry);
    var editor = new SettingsViewModel(db, id, emulator);
    var field = editor.Fields.Single(f => f.Definition.Id == "dosbox.memsize");
    field.Text = memory.ToString();
    field.Custom = true;
    editor.Save();
    return id;
}

Guid a, b;
using (var db = new GameLibrary(library))
{
    if (args.Contains("--games"))
    {
        Add(db, "FD2", "FD2.EXE", 24, "Flame Dragon Knights 2");
        Add(db, "Sea2", "KOUKAI2.COM", 8, "game-KOUKAI2");
        return;
    }
    a = Add(db, "Alpha", "BIN/PLAY.BAT", 8);
    b = Add(db, "Beta", "BIN/PLAY.BAT", 24);
}

foreach (var pass in new[] { 1, 2 })
{
    using var vm = new LibraryViewModel(library);
    vm.Launcher.Emulator = emulator;
    foreach (var id in new[] { a, b })
    {
        var game = vm.Items.Single(g => g.Id == id);
        vm.Selected = game;
        await vm.PlayCommand.ExecuteAsync(null);
        Console.WriteLine($"{game.Title} {pass} {vm.Message} {vm.Launcher.LastLog}");
        var bin = Path.Combine(game.Root, "BIN");
        string Read(string file) => File.ReadAllText(Path.Combine(bin, file)).Trim();
        var memory = id == a ? "8" : "24";
        if (vm.Selected?.Id != id || vm.Selected.Plays != pass || vm.Launcher.ExitCode != 0 ||
            Read(pass == 1 ? "SAVE.DAT" : "READ.TXT") != game.Title ||
            !File.ReadAllLines(Path.Combine(bin, "RAM.TXT")).Select(line => line.Trim())
                .SequenceEqual(Enumerable.Repeat(memory, pass)))
            throw new InvalidDataException(game.Root);
    }
}
