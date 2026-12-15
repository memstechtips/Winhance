using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Winhance.Infrastructure.Features.Autounattend.Helpers;
using Winhance.Core.Features.Common.Catalog;
using Winhance.Core.Features.Common.Interfaces;
using Winhance.Core.Features.WimUtil.Interfaces;
using Winhance.Core.Features.WimUtil.Models;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.SoftwareApps.Catalogs;
using Winhance.Core.Features.SoftwareApps.Models;
using Winhance.Infrastructure.Features.Autounattend;
using Winhance.Infrastructure.Features.Autounattend.Services;

namespace Winhance.Infrastructure.Features.WimUtil.Services;

// Everything an answer file can be checked for before Windows Setup sees it. Schema validity is
// out of reach (Windows SIM, a GUI that needs the image's catalog, is the only validator), so the
// rules cover the structure every known generator emits and the scripts the file carries. The
// report gates nothing; it only says how confident the verdict is.
internal sealed class AnswerFileValidator(IFileSystemService files, IPowerShellRunner powerShell) : IAnswerFileValidator
{
    private static readonly XNamespace Unattend = AutounattendDocument.Unattend;

    // Documented in the unattend reference: Path caps at 259, FirstLogonCommands CommandLine at
    // 1024, Order is an integer from 1 through 500. Nothing documents duplicate Orders, so that one
    // stays a warning. wcm:action is not checked: the docs never require it and the shipped
    // template omits it on FirstLogonCommands and works.
    private const int PathCap = 259;
    private const int CommandLineCap = 1024;
    private const int OrderMax = 500;

    // No progress task runs during the check, so there is no Cancel button; without this bound a
    // hung powershell.exe would hang the check forever. The runner kills the tree on cancellation.
    private const int ParseTimeoutSeconds = 30;

    private static readonly string[] Passes = ["windowsPE", "offlineServicing", "generalize", "specialize", "auditSystem", "auditUser", "oobeSystem"];
    private static readonly string[] Architectures = ["x86", "amd64", "arm64"];
    private static readonly string[] ComponentAttributes = ["name", "processorArchitecture", "publicKeyToken", "language", "versionScope"];
    private static readonly string[] RegistryRoots = ["HKLM", "HKCU", "HKCR", "HKU", "HKCC", "HKEY_LOCAL_MACHINE", "HKEY_CURRENT_USER", "HKEY_CLASSES_ROOT", "HKEY_USERS", "HKEY_CURRENT_CONFIG"];

