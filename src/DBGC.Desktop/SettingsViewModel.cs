using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DBGC.Core;

namespace DBGC.Desktop;

public partial class ParameterItem : ObservableObject
{
    public ParameterDefinition Definition { get; }
    public string Caption => $"{Definition.Label}  {Definition.Unit}";
    [ObservableProperty] public partial string Origin { get; set; } = "模拟器默认";
    public string DefaultText { get; private set; }
    public string Parent { get; private set; } = "模拟器默认";
    public event Action? Changed;
    [ObservableProperty] public partial bool Visible { get; set; } = true;
    [ObservableProperty] public partial bool Available { get; set; } = true;
    public string Hint => Definition.InputFormat != "display" && Definition.Kind is ("integer" or "choiceOrInteger")
        ? $"{Definition.Id}   ·   {Definition.Min} – {Definition.Max}" : Definition.Id;
    [ObservableProperty] public partial string Error { get; set; } = "";
    [ObservableProperty]
    public partial bool Custom { get; set; }
    [ObservableProperty] public partial string Text { get; set; } = "";
    public bool Checked
    {
        get => bool.TryParse(Text, out var b) && b;
        set => Text = value.ToString();
    }

    public ParameterItem(ParameterDefinition definition)
    {
        Definition = definition;
        DefaultText = definition.Default.ValueKind == JsonValueKind.Undefined ? "" : definition.Default.ToString();
    }

    public void Reset(IReadOnlyDictionary<string, JsonElement> values, EffectiveSettings inherited)
    {
        if (inherited.Values.TryGetValue(Definition.Id, out var parent))
        {
            DefaultText = parent.ToString();
            Parent = inherited.Sources[Definition.Id];
        }
        bool custom = values.TryGetValue(Definition.Id, out var value);
        Text = custom ? value.ToString() : DefaultText;
        Custom = custom;
        if (custom)
        {
            try { Definition.Format(value); }
            catch (InvalidDataException ex) { Error = ex.Message; }
        }
    }

    partial void OnTextChanged(string value)
    {
        OnPropertyChanged(nameof(Checked));
        Custom = true;
        Error = "";
        Changed?.Invoke();
    }

    partial void OnCustomChanged(bool value) => Changed?.Invoke();

    [RelayCommand]
    private void Inherit()
    {
        Text = DefaultText;
        Error = "";
        Custom = false;
        Changed?.Invoke();
    }
}

public class BooleanItem(ParameterDefinition d) : ParameterItem(d);
public class ChoiceItem(ParameterDefinition d) : ParameterItem(d);
public class ResourceItem(ParameterDefinition d) : ParameterItem(d)
{
    public bool Mapper => Definition.InputFormat == "mapper";
}
public class IntegerItem(ParameterDefinition d) : ParameterItem(d);
public partial class MixedItem(ParameterDefinition d) : ParameterItem(d)
{
    [RelayCommand] private void Choose(string choice) => Text = choice;
}

public partial class SettingsViewModel : ObservableObject
{
    private readonly GameLibrary library;
    private string emulator;
    public void SetEmulator(string path) { emulator = path; Update(); }
    private readonly string? schemaPath;
    private ParameterSchema schema = null!;
    private LocatedGame? selectedGame;
    private LocatedGame Game => selectedGame ?? throw new InvalidOperationException("未选择游戏。");
    private Dictionary<string, JsonElement> draft = [];
    public string Heading => GameScope ? Game.Profile.Title + " · 运行设置" :
        GlobalScope ? "Games · 全局运行设置" : "编辑模板";
    [ObservableProperty] public partial ParameterItem[] Fields { get; set; } = [];
    [ObservableProperty] public partial string[] Categories { get; set; } = [];
    [ObservableProperty] public partial string? Category { get; set; }
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial string DisplayInfo { get; set; } = "";
    private int displayCount;
    public void SetDisplays(int count)
    {
        displayCount = count;
        DisplayInfo = count > 0 ? $"已检测到 {count} 块屏幕，可用编号：{(count == 1 ? "0" : $"0 – {count - 1}")}" : "暂时无法检测显示器。";
        Update();
    }
    partial void OnCategoryChanged(string? value) => Filter();
    partial void OnSearchChanged(string value) => Filter();
    private void Filter()
    {
        var query = Search.Trim();
        foreach (var field in Fields)
        {
            var d = field.Definition;
            field.Visible = query.Length == 0
                ? Category == null || d.Category == Category || d.AlsoIn.Contains(Category)
                : d.Id.Contains(query, StringComparison.OrdinalIgnoreCase) || d.Label.Contains(query, StringComparison.OrdinalIgnoreCase);
        }
    }
    [ObservableProperty] public partial string Preview { get; set; } = "";
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial bool Valid { get; set; }
    public LaunchPlan? Plan { get; private set; }
    [ObservableProperty] public partial string DosDirectory { get; set; } = "";
    partial void OnDosDirectoryChanged(string value)
    {
        if (Fields.Length > 0) Update();
    }

