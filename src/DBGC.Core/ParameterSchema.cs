using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace DBGC.Core;

public sealed record DisplayCondition(string Id, string Op, JsonElement Value);

public sealed class ParameterDefinition
{
    public required string Id { get; init; }
    public required string Section { get; init; }
    public required string Key { get; init; }
    public required string Label { get; init; }
    public required string Help { get; init; }
    public required string Kind { get; init; }
    public required string Source { get; init; }
    public string Group { get; init; } = "basic";
    public string Category { get; init; } = "常用";
    public string[] AlsoIn { get; init; } = [];
    public bool WindowsOnly { get; init; }
    [JsonPropertyName("format")] public string? InputFormat { get; init; }
    public string Unit { get; init; } = "";
    public string[] Choices { get; init; } = [];
    public int? Min { get; init; }
    public int? Max { get; init; }
    public JsonElement Default { get; init; }
    public DisplayCondition? VisibleWhen { get; init; }
    public Dictionary<string, JsonElement[]> LockedWhen { get; init; } = [];
    public JsonElement LockedValue { get; init; }
    public string[] Requires { get; init; } = [];
    public string[] Conflicts { get; init; } = [];
    public string[] Related { get; init; } = [];
    public string On { get; init; } = "on";
    public string Off { get; init; } = "off";

    public JsonElement ParseDraft(string text)
    {
        if (Kind == "boolean" && bool.TryParse(text, out var flag))
            return JsonSerializer.SerializeToElement(flag);
        if ((Kind is "integer" or "choiceOrInteger") &&
            int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var n))
        {
            var number = JsonSerializer.SerializeToElement(n);
            Format(number);
            return number;
        }
        var value = JsonSerializer.SerializeToElement(text);
        Format(value);
        return value;
    }

    public string Format(JsonElement value)
    {
        if (Kind == "boolean" && value.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return value.GetBoolean() ? On : Off;
        if (Kind is "integer" or "choiceOrInteger")
        {
            if (value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var n) && n >= Min && n <= Max)
                return n.ToString(CultureInfo.InvariantCulture);
            if (Kind == "choiceOrInteger" && value.ValueKind == JsonValueKind.String && Choices.Contains(value.GetString()))
                return value.GetString()!;
            var alternative = Kind == "choiceOrInteger" ? " 或 " + string.Join("、", Choices) : "";
            throw new InvalidDataException($"{Label}需要 {Min} 至 {Max} 的整数{alternative}。");
        }
        if (value.ValueKind == JsonValueKind.String)
        {
            var text = value.GetString()!;
            if (Kind == "choice" && Choices.Contains(text)) return text;
            if (Kind == "file" && InputFormat is "mapper" or "soundfont")
            {
                if (Regex.IsMatch(text, @"\A[\p{L}\p{N}_-]+\.(?:map|sf2|sf3)\z") &&
                    (InputFormat == "mapper") == text.EndsWith(".map", StringComparison.Ordinal)) return text;
                throw new InvalidDataException($"请重新选择{Label}文件。");
            }
            if (Kind == "text" && !text.Any(char.IsControl))
            {
                bool size = Regex.IsMatch(text, @"\A[1-9][0-9]{0,4}x[1-9][0-9]{0,4}\z") &&
                    text.Split('x').All(v => ushort.TryParse(v, out _));
                bool valid = InputFormat switch
                {
                    null => true,
                    "size" => size || text is "default" or "small" or "medium" or "large" or "s" or "m" or "l",
                    "position" => text == "auto" || Regex.IsMatch(text, @"\A[0-9]{1,5},[0-9]{1,5}\z"),
                    "viewport" => size || text == "fit" ||
                        Regex.IsMatch(text, @"\A(?:[1-9][0-9]?|100)%\z") ||
                        Regex.IsMatch(text, @"\Arelative(?: (?:[2-9][0-9]|[12][0-9]{2}|300)%){2}\z"),
                    _ => false
                };
                if (!valid) throw new InvalidDataException($"{Label}格式不正确。{Help}");
                return text;
            }
            if (Kind is "file" or "directory" && !text.Any(char.IsControl) &&
                !Path.IsPathRooted(text) && !text.Contains(':') && !text.Contains('\\') &&
                !text.Split('/').Contains("..")) return text;
        }
        throw new InvalidDataException($"{Label}的值或类型不正确。");
    }
}

public sealed class ParameterSchema
{
    public required string Version { get; init; }
    public required string[] Platforms { get; init; }
    public required string DefaultSource { get; init; }
    public required ParameterDefinition[] Parameters { get; init; }

    public static string FilePath => Path.Combine(AppContext.BaseDirectory, "schemas", "staging", "0.83.json");
    public static ParameterSchema Load(string? path = null) => Parse(File.ReadAllText(path ?? FilePath));

    public static ParameterSchema Parse(string json)
    {
        var schema = JsonSerializer.Deserialize<ParameterSchema>(json, new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase, AllowDuplicateProperties = false,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
        }) ?? throw new InvalidDataException("定义为空。");
        if (schema.Version != "0.83" || schema.Platforms is not { Length: > 0 } ||
            schema.Parameters is not { Length: > 0 } || string.IsNullOrWhiteSpace(schema.DefaultSource))
            throw new InvalidDataException("参数定义版本或平台无效。");

