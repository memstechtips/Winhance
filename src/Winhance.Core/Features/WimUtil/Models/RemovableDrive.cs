namespace Winhance.Core.Features.WimUtil.Models;

// BusType is the disk's connection as MSFT_Disk reports it ("USB", "NVMe", ...). It is the filter
// that keeps internal disks off the list; the picker shows only USB drives and never displays it,
// so the log line that lists every disk is where the other names surface. HasRemovableMedia is the
// device's removable-media bit, which flash drives set and USB hard drives and SSDs do not.
// UniqueId is MSFT_Disk's identifier for the physical disk, so two sticks of one model still differ;
// IsBoot is the disk Windows boots from.
public sealed record RemovableDrive(
    int DiskNumber,
    string Model,
    long SizeBytes,
    string BusType,
    bool IsSystemDisk,
    bool HasRemovableMedia,
    string UniqueId = "",
    bool IsBoot = false)
{
    public double SizeGigabytes => SizeBytes / (1024.0 * 1024 * 1024);

    // What the device picker shows. GB is the unit symbol in every shipped language, so this needs
    // no localization pass of its own. BusType is left out: every row in the picker is a USB drive.
    public string DriveLetters { get; init; } = string.Empty;

    public string DisplayName => $"#{DiskNumber} {DriveLetters}{Model} - {SizeGigabytes:F1} GB";
}
