namespace Winhance.Core.Features.Common.TechnicalDetails;

public sealed record MatrixChip(string Text, string Tooltip)
{
    // Only the setting's name (LinkText) is the link; the prose around it is not somewhere to go.
    public string LinkSettingId { get; init; } = string.Empty;
    public string LinkText { get; init; } = string.Empty;

    public bool HasLink => LinkSettingId.Length > 0 && LinkText.Length > 0;
}

public enum MatrixColumnKind
{
    Value,

    Task,

    Power,

    // A reference option's own value (a path, a colour), not something it writes.
    Reference,

    Script,

    RegFile,

    AnswerFile,
}

public enum MatrixGroupKind
{
    Registry,
    ScheduledTask,
    Power,

    AnswerFile,
    Architecture,

    PowerPlan,

    // The options every Windows install offers for a keyed selection that is not the power plan.
    Reference,

    AlsoRuns,
}

// A registry target may carry several (a mirror); showing all of them is the only honest answer to "where does this go".
public sealed record MatrixPath(string Full, string Label = "")
{
    public bool HasLabel => Label.Length > 0;

    // Hive abbreviated so it doesn't widen the columns beneath it; Full is what the tooltip shows and regedit opens.
    public string Display => RegistryPathFormatter.Abbreviate(Full);
}

public sealed record MatrixColumn
{
    public required string Header { get; init; }
    public string TypeName { get; init; } = string.Empty;
    public MatrixColumnKind Kind { get; init; } = MatrixColumnKind.Value;

    public IReadOnlyList<MatrixChip> Chips { get; init => field = ValueList<MatrixChip>.From(value); } = ValueList<MatrixChip>.Empty;

    public string HeaderTooltip { get; init; } = string.Empty;

    public bool HasType => TypeName.Length > 0;
    public bool HasChips => Chips.Count > 0;
}

// Custom panel required because column count is data-driven under spanning headers.
public sealed record MatrixColumnGroup
{
    public required string Label { get; init; }

    public MatrixGroupKind Kind { get; init; } = MatrixGroupKind.Registry;

    public string Description { get; init; } = string.Empty;

    // More than one = a mirror: the same value goes to every path, so listing them all is what makes the header truthful.
    public IReadOnlyList<MatrixPath> Paths { get; init => field = ValueList<MatrixPath>.From(value); } = ValueList<MatrixPath>.Empty;

    public required int StartColumn { get; init; }
    public required int ColumnSpan { get; init; }

    // Commands live on the control: Core carries strings only, never ICommand.
    public string OpenRegeditTooltip { get; init; } = string.Empty;

    public bool HasPaths => Paths.Count > 0;

    // A scheduled task's path is a task-scheduler path regedit cannot open; offering the button there was a dead end.
    public bool CanOpenRegedit => Kind == MatrixGroupKind.Registry && HasPaths;
}

// Rendered below the grid so per-option cross-setting chips wrap against the panel width.
public sealed record MatrixOptionLinks(string Option, IReadOnlyList<MatrixChip> Chips)
{
    public IReadOnlyList<MatrixChip> Chips { get; init => field = ValueList<MatrixChip>.From(value); } = ValueList<MatrixChip>.From(Chips);
}

// Not a Target - fires whichever option you pick.
public sealed record MatrixNote(string Label, string Detail);

    // Rendered inside the table panel rather than a separate section below.
public sealed record MatrixCodeBlock(
    string Heading,
    string Label,
    string Body,
    CodeKind Kind,
    string Description = "");

public sealed record MatrixCell(string Text, bool IsCheck = false)
{
    public bool HasText => Text.Length > 0;
    public static readonly MatrixCell Empty = new(string.Empty);
    public static readonly MatrixCell Check = new(string.Empty, IsCheck: true);
}

public sealed record MatrixOption
{
    public required string Label { get; init; }

    public IReadOnlyList<MatrixCell> Cells { get; init => field = ValueList<MatrixCell>.From(value); } = ValueList<MatrixCell>.Empty;

    public bool IsCurrent { get; init; }
    public bool IsRecommended { get; init; }
    public bool IsWindowsDefault { get; init; }

    // Empty when the role is independent of power state or AC/DC agree.
    public string CurrentContext { get; init; } = string.Empty;
    public string RecommendedContext { get; init; } = string.Empty;
    public string DefaultContext { get; init; } = string.Empty;
}

