using Microsoft.Win32;
using Winhance.Core.Features.Common.Enums;

namespace Winhance.Core.Features.Common.Catalog;

// Declared ONCE per setting and carries no values; AppliesTo restricts it to build ranges so one setting can carry
// an OS-specific mechanism.
public abstract record Target(string Key)
{
    public IReadOnlyList<BuildRange> AppliesTo { get; init; } = [];

    // What a keyed selection's target writes for the chosen key; Key for every other setting.
    public OptionValue From { get; init; }

    public bool IsActiveOn(WinBuild build) => AppliesTo.Count == 0 || AppliesTo.Any(r => r.Contains(build));
}

// Multiple Paths = a mirror (write all, read the first non-null).
public record RegTarget(
    string Key,
    IReadOnlyList<string> Paths,
    string? ValueName,
    RegistryValueKind Type = RegistryValueKind.DWord) : Target(Key)
{
    public RegTarget(string path, string valueName, RegistryValueKind type = RegistryValueKind.DWord)
        : this(valueName, [path], valueName, type) { }

    public RegTarget(IReadOnlyList<string> paths, string valueName, RegistryValueKind type = RegistryValueKind.DWord)
        : this(valueName, paths, valueName, type) { }

    public bool IsGroupPolicy { get; init; } = Paths.Any(IsPolicyPath);
    public bool Overrides { get; init; }                // a present value decides the state over the other targets, like a policy does
    public bool ApplyOnly { get; init; }                // written on apply but NOT read on detect (a sync/mirror key)
    public bool ReadOnly { get; init; }                 // read, NEVER written: seeds a card or finds a keyed selection's key
    public bool ClearedOnApply { get; init; }           // ReadOnly whose value an effect clears: documented as written
    public int? LockWhenValue { get; init; }            // apply-only: ACL-lock the key after writing THIS value (null = never lock)
    public int? ByteIndex { get; init; }                // REG_BINARY surgical edit
    public byte? BitMask { get; init; }                 // bit-within-byte
    public bool ByteOnly { get; init; }                 // single-byte edit, preserve rest
    public string? CompositeStringKey { get; init; }    // packed-string sub-key
    public int? StringFlagMask { get; init; }           // decimal-string flags: bit test/edit
    public int StringFlagAbsentBase { get; init; }      // flags assumed when the value is absent (OS default)
    public string? ListItem { get; init; }              // one entry of a ";"-separated list: present or not
    public string ListPrefix { get; init; } = "";       // the list's fixed lead-in ("hide:")
    public bool PerNetworkInterface { get; init; }      // reads subkeys: absent subkeys skipped; disagreeing subkeys return TargetReading.Absent
    public bool PerMonitor { get; init; }               // reads subkeys: absent subkeys skipped; disagreeing subkeys return TargetReading.Absent

    // Windows ships no group policy, so a value under SOFTWARE\Policies exists only because something set one. The
    // CurrentVersion\Policies keys look alike but are Windows' own and ship populated.
    public static bool IsPolicyPath(string path) =>
        path.Contains(@"\SOFTWARE\Policies\", StringComparison.OrdinalIgnoreCase);
}

// Settings reads this value through SystemParametersInfo, not the registry, until the next sign-in.
public sealed record MessageDurationTarget() : RegTarget(
    "MessageDuration", [@"HKEY_CURRENT_USER\Control Panel\Accessibility"], "MessageDuration", RegistryValueKind.DWord);

public sealed record PowerCfgTarget(
    string Key,
    string SubgroupGuid,
    string SettingGuid,
    PowerModeSupport Mode) : Target(Key)
{
    public string? Units { get; init; }
    public RegTarget? EnablementKey { get; init; }      // unhide a hidden powercfg setting before query
    public bool CheckForHardwareControl { get; init; }
}

// Every catalog power setting writes AC and DC separately; Both writes one value to each.
public enum PowerModeSupport
{
    Both,
    Separate,
}

public sealed record TaskTarget(string Key, string TaskPath) : Target(Key);

// Windows records the slideshow folder as a shell item list in SlideshowDirectoryPath1 and keeps it after the
// slideshow stops, so it counts only while BackgroundType is 2. Applied through IDesktopWallpaper.
public sealed record DesktopSlideshowTarget(string Key) : Target(Key);

// One box of Windows Settings' DNS dialog: a server slot's address, or that server's DNS-over-HTTPS mode, template or
// plaintext fallback. Windows keeps the addresses in each adapter's NameServer value (Tcpip, Tcpip6) and the
// encryption per adapter and server under Dnscache.
public sealed record DnsTarget(string Key, DnsSlot Slot, DnsPart Part = DnsPart.Address) : Target(Key);

public enum DnsSlot
{
    Preferred,
    Alternate,
    Preferred6,
    Alternate6,
}

public enum DnsPart
{
    Address,
    Encryption,
    Template,
    Fallback,
}

public abstract record AutounattendTarget(string Key) : Target(Key);

// Path is slash-separated below the component.
public sealed record AutounattendElement(string Key, string Pass, string Component, string Path) : AutounattendTarget(Key);

// The processorArchitecture attribute every component carries.
public sealed record AutounattendArchitecture(string Key, string Architecture) : AutounattendTarget(Key);

// Scripts the user wrote, each carried as its own file and run by Winhancements.ps1 in the section Run names.
public sealed record AutounattendScript(string Key, RunContext Run) : AutounattendTarget(Key);

// A choice WIMUtil applies to the installation media when it generates the file; nothing is written into the XML.
public sealed record AutounattendMedia(string Key) : AutounattendTarget(Key);
