using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-695: an ingredient; <see cref="Crystal"/>: shard, crystal or cluster, shown last.</summary>
public sealed record RecipePart(LootItem Item, int Count, bool Crystal);

/// <summary>R-712: something named that a recipe requires; <see cref="Met"/>: null when not known.</summary>
public sealed record RecipeNeed(string Name, uint Id = 0, bool? Met = null)
{
    /// <summary>R-882.</summary>
    public uint Icon { get; init; }

    /// <summary>R-882: a line that is an item, when it has one.</summary>
    public QuestInfoRow On(QuestInfoRow row) => Id == 0 ? row with { Met = Met } : row with { Met = Met, Icon = Icon, ItemId = Id, Name = Name, Inside = new InfoTarget(InfoKind.Item, Id) };
}

/// <summary>R-710 to R-712: what the sheets say about one recipe.</summary>
public sealed record RecipeFacts(LootItem Result, int Amount, string Crafter, IReadOnlyList<RecipePart> Parts)
{
    /// <summary>R-864: with its stars.</summary>
    public string? Level { get; init; }

    /// <summary>Whether the character has the level of the recipe; null when not known.</summary>
    public bool? LevelMet { get; init; }

    public long Difficulty { get; init; }

    public long Durability { get; init; }

    public long Quality { get; init; }

    /// <summary>The level these values are for when the recipe follows that of the player, else 0.</summary>
    public int AdjustedAt { get; init; }

    public RecipeNeed? Book { get; init; }

    public RecipeNeed? Quest { get; init; }

    public int Craftsmanship { get; init; }

    public int Control { get; init; }

    public long MinQuality { get; init; }

    public RecipeNeed? Equipment { get; init; }

    public string? Status { get; init; }

    public string? Specialist { get; init; }
}

/// <summary>R-711: how many of each item; <see cref="Gear"/> (armoury, worn) is owned but is not an ingredient.</summary>
public sealed record Stock(IReadOnlyDictionary<uint, int> Bags, IReadOnlyDictionary<uint, int> Gear)
{
    public int Owned(uint item) => Bags.GetValueOrDefault(item) + Gear.GetValueOrDefault(item);

    /// <summary>How many times a recipe can be made.</summary>
    public int Craftable(IEnumerable<RecipePart> parts)
        => parts.Where(p => p.Count > 0).GroupBy(p => p.Item.Id).Select(g => Bags.GetValueOrDefault(g.Key) / g.Sum(p => p.Count)).DefaultIfEmpty().Min();
}

/// <summary>Spec F67.</summary>
public static class RecipeInfo
{
    /// <summary>R-695: a recipe (its result is the title, R-770), then its ingredients, each leading to its own page.</summary>
    /// <param name="stock">Null without character.</param>
    public static IReadOnlyList<QuestInfoRow> Rows(RecipeFacts recipe, Stock? stock, Language language)
    {
        ArgumentNullException.ThrowIfNull(recipe);
        var rows = new List<QuestInfoRow>
        {
            new(recipe.Result.Name) { IsHeader = true },
        };
        QuestInfoRow Row(Text label, string value) => new(Loc.Get(language, label), value) { Compact = true }; // R-810
        string Figure(long value) => recipe.AdjustedAt > 0 ? Loc.Format(language, Text.InfoExperienceAt, QuestInfo.Number(value, language), recipe.AdjustedAt) : QuestInfo.Number(value, language);

        rows.AddRange(QuestInfo.Pair(
            string.IsNullOrWhiteSpace(recipe.Crafter) ? null : Row(Text.InfoJob, recipe.Crafter),
            string.IsNullOrWhiteSpace(recipe.Level) ? null : Row(Text.InfoLevel, recipe.Level) with { Met = recipe.LevelMet })); // R-864

        if (recipe.Difficulty > 0)
        {
            rows.Add(Row(Text.RecipeDifficulty, Figure(recipe.Difficulty)));
        }

        rows.AddRange(QuestInfo.Pair(
            recipe.Durability > 0 ? Row(Text.RecipeDurability, Figure(recipe.Durability)) : null,
            recipe.Quality > 0 ? Row(Text.RecipeQuality, Figure(recipe.Quality)) : null)); // R-820
        if (stock is not null)
        {
            rows.AddRange(QuestInfo.Pair(
                Row(Text.RecipeOwned, QuestInfo.Number(stock.Owned(recipe.Result.Id), language)),
                Row(Text.RecipeCraftable, QuestInfo.Number(stock.Craftable(recipe.Parts), language)))); // R-711, R-831
        }

        var needs = Needs(recipe, language).Where(n => !string.IsNullOrWhiteSpace(n.Value)).ToList();
        if (needs.Count > 0)
        {
            rows.Add(new QuestInfoRow(Loc.Get(language, Text.InfoConditions)) { IsHeader = true });
            rows.AddRange(needs);
        }

        rows.Add(new QuestInfoRow(Loc.Get(language, Text.RecipeParts)) { IsHeader = true });
        var used = recipe.Parts.Where(p => p.Count > 0).OrderBy(p => p.Crystal);
        rows.AddRange(QuestInfo.Counted([.. used.Select(p => (Loot.Line(p.Item) with { Inside = new InfoTarget(InfoKind.Item, p.Item.Id) }, p.Count))], language)); // R-707
        if (rows[^1].IsHeader)
        {
            rows.RemoveAt(rows.Count - 1);
        }

        return rows;
    }

    /// <summary>R-712: an empty value for what is not required.</summary>
    private static IEnumerable<QuestInfoRow> Needs(RecipeFacts recipe, Language language)
    {
        QuestInfoRow Row(Text label, string? value) => new(Loc.Get(language, label), value ?? string.Empty) { Compact = true }; // R-832
        string Least(long value) => value > 0 ? QuestInfo.Number(value, language) : string.Empty;
        QuestInfoRow Need(Text label, RecipeNeed? need) => need?.On(Row(label, need.Name)) ?? Row(label, null);

        yield return Need(Text.RecipeBook, recipe.Book);
        yield return Row(Text.OriginQuest, recipe.Quest?.Name) with { Met = recipe.Quest?.Met, Quest = recipe.Quest?.Id ?? 0 };
        yield return Row(Text.RecipeCraftsmanship, Least(recipe.Craftsmanship));
        yield return Row(Text.RecipeControl, Least(recipe.Control));
        yield return Row(Text.RecipeMinQuality, Least(recipe.MinQuality));
        yield return Need(Text.RecipeEquipment, recipe.Equipment);
        yield return Row(Text.RecipeStatus, recipe.Status);
        yield return Row(Text.RecipeSpecialist, recipe.Specialist);
    }
}