public sealed record OptionMatrix
{
    public IReadOnlyList<MatrixColumnGroup> Groups { get; init => field = ValueList<MatrixColumnGroup>.From(value); } = ValueList<MatrixColumnGroup>.Empty;
    public IReadOnlyList<MatrixColumn> Columns { get; init => field = ValueList<MatrixColumn>.From(value); } = ValueList<MatrixColumn>.Empty;
    public IReadOnlyList<MatrixOption> Options { get; init => field = ValueList<MatrixOption>.From(value); } = ValueList<MatrixOption>.Empty;

    public string OptionHeader { get; init; } = string.Empty;

    public string RoleHeader { get; init; } = string.Empty;

    // The panel puts a path, a value name and a type on screen; without captions the reader has to infer which is which.
    public string PathLabel { get; init; } = string.Empty;
    public string ValueNameLabel { get; init; } = string.Empty;
    public string ValueTypeLabel { get; init; } = string.Empty;
    public string TaskLabel { get; init; } = string.Empty;

    public string SettingLabel { get; init; } = string.Empty;
    public string SettingDescription { get; init; } = string.Empty;

    // Per-setting ApplyBehavior requirements sit in the setting cell rather than repeating per row.
    public IReadOnlyList<MatrixChip> Requirements { get; init => field = ValueList<MatrixChip>.From(value); } = ValueList<MatrixChip>.Empty;

    public IReadOnlyList<MatrixOptionLinks> OptionLinks { get; init => field = ValueList<MatrixOptionLinks>.From(value); } = ValueList<MatrixOptionLinks>.Empty;
    public string OptionLinksHeading { get; init; } = string.Empty;
    public bool HasOptionLinks => OptionLinks.Count > 0;

    public IReadOnlyList<MatrixNote> Notes { get; init => field = ValueList<MatrixNote>.From(value); } = ValueList<MatrixNote>.Empty;
    public string NotesHeading { get; init; } = string.Empty;

    public string NotesDetailHeader { get; init; } = string.Empty;
    public bool HasNotes => Notes.Count > 0;

    public IReadOnlyList<MatrixCodeBlock> CodeBlocks { get; init => field = ValueList<MatrixCodeBlock>.From(value); } = ValueList<MatrixCodeBlock>.Empty;
    public bool HasCode => CodeBlocks.Count > 0;

    // Present only when detection matched no option; a matched option's current marker already says what is on the system.
    public string ReadingLabel { get; init; } = string.Empty;
    public IReadOnlyList<MatrixCell> ReadingCells { get; init => field = ValueList<MatrixCell>.From(value); } = ValueList<MatrixCell>.Empty;
    public bool HasReading => ReadingLabel.Length > 0;

    public string CurrentLabel { get; init; } = string.Empty;
    public string RecommendedLabel { get; init; } = string.Empty;
    public string DefaultLabel { get; init; } = string.Empty;
    public string RecommendedTooltip { get; init; } = string.Empty;
    public string DefaultTooltip { get; init; } = string.Empty;
    public string CurrentTooltip { get; init; } = string.Empty;

    public string AccessibleSummary
    {
        get
        {
            var lines = Options.Select(option =>
            {
                var cells = string.Join(", ", Columns.Select((column, i) =>
                {
                    var cell = i < option.Cells.Count ? option.Cells[i] : MatrixCell.Empty;
                    var value = cell.IsCheck ? CurrentLabel : cell.Text;
                    return $"{column.Header} {value}";
                }));
                var roles = new List<string>(2);
                if (option.IsRecommended) roles.Add(RecommendedLabel);
                if (option.IsWindowsDefault) roles.Add(DefaultLabel);
                var suffix = roles.Count > 0 ? $" ({string.Join(", ", roles)})" : string.Empty;
                var current = option.IsCurrent ? $", {CurrentLabel}" : string.Empty;
                return $"{option.Label}: {cells}{suffix}{current}";
            });
            var where = string.Join(". ", Groups.Where(g => g.HasPaths)
                .Select(g => $"{g.Label}: {string.Join(", ", g.Paths.Select(p => p.Full))}"));
            var reading = HasReading
                ? $" {ReadingLabel}: {string.Join(", ", ReadingCells.Select(c => c.Text))}"
                : string.Empty;
            return $"{string.Join(". ", lines)}. {where}.{reading}";
        }
    }
}


public enum CodeKind { PowerShell, RegFile, SetupCommand }


