#:property PublishAot=false
#:project ../src/DBGC.Desktop/DBGC.Desktop.csproj

using System.Diagnostics;
using System.Text.Json;
using DBGC.Core;
using DBGC.Desktop;

var root = Directory.CreateTempSubdirectory("DBGC07-");
var games = root.CreateSubdirectory("Samples");
var library = Path.Combine(root.FullName, "Games");
string[] names = ["远方的航线","星际信使","深海行动","北境物语","像素竞速","古城探险","黄昏战役","月球基地"];
string[] genres = ["策略","角色扮演","动作","模拟经营","竞速"];
for (int n = 1; n <= 500; n++)
{
    var dir = games.CreateSubdirectory($"Game{n:000}");
    var archive = dir.CreateSubdirectory(".dbgc");
    File.Copy("tests/fixtures/dos/PROBE.BAT", Path.Combine(dir.FullName, "PLAY.BAT"));
    var profile = new GameProfile
    {
        Id = Guid.NewGuid(), SchemaVersion = 1, Entry = "PLAY.BAT",
        Title = $"{names[(n-1)%names.Length]} {n:000}", Category = genres[n%5],
        Year = 1985 + n%15, Tags = [n%2 == 0 ? "双人" : "单人", "测试样本"],
        Description = "用于验证游戏库滚动、组合检索与运行后返回。", Aliases = [$"sample-{n:000}"]
    };
    File.WriteAllText(Path.Combine(archive.FullName, "game.json"),
        JsonSerializer.Serialize(profile, new JsonSerializerOptions(JsonSerializerDefaults.Web)));
}

using var vm = new LibraryViewModel(library);
var sw = Stopwatch.StartNew();
vm.AddSource(games.FullName);
await vm.UpdateLibrary();
Console.WriteLine($"{vm.Items.Count} games in {sw.ElapsedMilliseconds} ms, {vm.Rows.Length} rows");
if (vm.Items.Count != 500 || vm.Rows.Sum(r => r.Length) != 500) throw new Exception(vm.Message);
sw.Restart();
vm.ActiveTag = "双人";
vm.Genre = "策略";
if (vm.Items.Count != 50) throw new Exception("filter");
vm.Query = "sample-500";
if (vm.Items.Single().Root != Path.Combine(games.FullName, "Game500")) throw new Exception("search");
Console.WriteLine($"50 filtered, 1 match in {sw.ElapsedMilliseconds} ms");
Console.WriteLine(library);
