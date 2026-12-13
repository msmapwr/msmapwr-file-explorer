namespace MFE;

public sealed record FileEntry(string Path, string Name, bool Folder, long Size, DateTime Modified)
{
    private static readonly HashSet<string> Videos = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mov", ".mkv", ".avi", ".webm", ".wmv", ".m4v", ".mpeg", ".mpg", ".3gp" };
    private static readonly HashSet<string> Pictures = new(StringComparer.OrdinalIgnoreCase)
        { ".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp", ".heic", ".heif", ".avif", ".tif", ".tiff", ".ico", ".jpe", ".jfif" };
    private static readonly HashSet<string> Audio = new(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".wma", ".m4a", ".aac", ".flac", ".ogg", ".opus", ".aiff", ".alac" };
    public bool IsAudio => !Folder && Audio.GetAlternateLookup<ReadOnlySpan<char>>().Contains(Extension);
    private ReadOnlySpan<char> Extension => System.IO.Path.GetExtension(Name.AsSpan());
    public bool IsVideo => !Folder && Videos.GetAlternateLookup<ReadOnlySpan<char>>().Contains(Extension);
    public bool IsMedia => IsVideo || !Folder && Pictures.GetAlternateLookup<ReadOnlySpan<char>>().Contains(Extension);
    public string ModifiedText => Modified.ToLocalTime().ToString("g");
    public string Glyph => Folder ? "\uE8B7" : "\uE7C3";
    public string Detail => Folder ? "文件夹" : Size < 1024 ? $"{Size} B" : $"{Size / 1024d:N0} KB";
    public override string ToString() => Name;
}