        var all = new Dictionary<string, ParameterDefinition>();
        static bool Safe(string s) => !string.IsNullOrEmpty(s) && Regex.IsMatch(s, @"\A[a-z0-9_]+\z");
        foreach (var p in schema.Parameters)
        {
            if (!Safe(p.Section) || !Safe(p.Key) || p.Section == "autoexec" || p.Id != $"{p.Section}.{p.Key}" ||
                !all.TryAdd(p.Id, p)) throw new InvalidDataException($"参数 ID 重复或无效：{p.Id}");
            bool numeric = p.Kind is "integer" or "choiceOrInteger";
            bool choice = p.Kind is "choice" or "choiceOrInteger";
            if (p.Kind is not ("boolean" or "integer" or "choice" or "choiceOrInteger" or "text" or "file" or "directory") ||
                string.IsNullOrWhiteSpace(p.Category) ||
                p.InputFormat is not (null or "size" or "position" or "viewport" or "display" or "mapper" or "soundfont") ||
                p.Group is not ("basic" or "advanced") || string.IsNullOrWhiteSpace(p.Label) ||
                string.IsNullOrWhiteSpace(p.Help) || string.IsNullOrWhiteSpace(p.Source) ||
                (numeric ? p.Min == null || p.Max == null || p.Min > p.Max : p.Min != null || p.Max != null) ||
                choice != (p.Choices.Length > 0) || p.Choices.Distinct().Count() != p.Choices.Length ||
                p.Choices.Any(c => string.IsNullOrWhiteSpace(c) || c.Any(char.IsControl)) ||
                !Safe(p.On) || !Safe(p.Off) || p.On == p.Off)
                throw new InvalidDataException($"参数类型、范围或选项无效：{p.Id}");
            if (p.Default.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined)) p.Format(p.Default);
        }
        var done = new HashSet<string>();
        var visiting = new HashSet<string>();
        void Visit(string id)
        {
            if (done.Contains(id)) return;
            if (!all.TryGetValue(id, out var p)) throw new InvalidDataException($"缺少引用：{id}");
            if (!visiting.Add(id)) throw new InvalidDataException($"循环依赖：{id}");
            foreach (var dep in p.Requires) Visit(dep);
            if (p.LockedValue.ValueKind != JsonValueKind.Undefined)
            {
                if (p.LockedWhen.Count == 0) throw new InvalidDataException($"缺少锁定条件：{id}");
                p.Format(p.LockedValue);
            }
            foreach (var (key, options) in p.LockedWhen)
            {
                Visit(key);
                if (options.Length == 0) throw new InvalidDataException($"锁定条件为空：{id}");
                foreach (var option in options) all[key].Format(option);
            }
            if (p.VisibleWhen is { } condition)
            {
                Visit(condition.Id);
                if (condition.Op is not ("eq" or "ne")) throw new InvalidDataException("仅支持 eq 和 ne。");
                all[condition.Id].Format(condition.Value);
            }
            foreach (var other in p.Conflicts.Concat(p.Related))
                if (id == other || !all.ContainsKey(other)) throw new InvalidDataException($"引用无效：{other}");
            visiting.Remove(id);
            done.Add(id);
        }
        foreach (var id in all.Keys) Visit(id);
        return schema;
    }

    // All parent conditions must match. A lock never changes the saved overrides.
    public bool Locked(ParameterDefinition p, IReadOnlyDictionary<string, JsonElement> values) =>
        p.LockedWhen.Count > 0 && p.LockedWhen.All(pair =>
        {
            if (!values.TryGetValue(pair.Key, out var value))
                value = Parameters.Single(x => x.Id == pair.Key).Default;
            return pair.Value.Any(option => JsonElement.DeepEquals(value, option));
        });

    public bool Visible(ParameterDefinition p, IReadOnlyDictionary<string, JsonElement> values)
    {
        if (p.WindowsOnly && !OperatingSystem.IsWindows()) return false;
        if (p.VisibleWhen is not { } condition) return true;
        var parent = Parameters.Single(x => x.Id == condition.Id);
        if (!Visible(parent, values) || Locked(parent, values)) return false;
        if (!values.TryGetValue(condition.Id, out var value)) value = parent.Default;
        return (condition.Op == "eq") == JsonElement.DeepEquals(value, condition.Value);
    }

    public string Serialize(IReadOnlyDictionary<string, JsonElement> overrides, string? gameRoot = null)
    {
        var output = new StringBuilder();
        string? section = null;
        foreach (var p in Parameters.OrderBy(p => p.Id, StringComparer.Ordinal))
        {
            if (!Visible(p, overrides)) continue;
            JsonElement value;
            if (Locked(p, overrides))
            {
                if (p.LockedValue.ValueKind == JsonValueKind.Undefined) continue;
                value = p.LockedValue;
            }
            else if (!overrides.TryGetValue(p.Id, out value))
            {
                if (gameRoot != null && p.InputFormat == "soundfont")
                    throw new InvalidDataException("请在 MIDI 分类选择 FluidSynth 音色库（SF2 或 SF3）。");
                continue;
            }
            if (p.Conflicts.Any(overrides.ContainsKey) || p.Requires.Any(id => !overrides.ContainsKey(id)))
                throw new InvalidDataException($"{p.Label}存在互斥参数或缺少依赖。");
            if (section != p.Section)
            {
                section = p.Section;
                output.Append($"[{section}]\r\n");
            }
            var text = p.Format(value);
            if (gameRoot != null && p.Kind == "file" && p.InputFormat is "mapper" or "soundfont")
            {
                text = GameFiles.ResourcePath(gameRoot, text);
                if (!File.Exists(text)) throw new FileNotFoundException($"找不到{p.Label}，请重新选择文件。", text);
            }
            output.Append($"{p.Key} = {text}\r\n");
        }
        return output.ToString();
    }
}
