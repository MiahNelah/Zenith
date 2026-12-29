using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>R-870: what a line draws besides its cells; everything else is emptied and put out of sight.</summary>
public sealed record InfoParts(bool Title, bool Label, bool Icon, bool Quantity, bool Value, bool State, bool Beside, bool BesideIcon, bool Place)
{
    public static InfoParts Of(QuestInfoRow? row)
    {
        if (row is null)
        {
            return new InfoParts(false, false, false, false, false, false, false, false, false);
        }

        var plain = !row.IsHeader && row.Cells is null && row.Slots is null && row.Reminder is null;
        return new InfoParts(
            row.IsHeader && (row.Label.Length > 0 || row.Cells is null), // R-1133: headings alone
            plain && row.Label.Length > 0,
            plain && row.Icon != 0,
            plain && !string.IsNullOrEmpty(row.Quantity),
            plain,
            !row.IsHeader && row.Status is not (null or RowStatus.Unknown),
            plain && row.Beside is not null,
            plain && row.Beside is { Icon: not 0 },
            row.Place is not null || (row.IsHeader && row.Inside is not null)); // R-1296
    }
}
