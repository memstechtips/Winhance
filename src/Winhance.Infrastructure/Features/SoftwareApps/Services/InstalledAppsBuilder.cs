using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Core.Features.SoftwareApps.Utilities;

namespace Winhance.Infrastructure.Features.SoftwareApps.Services;

// Joins what each source knows about one app. winget matches a program by its Uninstall key (ProductCodes) and a Store
// app by its family name; the catalog adds the ids Winhance already curates for apps winget did not match.
internal static class InstalledAppsBuilder
{
    internal const string ProgramKeyPrefix = "reg:";
    internal const string StoreKeyPrefix = "appx:";

    internal static List<InstalledApp> Build(
        IReadOnlyList<UninstallEntry> programs,
        IReadOnlyList<StorePackage> storePackages,
        IReadOnlyList<WinGetInstalledPackage> winGetPackages,
        IReadOnlySet<string> chocoInstalled,
        IReadOnlyDictionary<string, string> chocoOutdated,
        IReadOnlyList<ItemDefinition> catalog,
        IReadOnlyDictionary<string, StoreCatalogUpdate> storeUpdates,
        Action<string>? traceStoreApp = null)
    {
        var byProductCode = new Dictionary<string, WinGetInstalledPackage?>(StringComparer.OrdinalIgnoreCase);
        var byFamilyName = new Dictionary<string, WinGetInstalledPackage>(StringComparer.OrdinalIgnoreCase);
        foreach (var package in winGetPackages)
        {
            foreach (var code in package.ProductCodes)
            {
                // Several editions can share an uninstall key. Enumeration order cannot identify the edition.
                if (!byProductCode.TryAdd(code, package) && byProductCode[code] is { } previous
                    && !string.Equals(previous.Id, package.Id, StringComparison.OrdinalIgnoreCase))
                    byProductCode[code] = null;
            }
            foreach (var family in package.PackageFamilyNames)
                byFamilyName.TryAdd(family, package);
        }

        var apps = new List<InstalledApp>();
        foreach (var entry in programs)
        {
            var winGet = byProductCode.GetValueOrDefault(entry.KeyName);
            // Reject a conflicting correlation before it can supply an update or merge two UI rows.
            if (winGet?.SourceName is not null && (ConflictsWithCatalog(winGet, entry, catalog)
                || IsFreeOfferForPaidEdition(entry.DisplayName, winGet.Name, winGet.Id)))
                winGet = null;
            var definition = catalog.FirstOrDefault(d =>
                (InstalledStatus.MatchesUninstallEntry(d, entry)
                    || (winGet?.SourceName is not null && MatchesPackage(d, winGet) && !HasFingerprint(d)))
                && !IsFreeOfferForPaidEdition(entry.DisplayName, d.Name, d.WinGetPackageId?.FirstOrDefault(), d.ChocoPackageId));
            apps.Add(WithSources(new InstalledApp($"{ProgramKeyPrefix}{(entry.PerUser ? "user" : "machine")}:{entry.KeyName}", entry.DisplayName, InstalledAppKind.Program)
            {
                Publisher = entry.Publisher,
                Version = entry.Version,
                InstalledOn = entry.InstalledOn,
                SizeBytes = entry.SizeBytes,
                RegistryKeyName = entry.KeyName,
            }, winGet, definition, chocoInstalled, chocoOutdated, null, null));
        }

        var programNames = new HashSet<string>(programs.Select(p => p.DisplayName), StringComparer.OrdinalIgnoreCase);
        var storeNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var package in storePackages)
        {
            if (package.IsFramework || package.IsResource || package.IsSystem
                || programNames.Contains(package.DisplayName) || !storeNames.Add(package.Name))
                continue;

            var winGet = byFamilyName.GetValueOrDefault(package.FamilyName);
            var definition = FindDefinition(package, catalog, winGet);
            apps.Add(WithSources(new InstalledApp($"{StoreKeyPrefix}{package.FamilyName}", package.DisplayName, InstalledAppKind.StoreApp)
            {
                Publisher = package.Publisher,
                Version = package.Version,
                InstalledOn = package.InstalledOn,
                PackageName = package.Name,
            }, winGet, definition, chocoInstalled, chocoOutdated, storeUpdates.GetValueOrDefault(package.FamilyName), traceStoreApp));
        }

