using System.Text;
using System.Xml;
using System.Xml.Linq;
using Winhance.Core.Features.Autounattend;
using Winhance.Core.Features.Common.Constants;
using Winhance.Core.Features.Common.Localization;
using Winhance.Core.Features.Common.Selections;
using Winhance.Infrastructure.Features.Autounattend.Helpers;
using Winhance.Infrastructure.Features.Autounattend.Writers;

namespace Winhance.Infrastructure.Features.Autounattend;

// Build's order is the RunSynchronous order in the file: the extractor first so the carried scripts exist before
// anything runs them, the Winhancements script after every card's commands, the architecture clone last so every
// component gets its copies.
internal static class AutounattendDocumentBuilder
{
    private static readonly ProductKeyWriter ProductKey = new();
    private static readonly AccountWriter Account = new();
    private static readonly ArchitectureWriter Architecture = new();
    private static readonly TimeRegionLanguageWriter TimeRegionLanguage = new();
    private static readonly OobeNetworkWriter OobeNetwork = new();
    private static readonly DiskConfigurationWriter Disk = new();

    internal static IReadOnlyList<IAutounattendElementWriter> ShapeWriters { get; } = [ProductKey, Account, Architecture, OobeNetwork, Disk];

    internal static AutounattendElementWriter Elements { get; } =
        new(ShapeWriters.SelectMany(writer => writer.Handles).ToHashSet(StringComparer.Ordinal));

    public static XDocument Build(AutounattendRenderContext context)
    {
        var doc = AutounattendDocument.NewSkeleton();
        ProductKey.Write(doc, context);
        Disk.Write(doc, context);
        WriteScriptExtractor(doc);
        WriteExtraPartitionsScript(doc, context);
        Account.Write(doc, context);
        Elements.Write(doc, context);
        WriteComputerNameScript(doc, context);
        OobeNetwork.Write(doc, context);
        WriteWinhancementsScript(doc, context);
        WriteEmbeddedPictures(doc, context);
        WriteUserScripts(doc, context);
        TimeRegionLanguage.Write(doc, context);
        Architecture.Write(doc, context);
        // Setup reads a pass only when it carries settings, so a pass nothing wrote to stays out of the file.
        doc.Root!.Elements(AutounattendDocument.Unattend + "settings").Where(pass => !pass.HasElements).Remove();
        var generator = new XElement(AutounattendDocument.WinhanceExtensions + "Generator", new XAttribute("version", context.AppVersion));
        doc.Extensions().AddFirst(generator);
        if (context.Config is { } config)
            generator.AddAfterSelf(new XElement(AutounattendDocument.WinhanceExtensions + "Config", config));
        return doc;
    }

    private static void WriteScriptExtractor(XDocument doc)
    {
        doc.Pass("specialize").Component("Microsoft-Windows-Deployment")
            .AddRunSynchronousCommand(AutounattendScripts.ExtractCommand, AutounattendScripts.ExtractDescription);
        doc.Extensions().Add(new XElement(AutounattendDocument.WinhanceExtensions + "ExtractScript", AutounattendScripts.ExtractScript));
    }

    private static void WriteExtraPartitionsScript(XDocument doc, AutounattendRenderContext context)
    {
        var diskChoice = context.StateOf("autounattend-disk")?.Label;
        if (diskChoice != LocKey.Setting.AutounattendDisk.Option1 && diskChoice != LocKey.Setting.AutounattendDisk.Option2)
            return;

        string? windowsSize = context.Text("autounattend-disk-windows-size")?.Trim();
        var extras = DiskConfigurationWriter.ReadExtraPartitions(
            context.Value("autounattend-disk-extra-partitions") as ChoiceValue.List);

        bool hasStaticWindowsSize = ExtraPartitionLayout.TryParseFixedMegabytes(windowsSize, out var winMb)
            && winMb >= ExtraPartitionLayout.MinStaticWindowsMegabytes;
        bool needsWindowsResize = !string.IsNullOrEmpty(windowsSize) && !hasStaticWindowsSize;

        if (extras.Count == 0 && !needsWindowsResize)
            return;

        doc.Pass("specialize").Component("Microsoft-Windows-Deployment").AddRunSynchronousCommand(
            $"powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"{ScriptPaths.UnattendExtraPartitionsScriptPath}\"",
            "Configures Windows and Extra Partitions");
        doc.Extensions().Add(new XElement(AutounattendDocument.WinhanceExtensions + "File",
            new XAttribute("path", ScriptPaths.UnattendExtraPartitionsScriptPath),
            new XCData(AutounattendScripts.ExtraPartitions(windowsSize, extras))));
    }

