using System.IO;

namespace MFE;

public sealed record DriveOverview(string Root, string Label, string Capacity, double Used)
{
    public override string ToString() => Label;

    public static DriveOverview[] Read()
    {
        var results = new List<DriveOverview>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType is not (DriveType.Fixed or DriveType.Removable or DriveType.Ram) || !drive.IsReady)
                    continue;
                long total = drive.TotalSize;
                long free = drive.AvailableFreeSpace;
                string label = drive.VolumeLabel;
                if (string.IsNullOrWhiteSpace(label))
                    label = drive.DriveType == DriveType.Removable ? "可移动磁盘" : "本地磁盘";
                results.Add(new(drive.Name, $"{label} ({drive.Name[..2]})",
                    $"{Format(free)} 可用，共 {Format(total)}", total == 0 ? 0 : 100d * (total - free) / total));
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                // An unavailable volume must not prevent other drives from appearing.
            }
        }
        return results.ToArray();
    }

    private static string Format(long bytes) => bytes >= 1L << 30
        ? $"{bytes / (double)(1L << 30):0.##} GB"
        : $"{bytes / (double)(1L << 20):0.##} MB";
}