        return apps.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    // The Store apps Winhance can ask the Store catalog about, from the curated catalog or winget's msstore mapping.
    internal static List<StoreCatalogApp> StoreCatalogApps(
        IReadOnlyList<StorePackage> storePackages,
        IReadOnlyList<ItemDefinition> catalog,
        IReadOnlyList<WinGetInstalledPackage>? winGetPackages = null)
    {
        var byFamilyName = new Dictionary<string, WinGetInstalledPackage>(StringComparer.OrdinalIgnoreCase);
        if (winGetPackages is not null)
        {
            foreach (var package in winGetPackages)
            {
                foreach (var family in package.PackageFamilyNames)
                    byFamilyName.TryAdd(family, package);
            }
        }

        return storePackages
            .Where(p => !p.IsFramework && !p.IsResource && !p.IsSystem)
            .Select(p =>
            {
                var winGet = byFamilyName.GetValueOrDefault(p.FamilyName);
                var storeId = FindDefinition(p, catalog, winGet)?.MsStoreId
                    ?? (winGet?.SourceName == WinGetSources.MsStore && !string.IsNullOrWhiteSpace(winGet.Id) ? winGet.Id : null);
                return (p.FamilyName, StoreId: storeId);
            })
            .Where(x => x.StoreId is not null)
            .DistinctBy(x => x.FamilyName, StringComparer.OrdinalIgnoreCase)
            .Select(x => new StoreCatalogApp(x.StoreId!, x.FamilyName))
            .ToList();
    }

    private static ItemDefinition? FindDefinition(StorePackage package, IReadOnlyList<ItemDefinition> catalog, WinGetInstalledPackage? winGet = null) =>
        catalog.FirstOrDefault(d =>
            d.AppxPackageName?.Contains(package.Name, StringComparer.OrdinalIgnoreCase) == true
            || (winGet?.SourceName == WinGetSources.MsStore
                && string.Equals(d.MsStoreId, winGet.Id, StringComparison.OrdinalIgnoreCase)));

    // Only reject an explicit edition conflict. A product name alone cannot establish a licence.
    private static bool IsFreeOfferForPaidEdition(string installed, string offered, string? winGetId, string? chocoId = null)
    {
        static string[] Words(string value) =>
            value.Split([' ', '-', '(', ')', '.', '_', '[', ']', ':', '/', '+', ','], StringSplitOptions.RemoveEmptyEntries);

        static bool IsFree(string word) =>
            word.Equals("Free", StringComparison.OrdinalIgnoreCase)
            || word.Equals("Freeware", StringComparison.OrdinalIgnoreCase)
            || word.Equals("Trial", StringComparison.OrdinalIgnoreCase);

        var words = Words(installed);
        if (words.Any(IsFree) || !words.Any(w => w.Equals("Pro", StringComparison.OrdinalIgnoreCase)
            || w.Equals("Professional", StringComparison.OrdinalIgnoreCase)
            || w.Equals("Premium", StringComparison.OrdinalIgnoreCase)
            || w.Equals("Enterprise", StringComparison.OrdinalIgnoreCase)))
            return false;

        // Some manifests use a generic display name. Ignore the publisher segment in a WinGet ID.
        var product = winGetId is null ? "" : winGetId[(winGetId.IndexOf('.') + 1)..];
        return Words(offered).Any(IsFree) || Words(product).Any(IsFree)
            || (chocoId is not null && Words(chocoId).Any(IsFree));
    }

    private static bool ConflictsWithCatalog(WinGetInstalledPackage package, UninstallEntry entry, IReadOnlyList<ItemDefinition> catalog)
    {
        var found = false;
        foreach (var definition in catalog)
        {
            if (!MatchesPackage(definition, package))
                continue;

            if (!HasFingerprint(definition) || InstalledStatus.MatchesUninstallEntry(definition, entry))
                return false;

            found = true;
        }
        return found;
    }

    private static bool HasFingerprint(ItemDefinition definition) =>
        !string.IsNullOrEmpty(definition.RegistryDisplayName) || !string.IsNullOrEmpty(definition.RegistrySubKeyName);

    private static bool MatchesPackage(ItemDefinition definition, WinGetInstalledPackage package) =>
        definition.WinGetPackageId?.Contains(package.Id, StringComparer.OrdinalIgnoreCase) == true
        || (package.SourceName == WinGetSources.MsStore && string.Equals(definition.MsStoreId, package.Id, StringComparison.OrdinalIgnoreCase));