    // Folders only an extractor creates: a -File target under one must be carried by the same XML.
    private static readonly string[] ExtractorFolders = [@"C:\ProgramData\Winhance\Unattend\Scripts\", @"C:\Windows\Setup\Scripts\"];

    private static readonly (string Owner, string[] Passes)[] DeploymentAndSetup =
    [
        ("Microsoft-Windows-Deployment", new[] { "specialize", "auditUser" }),
        ("Microsoft-Windows-Setup", new[] { "windowsPE" }),
    ];

    private static readonly (string Owner, string[] Passes)[] ShellSetup =
    [
        ("Microsoft-Windows-Shell-Setup", new[] { "oobeSystem" }),
    ];

    private static readonly Dictionary<string, CommandList> CommandLists = new(StringComparer.Ordinal)
    {
        ["RunSynchronous"] = new("RunSynchronousCommand", "Path", PathCap, DeploymentAndSetup),
        ["RunAsynchronous"] = new("RunAsynchronousCommand", "Path", PathCap, DeploymentAndSetup),
        ["FirstLogonCommands"] = new("SynchronousCommand", "CommandLine", CommandLineCap, ShellSetup),
        ["LogonCommands"] = new("AsynchronousCommand", "CommandLine", 0, ShellSetup),
    };

    // Setup's own reader accepts code-page declarations such as windows-1252; .NET only knows
    // them once the provider is registered.
    static AnswerFileValidator() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    private static readonly Regex CmdWrapper = new(
        @"^""?(?:[^""\s]*[\\/])?cmd(?:\.exe)?""?\s",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex FileArgument = new(
        @"-File\s+(?:""(?<path>[^""]+)""|(?<path>\S+))",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static readonly Regex RegistryCommand = new(
        @"^reg(?:\.exe)?\s+(?:add|delete)\s+""?(?<key>[^""\s]+)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // The accounts card's name rule, without TextRule.Matches' trim: a Name element is checked as the file spells it.
    private static readonly Regex AccountName = new(
        "^(?![. ]+$)[^\"/\\\\\\[\\]:;|=,+*?<>]{1,20}$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex InstallAppsList = new(
        @"\$apps\s*=\s*'(?<ids>[^']+)'",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private static readonly Regex RegValueLine = new(
        @"^(?:@|""(?:[^""\\]|\\.)*"")=(?:-|""(?:[^""\\]|\\.)*""|dword:[0-9A-Fa-f]{1,8}|qword:[0-9A-Fa-f]{1,16}|hex(?:\([0-9A-Fa-f]+\))?:.*)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Cap 0 means no documented limit.
    private sealed record CommandList(string ItemName, string TextName, int Cap, (string Owner, string[] Passes)[] Homes);

    private sealed class Findings
    {
        public List<AnswerFileFinding> Items { get; } = [];

        public void Error(AnswerFileRule rule, string location, string detail) =>
            Items.Add(new AnswerFileFinding(rule, AnswerFileSeverity.Error, location, detail));

        public void Warning(AnswerFileRule rule, string location, string detail) =>
            Items.Add(new AnswerFileFinding(rule, AnswerFileSeverity.Warning, location, detail));
    }

    public async Task<AnswerFileReport> ValidateAsync(string xmlPath, CancellationToken cancellationToken = default)
    {
        var findings = new Findings();

        byte[] bytes;
        try
        {
            bytes = await files.ReadAllBytesAsync(xmlPath, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            findings.Error(AnswerFileRule.FileUnreadable, xmlPath, ex.Message);
            return new AnswerFileReport(findings.Items);
        }

        XDocument doc;
        try
        {
            doc = Parse(bytes);
        }
        catch (XmlException ex)
        {
            findings.Error(AnswerFileRule.NotWellFormed, "line " + ex.LineNumber.ToString(CultureInfo.InvariantCulture), ex.Message);
            return new AnswerFileReport(findings.Items);
        }

        var root = doc.Root!;
        if (root.Name != Unattend + "unattend")
        {
            findings.Error(AnswerFileRule.WrongRoot, Location(root), root.Name.ToString());
            return new AnswerFileReport(findings.Items);
        }

        var scripts = new Dictionary<string, string>(StringComparer.Ordinal);
        var ownExtensions = root.Elements(AutounattendDocument.WinhanceExtensions + "Extensions").ToList();
        var staged = ownExtensions.SelectMany(MediaPayloads.List).ToList();
        bool isWinhanceGenerated = staged.Count > 0 || ownExtensions.Any(extension =>
            extension.Element(AutounattendDocument.WinhanceExtensions + "Generator") is not null);
        var carriedPaths = CarriedFiles(root).Concat(staged).Select(f => (string?)f.Attribute("path") ?? string.Empty).ToList();
        CheckSettings(root, findings, scripts, carriedPaths);
        CheckProductKeys(root, findings);
        await CheckSetupLanguageAsync(root, xmlPath, findings, cancellationToken).ConfigureAwait(false);
        CheckExtensions(root, findings, scripts);
        foreach (var entry in staged)
        {
            string destination = (string?)entry.Attribute("path") ?? string.Empty;
            try
            {
                var payloadBytes = await MediaPayloads.ReadAsync(files, Path.GetDirectoryName(Path.GetFullPath(xmlPath))!, entry, cancellationToken).ConfigureAwait(false);
                if ((string?)entry.Attribute("encoding") != "base64")
                    CheckFileContent(destination, MediaPayloads.DecodeText(destination, payloadBytes), Location(entry), findings, scripts);
                else if (payloadBytes.Length == 0)
                    findings.Error(AnswerFileRule.FileEmpty, Location(entry), destination);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
            {
                findings.Error(AnswerFileRule.FileUnreadable, Location(entry), ex.Message);
            }
        }

        CheckStoreAppConflicts(scripts, findings);

        if (scripts.Count > 0)
        {
            using var parseWindow = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            parseWindow.CancelAfter(TimeSpan.FromSeconds(ParseTimeoutSeconds));
            try
            {
                var errors = await powerShell.FindParseErrorsAsync(scripts, parseWindow.Token).ConfigureAwait(false);
                foreach (var (location, message) in errors)
                    findings.Error(AnswerFileRule.PowerShellParse, location, message);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                var detail = ex is OperationCanceledException
                    ? "powershell.exe did not finish within " + ParseTimeoutSeconds.ToString(CultureInfo.InvariantCulture) + " seconds"
                    : ex.Message;
                findings.Warning(AnswerFileRule.ParserUnavailable, xmlPath, detail);
            }
        }

        return new AnswerFileReport(findings.Items) { IsWinhanceGenerated = isWinhanceGenerated };
    }

    // Only the two Setup UI fields must match the media. A regional format or keyboard can differ.
    private async Task CheckSetupLanguageAsync(XElement root, string xmlPath, Findings findings, CancellationToken token)
    {
        var requested = root.Elements(Unattend + "settings")
            .Where(pass => (string?)pass.Attribute("pass") == "windowsPE")
            .Elements(Unattend + "component")
            .Where(component => (string?)component.Attribute("name") == "Microsoft-Windows-International-Core-WinPE")
            .SelectMany(component => component.Elements(Unattend + "UILanguage")
                .Concat(component.Elements(Unattend + "SetupUILanguage").Elements(Unattend + "UILanguage")))
            .Select(element => element.Value.Trim())
            .Where(name => name.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        if (requested.Count == 0)
            return;

        var langIni = Path.Combine(Path.GetDirectoryName(xmlPath) ?? string.Empty, "sources", "lang.ini");
        if (!files.FileExists(langIni))
            return;

        try
        {
            var available = MediaLanguages.Parse(await files.ReadAllTextAsync(langIni, token).ConfigureAwait(false));
            if (available.Count == 0)
                return;

            var names = available.Select(language => language.Name).ToList();
            foreach (var name in requested.Except(names, StringComparer.OrdinalIgnoreCase))
                findings.Warning(AnswerFileRule.SetupLanguageUnavailable, $"windowsPE / UILanguage: {name}",
                    $@"sources\lang.ini: {string.Join(", ", names)}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            findings.Warning(AnswerFileRule.FileUnreadable, langIni, ex.Message);
        }
    }

    // Parsed from the raw bytes on purpose: a declaration that disagrees with the bytes (utf-16
    // over UTF-8, or the reverse) fails here, exactly as it would for Setup's own reader.
    private static XDocument Parse(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore });
        return XDocument.Load(reader, LoadOptions.SetLineInfo);
    }

    private static void CheckSettings(XElement root, Findings findings, Dictionary<string, string> scripts, List<string> carriedPaths)
    {
        foreach (var settings in root.Elements(Unattend + "settings"))
        {
            var pass = (string?)settings.Attribute("pass") ?? string.Empty;
            if (!Passes.Contains(pass, StringComparer.Ordinal))
                findings.Error(AnswerFileRule.UnknownPass, Location(settings), pass);

            foreach (var component in settings.Elements(Unattend + "component"))
            {
                var missing = ComponentAttributes.Where(a => string.IsNullOrEmpty((string?)component.Attribute(a))).ToList();
                var architecture = (string?)component.Attribute("processorArchitecture") ?? string.Empty;
                if (missing.Count > 0)
                    findings.Error(AnswerFileRule.ComponentAttributes, Location(component), "missing " + string.Join(", ", missing));
                else if (!Architectures.Contains(architecture, StringComparer.Ordinal))
                    findings.Error(AnswerFileRule.ComponentAttributes, Location(component), "processorArchitecture " + architecture);

                var name = (string?)component.Attribute("name") ?? string.Empty;
                foreach (var list in component.Elements().Where(e => e.Name.Namespace == Unattend && CommandLists.ContainsKey(e.Name.LocalName)))
                {
                    var shape = CommandLists[list.Name.LocalName];
                    if (!shape.Homes.Any(h => h.Owner == name && h.Passes.Contains(pass, StringComparer.Ordinal)))
                    {
                        var homes = string.Join("; ", shape.Homes.Select(h => h.Owner + " in " + string.Join("/", h.Passes)));
                        findings.Error(AnswerFileRule.CommandListPlacement, Location(list), list.Name.LocalName + " belongs to " + homes);
                    }

                    CheckCommandList(list, shape, findings, scripts, carriedPaths);
                }

                if (name == "Microsoft-Windows-Shell-Setup")
                    CheckAccounts(component, findings);
            }
        }
    }

    // Setup rejects an empty key in either place one can appear (Setup/UserData and Shell-Setup). A ProductKey
    // carrying only WillShowUI is the firmware-key shape and asks for no key.
    // Store-only apps (like WhatsApp or msstore-* selections) depend on Microsoft Store and Windows Update
    // services after setup. Warn at authoring time when the same answer file disables Windows Update or removes Store.
    private static void CheckStoreAppConflicts(Dictionary<string, string> scripts, Findings findings)
    {
        if (scripts.Count == 0)
            return;

        var appIds = new List<string>();
        foreach (var script in scripts.Values)
        {
            foreach (Match match in InstallAppsList.Matches(script))
            {
                foreach (var raw in match.Groups["ids"].Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                    appIds.Add(raw);
            }
        }

        if (appIds.Count == 0)
            return;

        var catalogById = ExternalAppDefinitions.GetExternalApps().Items
            .ToDictionary(item => item.Id, StringComparer.OrdinalIgnoreCase);
        var storeOnlyApps = new List<string>();
        foreach (var id in appIds.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (MsStorePackageItem.FromId(id) is { } storeItem)
            {
                storeOnlyApps.Add(storeItem.Name);
            }
            else if (catalogById.TryGetValue(id, out var item)
                && !string.IsNullOrEmpty(item.MsStoreId)
                && item.WinGetPackageId is not { Length: > 0 }
                && string.IsNullOrEmpty(item.ChocoPackageId)
                && item.ExternalApp?.DownloadUrl is null)
            {
                storeOnlyApps.Add(item.Name);
            }
        }

        if (storeOnlyApps.Count == 0)
            return;

        bool removesStore = scripts.Values.Any(s => s.Contains("Microsoft.WindowsStore", StringComparison.OrdinalIgnoreCase));
        bool disablesUpdates = scripts.Values.Any(s => s.Contains(WinhancementsScriptBuilder.WindowsUpdateDisabledHardeningMarker, StringComparison.OrdinalIgnoreCase));
        if (!removesStore && !disablesUpdates)
            return;

        var blockers = new List<string>();
        if (removesStore) blockers.Add("removes Microsoft Store");
        if (disablesUpdates) blockers.Add("disables Windows Update");

        findings.Warning(
            AnswerFileRule.StoreAppsBlockedByConfig,
            ScriptPaths.AutounattendScriptPath,
            $"{string.Join(", ", storeOnlyApps)} ({string.Join(" and ", blockers)})");
    }

    private static void CheckProductKeys(XElement root, Findings findings)
    {
        foreach (var productKey in root.Descendants(Unattend + "ProductKey"))
        {
            var key = productKey.Element(Unattend + "Key");
            if (key is not null)
            {
                if (string.IsNullOrWhiteSpace(key.Value))
                    findings.Error(AnswerFileRule.ProductKeyEmpty, Location(key), "(empty)");
            }
            else if (!productKey.HasElements && string.IsNullOrWhiteSpace(productKey.Value))
            {
                findings.Error(AnswerFileRule.ProductKeyEmpty, Location(productKey), "(empty)");
            }
        }
    }

    // Microsoft recommends rather than requires an administrator, so that is a warning: FirstLogonCommands under a
    // standard user raise a UAC prompt or do not run at all.
    private static void CheckAccounts(XElement shellSetup, Findings findings)
    {
        var accounts = shellSetup.Element(Unattend + "UserAccounts")
            ?.Element(Unattend + "LocalAccounts")
            ?.Elements(Unattend + "LocalAccount")
            .ToList();

        if (accounts is { Count: > 0 })
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var account in accounts)
            {
                var name = (string?)account.Element(Unattend + "Name") ?? string.Empty;
                if (!IsValidAccountName(name))
                    findings.Error(AnswerFileRule.AccountNameInvalid, Location(account), name.Length == 0 ? "(none)" : name);
                else if (!seen.Add(name))
                    findings.Error(AnswerFileRule.DuplicateAccountName, Location(account), name);
            }

            if (!accounts.Any(IsAdministrator))
            {
                findings.Warning(
                    AnswerFileRule.NoAdministratorAccount,
                    Location(shellSetup),
                    accounts.Count.ToString(CultureInfo.InvariantCulture) + " local accounts");
            }
        }

        var autoLogon = shellSetup.Element(Unattend + "AutoLogon");
        if (autoLogon is null)
            return;

        if (autoLogon.Element(Unattend + "LogonCount") is null)
            findings.Error(AnswerFileRule.AutoLogonWithoutLogonCount, Location(autoLogon), "(none)");

        // A username the file does not create may be a built-in account, and nothing documents a rule against that.
        var username = (string?)autoLogon.Element(Unattend + "Username") ?? string.Empty;
        var named = accounts?.FirstOrDefault(a =>
            string.Equals((string?)a.Element(Unattend + "Name"), username, StringComparison.OrdinalIgnoreCase));
        if (named is not null && !IsAdministrator(named))
            findings.Warning(AnswerFileRule.AutoLogonNotAdministrator, Location(autoLogon), username);
    }

    private static bool IsValidAccountName(string name) =>
        AccountName.IsMatch(name) ||
        (TextRule.ContainsVariable(name) && !name.Any(c => char.IsWhiteSpace(c) || c is '<' or '>'));

    private static bool IsAdministrator(XElement account) =>
        string.Equals((string?)account.Element(Unattend + "Group"), "Administrators", StringComparison.OrdinalIgnoreCase);

    private static void CheckCommandList(XElement list, CommandList shape, Findings findings, Dictionary<string, string> scripts, List<string> carriedPaths)
    {
        var seenOrders = new HashSet<int>();
        foreach (var command in list.Elements(Unattend + shape.ItemName))
        {
            var location = Location(command);
            var orderText = (string?)command.Element(Unattend + "Order") ?? string.Empty;
            if (!int.TryParse(orderText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var order) || order < 1 || order > OrderMax)
                findings.Error(AnswerFileRule.OrderInvalid, location, orderText.Length == 0 ? "(none)" : orderText);
            else if (!seenOrders.Add(order))
                findings.Warning(AnswerFileRule.OrderDuplicate, location, orderText);

            var text = (string?)command.Element(Unattend + shape.TextName) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(text))
            {
                findings.Error(AnswerFileRule.CommandEmpty, location, shape.TextName);
                continue;
            }

            if (shape.Cap > 0 && text.Length > shape.Cap)
                findings.Error(AnswerFileRule.CommandTooLong, location, text.Length.ToString(CultureInfo.InvariantCulture) + " characters, limit " + shape.Cap.ToString(CultureInfo.InvariantCulture));

            CheckCommandText(text, location, findings, scripts, carriedPaths);
        }
    }

    // Setup hands the text to CreateProcess, so a bare powershell.exe payload runs to the LAST
    // quote and any quote inside it is eaten by argument splitting. Inside a cmd.exe /c wrapper
    // the payload ends at the NEXT quote and the rest of the line belongs to cmd (redirections).
    private static void CheckCommandText(string text, string location, Findings findings, Dictionary<string, string> scripts, List<string> carriedPaths)
    {
        var command = text.TrimStart();
        var wrappedByCmd = CmdWrapper.IsMatch(command);

        const string inline = "-Command \"";
        var inlineIndex = command.IndexOf(inline, StringComparison.OrdinalIgnoreCase);
        if (inlineIndex >= 0)
        {
            var start = inlineIndex + inline.Length;
            var end = wrappedByCmd ? command.IndexOf('"', start) : command.LastIndexOf('"');
            if (end < start)
            {
                findings.Error(AnswerFileRule.InlineQuote, location, "the -Command payload never closes its quote");
            }
            else
            {
                // A backslash-escaped quote survives argument splitting, so only bare quotes count.
                var payload = command[start..end];
                if (!wrappedByCmd && payload.Replace("\\\"", string.Empty, StringComparison.Ordinal).Contains('"'))
                    findings.Error(AnswerFileRule.InlineQuote, location, payload);
                else
                    AddScript(scripts, location, payload);
            }
        }

        // PowerShell takes -File or -Command, never both, so a -File inside the payload is that
        // payload's own argument, not a script this command runs.
        var head = inlineIndex >= 0 ? command[..inlineIndex] : command;
        var fileArgument = FileArgument.Match(head);
        if (fileArgument.Success)
        {
            var path = fileArgument.Groups["path"].Value;
            if (!carriedPaths.Any(p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase)))
            {
                if (ExtractorFolders.Any(f => path.StartsWith(f, StringComparison.OrdinalIgnoreCase)))
                    findings.Error(AnswerFileRule.ScriptNotCarried, location, path);
                else
                    findings.Warning(AnswerFileRule.ScriptPathUnknown, location, path);
            }
        }

        var registry = RegistryCommand.Match(command);
        if (registry.Success)
        {
            var key = registry.Groups["key"].Value;
            if (!RegistryRoots.Contains(key.Split('\\', 2)[0], StringComparer.OrdinalIgnoreCase))
                findings.Error(AnswerFileRule.RegistryRoot, location, key);
        }
    }

    private static IEnumerable<XElement> CarriedFiles(XElement root) =>
        root.Elements().Where(e => e.Name.LocalName == "Extensions")
            .SelectMany(e => e.Elements().Where(f => f.Name.LocalName == "File"));

    // The extractor writes InnerText.Trim() with every line ending as CRLF. No check here reads the endings; the
    // content is brought to LF only to split it into lines.
    private static void CheckExtensions(XElement root, Findings findings, Dictionary<string, string> scripts)
    {
        var extensions = root.Elements().Where(e => e.Name.LocalName == "Extensions").ToList();
        var carried = CarriedFiles(root).ToList();
        if (carried.Count == 0)
            return;

        var extractScript = extensions.SelectMany(e => e.Elements().Where(s => s.Name.LocalName == "ExtractScript")).FirstOrDefault();
        var extractorRuns = root.Descendants()
            .Any(e => (e.Name == Unattend + "Path" || e.Name == Unattend + "CommandLine")
                && e.Value.Contains("Extensions.ExtractScript", StringComparison.Ordinal));
        if (extractScript is null)
            findings.Error(AnswerFileRule.ExtractorMissing, Location(extensions[0]), "no ExtractScript element");
        else if (!extractorRuns)
            findings.Error(AnswerFileRule.ExtractorMissing, Location(extensions[0]), "no command runs Extensions.ExtractScript");
        else
            AddScript(scripts, Location(extractScript), extractScript.Value);

        foreach (var file in carried)
        {
            var path = (string?)file.Attribute("path") ?? string.Empty;
            var location = Location(file);
            if (!IsAbsolute(path))
                findings.Error(AnswerFileRule.FilePathNotAbsolute, location, path);

            // A base64 payload is bytes, so only the text path needs script parsing.
            if ((string?)file.Attribute("encoding") == "base64")
            {
                if (string.IsNullOrWhiteSpace(file.Value))
                    findings.Error(AnswerFileRule.FileEmpty, location, path);
                continue;
            }
            CheckFileContent(path, file.Value, location, findings, scripts);
        }
    }

    private static void CheckFileContent(string path, string text, string location, Findings findings, Dictionary<string, string> scripts)
    {
        var content = text.ReplaceLineEndings("\n").Trim();
        if (content.Length == 0)
        {
            findings.Error(AnswerFileRule.FileEmpty, location, path);
            return;
        }

        switch (Extension(path))
        {
            case ".ps1":
                AddScript(scripts, location, content);
                if (string.Equals(path, ScriptPaths.AutounattendScriptPath, StringComparison.OrdinalIgnoreCase))
                    CheckEmbeddedChildren(content, location, findings, scripts);
                break;
            case ".xml":
                CheckCarriedXml(content, location, findings);
                break;
            case ".reg":
                CheckRegFile(content, location, findings);
                break;
            case ".cmd" or ".bat":
                var lossy = content.Split('\n').Select((line, i) => (line, i)).FirstOrDefault(l => l.line.Any(c => c > 127));
                if (lossy.line is not null)
                    findings.Warning(AnswerFileRule.AnsiLossy, location, "line " + (lossy.i + 1).ToString(CultureInfo.InvariantCulture) + ": " + lossy.line);
                break;
            case ".vbs":
                findings.Warning(AnswerFileRule.VbScriptDeprecated, location, path);
                break;
            case ".js":
                break;
            default:
                findings.Warning(AnswerFileRule.UnknownFileType, location, path);
                break;
        }
    }

    // The generator's child-script assignments are data, not code to execute on the authoring PC.
    private static void CheckEmbeddedChildren(string content, string location, Findings findings, Dictionary<string, string> scripts)
    {
        foreach (Match child in Regex.Matches(content, @"(?m)^\s*\$(?<name>\w+)Content = \[Convert\]::FromBase64String\('(?<data>[^']*)'\)\s*$"))
        {
            string childLocation = location + " / " + child.Groups["name"].Value;
            try
            {
                var bytes = Convert.FromBase64String(child.Groups["data"].Value);
                AddScript(scripts, childLocation, MediaPayloads.DecodeText("child.ps1", bytes));
            }
            catch (FormatException)
            {
                findings.Error(AnswerFileRule.PowerShellParse, childLocation, "Invalid embedded script payload");
            }
        }
        foreach (Match child in Regex.Matches(content, @"(?ms)^\s*\$(?<name>\w+)Content = @'\n(?<data>.*?)^'@\s*$"))
            AddScript(scripts, location + " / " + child.Groups["name"].Value, child.Groups["data"].Value);
        foreach (Match child in Regex.Matches(content, @"(?ms)^\s*Set-Content -Path '(?<name>[^']+\.ps1)' -Encoding UTF8 -Value @'\n(?<data>.*?)^'@\s*$"))
            AddScript(scripts, location + " / " + child.Groups["name"].Value, child.Groups["data"].Value);
    }

    private static void CheckCarriedXml(string content, string location, Findings findings)
    {
        try
        {
            using var reader = XmlReader.Create(new StringReader(content), new XmlReaderSettings { DtdProcessing = DtdProcessing.Ignore });
            while (reader.Read())
            {
            }
        }
        catch (XmlException ex)
        {
            findings.Error(AnswerFileRule.XmlFileNotWellFormed, location, ex.Message);
        }
    }

    // The 5.00 format regedit imports: the header line, blank line, [KEY] sections under a known
    // root, "name"=value lines, hex byte lists continued with a trailing backslash, ; comments.
    // Anything else is reported with its line; the grammar is deliberately no stricter than that.
    private static void CheckRegFile(string content, string location, Findings findings)
    {
        var lines = content.Split('\n');
        var header = lines[0].Trim();
        if (header != "Windows Registry Editor Version 5.00" && header != "REGEDIT4")
        {
            findings.Error(AnswerFileRule.RegFileSyntax, location, "line 1: " + header);
            return;
        }

        var continued = false;
        for (var i = 1; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (continued)
            {
                continued = line.EndsWith('\\');
                continue;
            }

            if (line.Length == 0 || line.StartsWith(';'))
                continue;

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                var key = line[1..^1].TrimStart('-');
                if (!RegistryRoots.Contains(key.Split('\\', 2)[0], StringComparer.OrdinalIgnoreCase))
                    findings.Error(AnswerFileRule.RegFileSyntax, location, "line " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": " + line);
                continue;
            }

            if (RegValueLine.IsMatch(line))
            {
                continued = line.EndsWith('\\');
                continue;
            }

            findings.Error(AnswerFileRule.RegFileSyntax, location, "line " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": " + line);
        }
    }

    // Two elements on one line with the same Order or path would share a location; every script
    // must still reach the parser.
    private static void AddScript(Dictionary<string, string> scripts, string location, string content)
    {
        var key = location;
        for (var n = 2; scripts.ContainsKey(key); n++)
            key = location + " #" + n.ToString(CultureInfo.InvariantCulture);
        scripts[key] = content;
    }

    private static bool IsAbsolute(string path) =>
        path.StartsWith('%') || (path.Length >= 3 && char.IsAsciiLetter(path[0]) && path[1] == ':' && path[2] == '\\');

    private static string Extension(string path) => Path.GetExtension(path).ToLowerInvariant();

    private static string Location(XElement element)
    {
        var parts = new List<string>();
        for (XElement? e = element; e is not null && e.Parent is not null; e = e.Parent)
            parts.Add(Describe(e));
        parts.Reverse();

        var path = parts.Count == 0 ? element.Name.LocalName : string.Join(" / ", parts);
        return element is IXmlLineInfo info && info.HasLineInfo()
            ? "line " + info.LineNumber.ToString(CultureInfo.InvariantCulture) + ": " + path
            : path;
    }

    private static string Describe(XElement e) => e.Name.LocalName switch
    {
        "settings" => "settings[" + (string?)e.Attribute("pass") + "]",
        "component" => "component[" + (string?)e.Attribute("name") + " " + (string?)e.Attribute("processorArchitecture") + "]",
        "RunSynchronousCommand" or "RunAsynchronousCommand" or "SynchronousCommand" or "AsynchronousCommand" =>
            e.Name.LocalName + "[Order " + (string?)e.Element(Unattend + "Order") + "]",
        "File" or "StagedFile" => e.Name.LocalName + "[" + (string?)e.Attribute("path") + "]",
        _ => e.Name.LocalName,
    };
}
