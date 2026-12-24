using CollectionTracker.Core.Localization;

namespace CollectionTracker.Core.Collectibles;

/// <summary>R-727: in the order shown.</summary>
public enum UseKind
{
    Unlock,
    Contents,

    /// <summary>R-737: the fish that it catches.</summary>
    Bait,

    /// <summary>R-737: the fish that ask for it first.</summary>
    Before,
    Craft,
    Workshop,
    Leve,
    Company,
    Delivery,
    Collectable,
    Exchange,
    Garden,
    Aquarium,
}

/// <summary>R-727: one use of an item. <see cref="Item"/>: what it gives, 0 for none; <see cref="Text"/>: the name when it gives none; <see cref="Count"/>: how many are asked, 0 when it has no meaning.</summary>
public sealed record ItemUse(UseKind Kind, uint Item, string Text, int Count = 0)
{
    /// <summary>R-776: the first column.</summary>
    public string Label { get; init; } = string.Empty;

    /// <summary>R-851: the other columns.</summary>
    public string? Second { get; init; }

    public string? Third { get; init; }

    /// <summary>R-851: a quantity that is not a number, before the name.</summary>
    public string? Quantity { get; init; }

    public uint Icon { get; init; }

    /// <summary>The page to open; null for that of <see cref="Item"/>.</summary>
    public InfoTarget? Inside { get; init; }

    public QuestPlace? Place { get; init; }

    /// <summary>R-1296: who makes the exchange, null when unknown.</summary>
    public UseSeller? Seller { get; init; }

    /// <summary>R-843.</summary>
    public IReadOnlyList<InfoCell>? Cells { get; init; }

    public string? Tooltip { get; init; }
}

/// <summary>R-1296: a person and his page.</summary>
public sealed record UseSeller(string Name, string? Zone, InfoTarget Page);

/// <summary>R-776: an item asked by the Grand Companies. <see cref="Levels"/>: those of the job, with what each gives.</summary>
public sealed record CompanyDelivery(string? Job, uint JobIcon, int Count, IReadOnlyList<(int Level, long Experience, long Seals)> Levels)
{
    /// <summary>R-834: the Grand Company of the character, 0 for none.</summary>
    public uint Company { get; init; }
}

/// <summary>Spec R-726, R-727.</summary>
public static class ItemUses
{
    public const int MaxLines = 200;

    public static Text Label(UseKind kind) => kind switch
    {
        UseKind.Unlock => Text.UseUnlock,
        UseKind.Contents => Text.UseContents,
        UseKind.Craft => Text.TabCraft,
        UseKind.Workshop => Text.UseWorkshop,
        UseKind.Leve => Text.OriginLeve,
        UseKind.Company => Text.UseCompany,
        UseKind.Delivery => Text.UseDelivery,
        UseKind.Collectable => Text.UseCollectable,
        UseKind.Exchange => Text.OriginExchange,
        UseKind.Bait => Text.UseBait,
        UseKind.Before => Text.UseBefore,
        UseKind.Aquarium => Text.UseAquarium,
        _ => Text.OriginGarden,
    };

