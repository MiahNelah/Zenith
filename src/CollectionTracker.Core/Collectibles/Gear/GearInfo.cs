using System.Globalization;
using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-854: a figure of a piece of gear, named by the game. <see cref="HighQuality"/>: what high quality adds.</summary>
public sealed record GearFigure(string? Name, int Value, int HighQuality = 0)
{
    /// <summary>A damage: the delay follows.</summary>
    public bool Main { get; init; }
}

/// <summary>R-854. <see cref="Delay"/>: in thousandths of a second.</summary>
public sealed record GearFacts(int Level, int ItemLevel, IReadOnlyList<GearFigure> Figures)
{
    public string? DelayName { get; init; }

    public int Delay { get; init; }

    public int Slots { get; init; }

    /// <summary>R-1051: where it can be stored, null when it is not told.</summary>
    public (bool Armoire, bool Dresser)? Storage { get; init; }
}

/// <summary>Spec F83.</summary>
public static class GearInfo
{
    private const char HighQuality = '\uE03C'; // the game's symbol

    public static IReadOnlyList<QuestInfoRow> Rows(GearFacts gear, Language language)
    {
        ArgumentNullException.ThrowIfNull(gear);
        var figures = gear.Figures.Where(f => f.Value > 0 && !string.IsNullOrWhiteSpace(f.Name)).ToList();
        QuestInfoRow Stored(Text place, bool can) => new(Loc.Get(language, place), Loc.Get(language, can ? Text.AnswerYes : Text.AnswerNo)) { Compact = true, Met = can ? true : null };
        IEnumerable<QuestInfoRow> storage = gear.Storage is { } at ? QuestInfo.Pair(Stored(Text.PieceInArmoire, at.Armoire), Stored(Text.PieceShortDresser, at.Dresser)) : []; // R-1051
        if (figures.Count == 0)
        {
            return [.. storage];
        }

        var lines = new List<QuestInfoRow>();
        void Add(string? name, string value)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                lines.Add(new QuestInfoRow(name.Trim(), value) { Compact = true });
            }
        }

        string Number(int value) => QuestInfo.Number(value, language);
        Add(Loc.Get(language, Text.InfoLevel), Number(gear.Level));
        Add(Loc.Get(language, Text.GearItemLevel), Number(gear.ItemLevel));
        var delayAfter = Math.Max(1, figures.TakeWhile(f => f.Main).Count()); // the damage comes first
        for (var i = 0; i < figures.Count; i++)
        {
            var figure = figures[i];
            Add(figure.Name, Number(figure.Value) + (figure.HighQuality > 0 ? $" / {Number(figure.Value + figure.HighQuality)} {HighQuality}" : string.Empty));
            if (gear.Delay > 0 && i + 1 == delayAfter)
            {
                var seconds = (gear.Delay / 1000m).ToString("0.##", CultureInfo.InvariantCulture);
                Add(gear.DelayName, (language is Language.French or Language.German ? seconds.Replace('.', ',') : seconds) + " s");
            }
        }

        if (gear.Slots > 0)
        {
            Add(Loc.Get(language, Text.GearSlots), Number(gear.Slots));
        }

        return [.. lines.Chunk(2).SelectMany(p => QuestInfo.Pair(p[0], p.ElementAtOrDefault(1))), .. storage];
    }
}