    // An app Chocolatey installed takes its update from Chocolatey: winget updating it behind Chocolatey's back leaves
    // choco's own record on the old version. A winget update is checked against winget's own installed version and
    // shown beside it: an Uninstall key can number the same install differently (a .NET SDK's key carries a bundle
    // version like 10.4.226.50611, not the SDK version winget names). A Store app's AppX version is what Windows has
    // installed, so the offer is checked against the higher of the two and the higher one is shown: winget's installed
    // version lags a fresh update while its COM server is still running. A Store
    // app winget has no update for takes the Store catalog's, shown against the bundle version that catalog numbers by.
    // An app also published outside the Store (Terminal on GitHub) can carry a bundle from there, numbered on its own
    // scheme (1.24 against the Store's 3001.24), so for an app winget maps to its own source a Store offer counts only
    // when both bundles share the leading number.
    private static InstalledApp WithSources(
        InstalledApp app, WinGetInstalledPackage? winGet, ItemDefinition? definition,
        IReadOnlySet<string> chocoInstalled, IReadOnlyDictionary<string, string> chocoOutdated, StoreCatalogUpdate? storeUpdate,
        Action<string>? trace)
    {
        var winGetId = winGet?.SourceName == WinGetSources.WinGet ? winGet.Id : definition?.WinGetPackageId?.FirstOrDefault();
        var msStoreId = winGet?.SourceName == WinGetSources.MsStore ? winGet.Id : definition?.MsStoreId ?? storeUpdate?.StoreId;
        var chocoId = definition?.ChocoPackageId;
        var installedByChocolatey = chocoId is not null && chocoInstalled.Contains(chocoId);
        // winget names the version "Unknown" when the Uninstall key has no DisplayVersion, and still flags an update. The
        // winget CLI hides those unless --include-unknown is passed, so an update needs the app's own version to beat.
        var winGetUnknown = string.Equals(winGet?.Version?.Trim(), "Unknown", StringComparison.OrdinalIgnoreCase);
        var winGetVersion = winGetUnknown ? app.Version : winGet?.Version;
        var hasIndependentVersion = app.Kind == InstalledAppKind.StoreApp
            || string.Equals(app.RegistryKeyName, UninstallRegistryReader.WebViewKey, StringComparison.OrdinalIgnoreCase);
        var installedVersion = hasIndependentVersion && (winGetVersion is null || PackageVersion.Compare(app.Version, winGetVersion) > 0)
            ? app.Version
            : winGetVersion;
        var winGetUpdate = !installedByChocolatey && winGet?.AvailableVersion is { } offered
            && (winGetUnknown ? PackageVersion.Compare(offered, installedVersion) > 0 : PackageVersion.IsUpdate(offered, installedVersion));
        var storeOffer = storeUpdate is not null
            && (winGet?.SourceName != WinGetSources.WinGet
                || storeUpdate.InstalledVersion is null
                || storeUpdate.AvailableVersion is null
                || LeadingNumber(storeUpdate.InstalledVersion) == LeadingNumber(storeUpdate.AvailableVersion));
        var (updateVia, availableVersion, version) =
            installedByChocolatey && chocoOutdated.TryGetValue(chocoId!, out var chocoVersion) ? (PackageSources.Chocolatey, chocoVersion, app.Version)
            : winGetUpdate && winGet!.SourceName == WinGetSources.WinGet ? (PackageSources.WinGet, winGet.AvailableVersion, installedVersion ?? app.Version)
            : winGetUpdate && winGet!.SourceName == WinGetSources.MsStore ? (PackageSources.MsStore, winGet.AvailableVersion, installedVersion ?? app.Version)
            : !installedByChocolatey && storeOffer && msStoreId is not null ? (PackageSources.MsStore, storeUpdate!.AvailableVersion, storeUpdate.InstalledVersion ?? app.Version)
            : (PackageSources.None, (string?)null, app.Version);
        if (winGet?.AvailableVersion is not null || storeUpdate is not null)
        {
            var storeSource = storeUpdate is null ? "Store bundle"
                : storeUpdate.AvailableVersion is null ? "Store CLI" : "Store bundle";
            trace?.Invoke($"{app.Name}: AppX {app.Version}, winget {winGet?.Id ?? "none"} ({winGet?.SourceName ?? "no source"}) "
                + $"{winGet?.Version ?? "?"} -> {winGet?.AvailableVersion ?? "none"}, {storeSource} {storeUpdate?.InstalledVersion ?? "?"} -> "
                + $"{(storeUpdate is null ? "none" : storeUpdate.AvailableVersion ?? "unknown")}, update via {updateVia} {availableVersion ?? ""}".TrimEnd());
        }
        return app with
        {
            Version = version,
            WinGetId = winGetId,
            MsStoreId = msStoreId,
            ChocoId = chocoId,
            InstalledByChocolatey = installedByChocolatey,
            UpdateVia = updateVia,
            AvailableVersion = availableVersion,
            CatalogId = definition?.Id,
        };
    }

    private static string LeadingNumber(string version) => version.Split('.')[0];
}