    /// <summary>R-843: a line of the table for each level.</summary>
    public static IEnumerable<ItemUse> Delivery(CompanyDelivery delivery, Language language)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        var job = string.IsNullOrWhiteSpace(delivery.Job) ? null : delivery.Job.Trim();
        var icon = QuestInfo.SealsIcon(delivery.Company);
        return delivery.Levels.OrderBy(l => l.Level).Select(l => new ItemUse(UseKind.Company, 0, string.Empty)
        {
            Tooltip = job,
            Cells =
            [
                new InfoCell(QuestInfo.Number(l.Level, language), delivery.JobIcon),
                new InfoCell(QuestInfo.Number(delivery.Count, language)) /* R-861 */,
                l.Experience > 0 ? new InfoCell(QuestInfo.Number(l.Experience, language), QuestInfo.ExperienceIcon) : new InfoCell(string.Empty),
                l.Seals > 0 ? new InfoCell(QuestInfo.Number(l.Seals, language), icon) : new InfoCell(string.Empty), // R-834, R-852
            ],
        });
    }

    /// <summary>R-753: at least one use can be shown.</summary>
    public static bool Any(IEnumerable<ItemUse> uses, Func<uint, LootItem?> itemOf)
    {
        ArgumentNullException.ThrowIfNull(uses);
        ArgumentNullException.ThrowIfNull(itemOf);
        return uses.Any(u => Line(u, itemOf) is not null);
    }

    /// <summary>An item, then its uses by kind.</summary>
    public static IReadOnlyList<QuestInfoRow> Rows(LootItem item, IReadOnlyList<ItemUse> uses, Func<uint, LootItem?> itemOf, Language language)
    {
        ArgumentNullException.ThrowIfNull(item);
        ArgumentNullException.ThrowIfNull(uses);
        ArgumentNullException.ThrowIfNull(itemOf);
        var rows = new List<QuestInfoRow> { new(item.Name) { IsHeader = true } }; // R-738
        foreach (var group in uses.Distinct().GroupBy(u => (u.Kind, Name: u.Seller?.Name, Zone: u.Seller?.Zone)).OrderBy(g => g.Key.Kind).ThenBy(g => g.Key.Name is null)) // R-1296: the unknown sellers last
        {
            var lines = group.Select(u => (Row: Line(u, itemOf), Use: u)).Where(l => l.Row is not null).Select(l => (Row: l.Row!, l.Use)).ToList();
            if (lines.Count == 0)
            {
                continue;
            }

            var whole = group.Key.Kind is UseKind.Exchange or UseKind.Contents; // R-1294: the search is on what is shown
            var shown = !whole && lines.Count > MaxLines + 1 ? MaxLines : lines.Count; // never "1 more"
            var counted = QuestInfo.Counted([.. lines.Take(shown).Select(l => (l.Row, l.Use.Count))], language); // R-707
            var title = Loc.Get(language, Label(group.Key.Kind));
            var seller = group.First().Seller;
            var section = InfoTable.Section(
                seller is null ? title : string.IsNullOrWhiteSpace(seller.Zone) ? $"{title} - {seller.Name}" : $"{title} - {seller.Name} ({seller.Zone})",
                Columns(group.Key.Kind),
                [.. counted.Zip(lines, (row, l) => (row, l.Use.Cells ?? (IReadOnlyList<InfoCell>)[new InfoCell(row.Quantity ?? string.Empty), new InfoCell(row.Value, row.Icon), new InfoCell(l.Use.Second ?? string.Empty), new InfoCell(l.Use.Third ?? string.Empty)]))],
                language); // R-851
            rows.Add(seller is null ? section[0] : section[0] with { Value = seller.Name, Inside = seller.Page });
            rows.AddRange(section.Skip(1));
            if (lines.Count > shown)
            {
                rows.Add(new QuestInfoRow(string.Empty, Loc.Format(language, Text.OriginMore, lines.Count - shown)));
            }
        }

        return rows;
    }

    private static InfoColumn[] Columns(UseKind kind)
    {
        const float Name = 0.13f; // after the quantity
        return kind switch
        {
            UseKind.Company => [new(Text.InfoLevel, 0f), new(Text.ColumnQuantity, 0.2f), new(Text.ColumnExperience, 0.42f), new(Text.CompanySeals, 0.7f)],
            UseKind.Craft => [new(Text.ColumnQuantity, 0f, true), new(Text.InfoItem, Name, true), new(Text.ColumnClass, 0.54f), new(Text.InfoLevel, 0.73f)],
            UseKind.Leve => [new(Text.ColumnQuantity, 0f, true), new(Text.OriginLeve, Name, true), new(Text.InfoLevel, 0.82f), new(Text.ColumnName, 0.9f)],
            UseKind.Collectable => [new(Text.ColumnQuantity, 0f), new(Text.InfoItem, 0.24f, true), new(Text.ColumnName, 0.6f), new(Text.InfoLevel, 0.8f)],
            UseKind.Aquarium => [new(Text.ColumnQuantity, 0f, true), new(Text.ColumnWater, Name, true), new(Text.FishSize, 0.6f), new(Text.ColumnName, 0.8f)],
            UseKind.Unlock => [new(Text.ColumnQuantity, 0f, true), new(Text.ColumnName, Name, true), new(Text.ColumnTab, 0.6f), new(Text.InfoLevel, 0.9f)],
            _ => [new(Text.ColumnQuantity, 0f, true), new(Text.ColumnName, Name, true), new(Text.InfoPlace, 0.54f), new(Text.InfoLevel, 0.8f)],
        };
    }

    private static QuestInfoRow? Line(ItemUse use, Func<uint, LootItem?> itemOf)
    {
        if (use.Cells is not null)
        {
            return new QuestInfoRow(string.Empty) { Compact = true, Tooltip = use.Tooltip }; // R-843
        }

        if (use.Item == 0)
        {
            return string.IsNullOrWhiteSpace(use.Text) ? null : new QuestInfoRow(use.Label, use.Text) { Icon = use.Icon, Quantity = use.Quantity, Inside = use.Inside, Place = use.Place };
        }

        return itemOf(use.Item) is not { } given ? null : Loot.Line(given) with
        {
            Quantity = use.Quantity,
            Inside = use.Inside ?? new InfoTarget(InfoKind.Item, use.Item),
            Place = use.Place,
        };
    }
}
