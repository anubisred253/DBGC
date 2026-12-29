using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DBGC.Core;
using Values = System.Collections.Generic.Dictionary<string, System.Text.Json.JsonElement>;

namespace DBGC.Desktop;

public partial class SettingsViewModel
{
    private SettingsLayer? editing;
    private SettingsLayer global = null!;
    private bool refreshing;
    public bool GameScope => editing == null;
    public bool GlobalScope => editing?.Id == "global";
    public bool TemplateScope => !GameScope && !GlobalScope;
    private string ScopeLabel => GameScope ? "游戏" : GlobalScope ? "全局" : "模板";
    public string Impact => editing == null ? "" :
        $"{(GlobalScope ? "库内" : "已绑定")} {library.Affected(editing.Id).Count} 款游戏，独立覆盖优先。";

    public string DescribeImpact()
    {
        if (editing == null) return "";
        var targets = library.Affected(editing.Id);
        int changed = 0, unavailable = 0;
        foreach (var target in targets)
        {
            try
            {
                var game = library.Load(target.Id);
                var current = library.Resolve(game);
                var binding = library.Binding(target.Id);
                var template = binding == null ? null : library.Layer(binding).Values;
                var next = EffectiveSettings.Merge(GlobalScope ? draft : global.Values,
                    GlobalScope ? template : draft, game.Profile.Overrides);
                if (schema.Parameters.Any(p =>
                {
                    var before = current.Values.GetValueOrDefault(p.Id, p.Default);
                    var after = next.Values.GetValueOrDefault(p.Id, p.Default);
                    return before.ValueKind != after.ValueKind ||
                        before.ValueKind != JsonValueKind.Undefined && !JsonElement.DeepEquals(before, after);
                })) changed++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
            {
                unavailable++;
            }
        }
        return $"{Impact}\n实际参数将改变 {changed} 款，无法读取 {unavailable} 款。";
    }
    public string? BindingId => SelectedTemplate?.Id is { Length: > 0 } id ? id : null;
    public List<LibraryItem> Others => library.Items().Where(x => x.Id != Game.Profile.Id).ToList();
    public string? TrialLog { get; private set; }
    [ObservableProperty] public partial SettingsLayer[] Templates { get; set; } = [];
    [ObservableProperty] public partial SettingsLayer? SelectedTemplate { get; set; }
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial bool Testing { get; set; }
    [ObservableProperty] public partial bool CanManage { get; set; }

    private EffectiveSettings Inherited() => EffectiveSettings.Merge(
        GlobalScope ? [] : global.Values, GameScope ? SelectedTemplate?.Values : null);

    private void RefreshLayers(string? selected, Values values)
    {
        refreshing = true;
        try
        {
            var layers = library.Layers();
            global = layers.Single(l => l.Id == "global");
            Templates = [new("", "不绑定 · 跟随全局", []), ..layers.Where(l => l.Id != "global")];
            SelectedTemplate = Templates.FirstOrDefault(l => l.Id == selected) ?? Templates[0];
            CanManage = BindingId != null;
            Build(schema, values);
        }
        finally { refreshing = false; }
    }

    partial void OnSelectedTemplateChanged(SettingsLayer? value)
    {
        CanManage = BindingId != null;
        if (refreshing || !GameScope || value == null) return;
        Build(schema, draft);
    }

    [RelayCommand]
    private void InheritAll()
    {
        foreach (var field in Fields.Where(f => f.Visible)) field.InheritCommand.Execute(null);
    }

    public SettingsViewModel LayerEditor(string action)
    {
        SettingsLayer target = action switch
        {
            "global" => global,
            "new" => new("", "新模板", []),
            "copy" when CanManage => new("", SelectedTemplate!.Name + " 副本", new(SelectedTemplate.Values)),
            "edit" when CanManage => SelectedTemplate!,
            _ => throw new IOException("请先选择模板。")
        };
        return new(library, Game.Profile.Id, emulator, schemaPath, target);
    }

    public void RefreshAfterEdit(SettingsViewModel child)
    {
        var next = child.editing!;
        RefreshLayers(next.Id is "" or "global" ? BindingId : next.Id, draft);
    }

    public string DeleteImpact => $"删除「{SelectedTemplate?.Name}」将影响 {library.Affected(BindingId!).Count} 款在库游戏。";
    public void DeleteSelected(bool freeze, string? replacement)
    {
        var selected = BindingId ?? throw new IOException("请选择模板。");
        library.DeleteTemplate(schema, selected, freeze, replacement);
        selectedGame = library.Load(Game.Profile.Id);
        RefreshLayers(library.Binding(Game.Profile.Id), Game.Profile.Overrides);
        Status = "已删除模板并更新绑定。";
    }

    public void CopyFrom(Guid source)
    {
        var values = library.Resolve(library.Load(source)).Values;
        var next = new Values(draft);
        foreach (var p in schema.Parameters)
        {
            if (p.Kind == "file") continue;
            if (values.TryGetValue(p.Id, out var value)) next[p.Id] = value;
            else next.Remove(p.Id);
        }
        Build(schema, next);
        Status = "已将来源游戏的有效覆盖载入草稿，保存后生效。";
    }

    public IReadOnlyList<SettingsChange> PrepareBatch(IEnumerable<Guid> targets)
    {
        if (!Valid) throw new InvalidDataException("请先修正草稿。");
        var patch = Fields.Where(f => f.Custom && f is not ResourceItem).Select(f => f.Definition.Id).ToArray();
        if (patch.Length == 0) throw new InvalidDataException("请先设置至少一个游戏覆盖值。");
        var changes = new List<SettingsChange>();
        foreach (var id in targets.Distinct())
        {
            var target = library.Load(id);
            var values = new Values(target.Profile.Overrides);
            foreach (var key in patch) values[key] = draft[key];
            if (!GameLibrary.SameValues(values, target.Profile.Overrides))
            {
                var binding = library.Binding(id);
                var template = binding == null ? null : library.Layer(binding).Values;
                schema.Serialize(EffectiveSettings.Merge(global.Values, template, values).Values, target.Root);
                changes.Add(new(target, values, binding));
            }
        }
        return changes;
    }

    public string GameRoot => Game.Root;

    public async Task ImportAsync(ResourceItem item, string path)
    {
        if (!GameScope || !item.Available || Testing) return;
        item.Text = await GameFiles.ImportResourceAsync(Game.Root, path, item.Mapper);
    }

    public async Task RunToolAsync(string? setupFile = null)
    {
        if (!GameScope || Testing) return;
        Update();
        if (Plan == null) return;
        var map = Fields.OfType<ResourceItem>().Single(f => f.Mapper);
        var name = map.Text.Length > 0 ? map.Text : GameFiles.NewResourceName(Game.Root, ".map");
        var values = Inherited().Values;
        foreach (var (key, value) in draft) values[key] = value;
        var tool = setupFile == null ? Plan.Mapper(name) :
            LaunchPlan.Create(emulator, Game.Root, Path.GetRelativePath(Game.Root, setupFile),
                Path.GetDirectoryName(Plan.ConfigPath)!, schema, values, Plan.DosDirectory);
        Testing = true;
        TrialLog = StagingRunner.LogPath(tool);
        try
        {
            var code = await new StagingRunner().RunAsync(tool);
            if (setupFile == null && code == 0 && File.Exists(Path.Combine(Game.Root, ".dbgc", name)))
                map.Text = name;
            Status = setupFile == null && !map.Custom ? "没有保存新的映射文件。" :
                $"工具已退出，退出码 {code}。游戏启动入口未更改。";
        }
        finally { Testing = false; }
    }

    public string DescribeBatch(IReadOnlyList<SettingsChange> changes)
    {
        return string.Join("\n\n", changes.Select(change =>
        {
            var before = change.Game.Profile.Overrides;
            var fields = schema.Parameters.Where(p => change.Overrides.TryGetValue(p.Id, out var v) &&
                (!before.TryGetValue(p.Id, out var old) || !System.Text.Json.JsonElement.DeepEquals(old, v)));
            return $"{change.Game.Profile.Title} · {change.Game.Root}\n" +
                string.Join("，", fields.Select(p => $"{p.Label} = {p.Format(change.Overrides[p.Id])}"));
        }));
    }

    public void ApplyBatch(IReadOnlyList<SettingsChange> changes)
    {
        library.ApplySettings(schema, changes);
        Status = $"已更新 {changes.Count} 款游戏，当前草稿未保存。";
    }

    [RelayCommand]
    private async Task TrialAsync()
    {
        if (Testing || !GameScope) return;
        Update();
        if (!Valid || Plan == null) return;
        var plan = Plan;
        Testing = true;
        TrialLog = StagingRunner.LogPath(plan);
        foreach (var field in Fields.Where(f => f.Custom)) field.Origin = "本次试运行";
        Status = "正在试运行，不计入游玩时间。请在模拟器中退出。";
        string result;
        try
        {
            var exit = await new StagingRunner().RunAsync(plan);
            result = $"试运行结束，退出码 {exit}。临时覆盖已释放，草稿尚未保存。";
        }
        catch (Exception ex) { result = $"试运行失败：{ex.Message}"; }
        finally { Testing = false; }
        Update();
        Status = result;
    }
}