    // The toggle names the PC TEMPNAME; this script runs detached and keeps writing the real name until the restart, the
    // way Schneegans' unattend-generator does. It reads the network card, so it runs before OobeNetwork turns them off.
    private static void WriteComputerNameScript(XDocument doc, AutounattendRenderContext context)
    {
        if (context.Checked(UniqueComputerName.SettingId) != true)
            return;

        doc.Pass("specialize").Component("Microsoft-Windows-Deployment").AddRunSynchronousCommand(
            $"powershell.exe -NoProfile -WindowStyle Hidden -Command \"Start-Process powershell.exe '-NoProfile -ExecutionPolicy Bypass -File {ScriptPaths.UnattendComputerNameScriptPath}' -WindowStyle Hidden; Start-Sleep 10\"",
            "Gives Each PC Its Own Computer Name");
        doc.Extensions().Add(new XElement(AutounattendDocument.WinhanceExtensions + "File",
            new XAttribute("path", ScriptPaths.UnattendComputerNameScriptPath),
            SafeCData(AutounattendScripts.SetComputerName(context.Text(UniqueComputerName.NameSettingId)))));
    }

    private static void WriteWinhancementsScript(XDocument doc, AutounattendRenderContext context)
    {
        doc.Pass("specialize").Component("Microsoft-Windows-Deployment").AddRunSynchronousCommand(
            $"powershell.exe -NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File \"{ScriptPaths.AutounattendScriptPath}\"",
            "Runs Winhance Script System Wide Operations like App Uninstalls, HKLM Registry entries etc.");
        doc.Extensions().Add(new XElement(AutounattendDocument.WinhanceExtensions + "File",
            new XAttribute("path", ScriptPaths.AutounattendScriptPath),
            SafeCData(context.WinhancementsScript)));
    }

    private static void WriteUserScripts(XDocument doc, AutounattendRenderContext context)
    {
        foreach (var script in UserScriptFiles.From(context.Selections))
        {
            doc.Extensions().Add(new XElement(AutounattendDocument.WinhanceExtensions + "File",
                new XAttribute("path", script.Path),
                SafeCData(script.Content)));
        }
    }

    // An XML CDATA section cannot contain "]]>"; splitting across adjacent CDATA nodes keeps the XML
    // well-formed and preserves the exact text on parse (XElement.Value / XmlElement.InnerText).
    private static IEnumerable<XCData> SafeCData(string content)
    {
        const string marker = "]]>";
        int start = 0;
        int index;
        while ((index = content.IndexOf(marker, start, StringComparison.Ordinal)) >= 0)
        {
            yield return new XCData(content[start..(index + 2)]);
            start = index + 2;
        }
        yield return new XCData(content[start..]);
    }

    private static void WriteEmbeddedPictures(XDocument doc, AutounattendRenderContext context)
    {
        foreach (var (destination, base64) in context.EmbeddedPictures)
        {
            doc.Extensions().Add(new XElement(AutounattendDocument.WinhanceExtensions + "File",
                new XAttribute("path", destination),
                new XAttribute("encoding", "base64"),
                base64));
        }
    }

    // Windows Setup wants UTF-8 without a BOM and a declaration that says so; a StringWriter would declare utf-16.
    public static string Serialize(XDocument doc)
    {
        var settings = new XmlWriterSettings
        {
            Indent = true,
            IndentChars = "  ",
            NewLineChars = "\r\n",
            Encoding = new UTF8Encoding(false),
        };
        using var stream = new MemoryStream();
        using (var writer = XmlWriter.Create(stream, settings))
            doc.Save(writer);
        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
