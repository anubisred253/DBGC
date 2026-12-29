namespace DBGC.Desktop;

public static class PortablePaths
{
    public static string Root { get; } = GetRoot(AppContext.BaseDirectory);
    public static string GetRoot(string directory)
    {
        var dir = new DirectoryInfo(directory);
        return dir is { Name: "MacOS", Parent.Name: "Contents" } &&
            dir.Parent.Parent?.Name.EndsWith(".app", StringComparison.OrdinalIgnoreCase) == true
            ? dir.Parent.Parent.Parent!.FullName : dir.FullName;
    }
    public static string Games => Path.Combine(Root, "Games");
    public static string Data => Path.Combine(Root, "Data");
    public static string Cache => Path.Combine(Data, "Cache");
}