    public async Task ExportAsync(string path)
    {
        if (!Valid || Plan == null) throw new IOException("请检查参数、模拟器和入口后再导出。");
        path = Path.GetFullPath(path);
        if (!path.EndsWith(".conf", StringComparison.OrdinalIgnoreCase) ||
            path.Split(Path.DirectorySeparatorChar).Contains(".dbgc", StringComparer.OrdinalIgnoreCase))
            throw new IOException("请选择 .dbgc 以外的 .conf 路径。");
        await using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
        await file.WriteAsync(System.Text.Encoding.UTF8.GetBytes(Plan.Config));
        Status = Plan?.DosDirectory == null ? "已导出本机配置副本。" :
            "已导出配置。DOS 游戏目录由 DBGC 在运行时创建，单独使用 CONF 需自行准备挂载目录。";
    }

    public SettingsViewModel(GameLibrary library, Guid? id, string emulator, string? schemaPath = null,
        SettingsLayer? layer = null)
    {
        this.library = library;
        this.emulator = emulator;
        this.schemaPath = schemaPath;
        if (id.HasValue) selectedGame = library.Load(id.Value);
        editing = layer;
        if (GameScope) DosDirectory = Game.Profile.DosDirectory?.Replace('/', '\\') ?? "";
        schema = ParameterSchema.Load(schemaPath);
        Name = editing?.Name ?? "";
        RefreshLayers(id.HasValue ? library.Binding(id.Value) : null, layer?.Values ?? Game.Profile.Overrides);
    }

    private void Build(ParameterSchema next, Dictionary<string, JsonElement> values)
    {
        schema = next;
        var inherited = Inherited();
        draft = new(values);
        var fields = new List<ParameterItem>();
        foreach (var d in schema.Parameters)
        {
            if (d.WindowsOnly && !OperatingSystem.IsWindows()) continue;
            ParameterItem item = d.Kind switch
            {
                "boolean" => new BooleanItem(d),
                "choice" => new ChoiceItem(d),
                "file" => new ResourceItem(d),
                "choiceOrInteger" => new MixedItem(d),
                "integer" => new IntegerItem(d),
                _ => new ParameterItem(d)
            };
            item.Reset(values, inherited);
            item.Changed += Update;
            fields.Add(item);
        }
        var category = Category;
        Fields = fields.ToArray();
        Categories = Fields.Select(x => x.Definition.Category).Distinct().ToArray();
        Category = category != null && Categories.Contains(category) ? category : Categories[0];
        Filter();
        Update();
    }

    private void Update()
    {
        Valid = false;
        Preview = "";
        Plan = null;
        foreach (var field in Fields)
        {
            var d = field.Definition;
            field.Origin = field.Custom ? ScopeLabel : field.Parent;
            if (d.InputFormat == "display")
            {
                field.Error = "";
                if (displayCount > 0 && int.TryParse(field.Text, out var index) && index >= displayCount)
                {
                    field.Error = $"本机没有显示器 {index}，请改选 0 至 {displayCount - 1}。";
                    continue;
                }
            }
            if (!field.Custom) { draft.Remove(d.Id); field.Error = ""; continue; }
            if (field.Error.Length != 0) continue;
            try { draft[d.Id] = d.ParseDraft(field.Text); }
            catch (InvalidDataException ex) { field.Error = ex.Message; }
        }
        var effective = Inherited().Values;
        foreach (var (key, value) in draft) effective[key] = value;
        foreach (var field in Fields)
        {
            var d = field.Definition;
            var locked = schema.Locked(d, effective);
            field.Available = !locked && schema.Visible(d, effective) && (GameScope || field is not ResourceItem);
            if (locked) field.Origin = d.LockedValue.ValueKind == JsonValueKind.Undefined
                ? "当前不生效" : $"当前强制使用 {d.Format(d.LockedValue)}";
        }
        var invalid = Fields.FirstOrDefault(f => f.Error.Length > 0);
        if (invalid != null)
        {
            Status = $"{invalid.Definition.Category} · {invalid.Error}";
            return;
        }
        try
        {
            var directory = DosMount.Normalize(DosDirectory);
            Preview = schema.Serialize(effective, GameScope ? Game.Root : null);
            Valid = true;
            if (!GameScope)
            {
                Status = Impact;
                return;
            }
            var cache = PortablePaths.Cache;
            Plan = LaunchPlan.Create(emulator, Game.Root, Game.Profile.Entry, cache, schema, effective, directory);
            Preview = Plan.Config;
            Status = "试运行不保存设置，游戏仍可能写回实际存档。";
        }
        catch (Exception ex) { Status = ex.Message; }
    }

    [RelayCommand]
    public void Reload()
    {
        if (!Valid) return;
        try { Build(ParameterSchema.Load(schemaPath), draft); }
        catch (Exception ex) { Status = $"无法加载定义，已保留草稿。{ex.Message}"; }
    }

    [RelayCommand]
    public void Save()
    {
        Update();
        if (!Valid) return;
        try
        {
            if (GameScope)
            {
                library.ApplySettings(schema, [new(Game, draft, BindingId) { DosDirectory = DosMount.Normalize(DosDirectory) }]);
                selectedGame = library.Load(Game.Profile.Id);
                Status = "已保存本游戏的运行设置和模板绑定。";
            }
            else
            {
                var id = library.SaveLayer(schema, editing!.Id == "" ? null : editing.Id, Name, draft);
                editing = library.Layer(id);
                Status = "已保存" + ScopeLabel + "设置。";
            }
        }
        catch (Exception ex) { Status = ex.Message; }
    }
}
