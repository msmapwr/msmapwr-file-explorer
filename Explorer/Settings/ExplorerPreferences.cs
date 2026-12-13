using System.IO;
using System.Text.Json;
using Microsoft.UI.Xaml;

namespace MFE;

internal enum Shortcut { Palette, Settings, Search, Filter, Split }

internal sealed class ExplorerPreferences
{
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Msmapwr File Explorer", "settings.json");

    internal static readonly Dictionary<Shortcut, string> Labels = new()
    {
        [Shortcut.Palette] = "命令面板",
        [Shortcut.Settings] = "设置",
        [Shortcut.Search] = "搜索文件和文件夹",
        [Shortcut.Filter] = "筛选当前目录",
        [Shortcut.Split] = "切换单双栏"
    };

    public ElementTheme Theme { get; set; }
    public bool ShowSidebar { get; set; } = true;
    public int LeftPercent { get; set; } = 50;
    public Dictionary<Shortcut, string> Keys { get; set; } = new()
    {
        [Shortcut.Palette] = "Ctrl+Shift+P",
        [Shortcut.Settings] = "Ctrl+K",
        [Shortcut.Search] = "Ctrl+F",
        [Shortcut.Filter] = "Ctrl+Shift+F",
        [Shortcut.Split] = "Ctrl+Shift+S"
    };

    internal string? Validate()
    {
        if (!Enum.IsDefined(Theme) || LeftPercent is < 30 or > 70 || LeftPercent % 10 != 0 || Keys == null || Keys.Count != Labels.Count)
            return "设置内容无效。";

        HashSet<string> seen = [];
        foreach (var (command, label) in Labels)
        {
            if (!Keys.TryGetValue(command, out var value) || string.IsNullOrWhiteSpace(value))
                return $"请填写「{label}」的快捷键。";
            string input = value.Replace(" ", "").ToUpperInvariant();
            if (input.Length == 0 || !char.IsAsciiLetter(input[^1]) || input[..^1] is not ("CTRL+" or "CTRL+SHIFT+"))
                return $"「{label}」需要 Ctrl 或 Ctrl+Shift 加一个英文字母。";
            string key = (input.Length == 6 ? "Ctrl+" : "Ctrl+Shift+") + input[^1];
            if (key is "Ctrl+A" or "Ctrl+C" or "Ctrl+V" or "Ctrl+X" or "Ctrl+Z" or "Ctrl+Y" or "Ctrl+L" or "Ctrl+Shift+N")
                return $"{key} 已保留，请换一个组合。";
            if (!seen.Add(key)) return $"{key} 重复，请为每个命令选择不同的快捷键。";
            Keys[command] = key;
        }
        return null;
    }

    internal static ExplorerPreferences Load(out string warning) => Read(FilePath, out warning);

    internal static ExplorerPreferences Read(string path, out string warning)
    {
        warning = "";
        if (!File.Exists(path)) return new();
        try
        {
            var settings = JsonSerializer.Deserialize<ExplorerPreferences>(File.ReadAllText(path));
            if (settings != null && settings.Validate() == null) return settings;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { }
        warning = "无法读取设置，已使用默认值。原设置文件未修改。";
        return new();
    }

    internal Task SaveAsync() => WriteAsync(FilePath);

    internal async Task WriteAsync(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            await File.WriteAllTextAsync(temp, JsonSerializer.Serialize(this));
            File.Move(temp, path, true);
        }
        finally { File.Delete(temp); }
    }
}
