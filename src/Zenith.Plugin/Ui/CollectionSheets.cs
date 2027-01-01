using System.Globalization;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Game;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace Zenith.Ui;

/// <summary>Spec F127, R-1300: what the game says of a line of a collection.</summary>
internal sealed class CollectionSheets(IDataManager data, GameDataCatalog catalog)
{
    public required Func<uint, LootItem?> Single { get; init; }

    public required Func<uint, InfoTarget?> RecipeFor { get; init; }

    /// <summary>R-1326: whether a vista can be seen now.</summary>
    public required Func<uint, HoursState> HoursOf { get; init; }

    /// <summary>R-2130.</summary>
    public required Func<uint, HoursState> WeatherOf { get; init; }

    /// <summary>R-2490.</summary>
    public required Func<uint, VistaGate?> GateOf { get; init; }

    private const uint Millith = 1009297; // R-2491: ENpcResident row, she opens the second part of the sightseeing log

    public string VistaPerson => data.GetExcelSheet<ENpcResident>().GetRowOrDefault(Millith)?.Singular.ExtractText().Trim() ?? string.Empty;

    private readonly Lazy<Dictionary<uint, CardFacts>> cards = new(() => CardReader.Load(data).ToDictionary(c => c.Key, c => c.Value));

    private CardFacts? CardOf(uint card) => cards.Value.GetValueOrDefault(card);

    /// <summary>Their sources are the facts.</summary>
    public static bool Factual(CollectibleKind kind) => kind is CollectibleKind.Achievement or CollectibleKind.Title or CollectibleKind.Vista;

    /// <summary>The item that unlocks the line, 0 for none.</summary>
    public uint ItemOf(InfoTarget line)
        => line.Tab == CollectibleKind.PortraitFrame ? FrameItem(line.Id) : Find(line) is { } found ? ItemOf(line.Tab, found) : 0;

    private uint ItemOf(CollectibleKind kind, Collectible line) => line.Variants.Prepend(line.Id).Select(v => catalog.UnlockItems.GetValueOrDefault((kind, v))).FirstOrDefault(i => i != 0);

    /// <summary>R-1322: the line an item unlocks, null for none.</summary>
    public InfoTarget? LineOf(uint item) => lines.Value.GetValueOrDefault(item);

    private readonly Lazy<Dictionary<uint, InfoTarget>> lines = new(() =>
    {
        var found = new Dictionary<uint, InfoTarget>();
        foreach (var kind in Services.EmbeddedSources.Written)
        {
            foreach (var line in catalog.Collectibles[kind])
            {
                foreach (var item in line.Variants.Prepend(line.Id).Select(v => catalog.UnlockItems.GetValueOrDefault((kind, v))).Where(i => i != 0))
                {
                    found.TryAdd(item, new InfoTarget(InfoKind.Sources, line.Id, kind));
                }
            }
        }

        return found;
    });

    private BannerCondition? FrameOf(uint frame) => PortraitReader.RowOf(data, frame)?.Condition;

    /// <summary>R-1620.</summary>
    private uint FrameItem(uint frame) => catalog.UnlockItems.GetValueOrDefault((CollectibleKind.PortraitFrame, frame)) is not 0 and var item && Single(item) is not null ? item : Givers.Value.GetValueOrDefault(frame);

    /// <summary>R-1631: the item of each part that is no line of the tab.</summary>
    private Lazy<Dictionary<uint, uint>> Givers => field ??= new(() => portraits.Value.SelectMany(p => p.Select(g => (Part: PortraitKits.LineOf(g), Item: p.Key))).DistinctBy(p => p.Part).ToDictionary(p => p.Part, p => p.Item));

    private readonly Lazy<ILookup<uint, PortraitGift>> portraits = new(() => PortraitReader.Read(data));

    /// <summary>R-1633.</summary>
    public bool IsPortraitKit(uint item) => data.GetExcelSheet<Item>().GetRowOrDefault(item)?.ItemAction.ValueNullable?.Action.RowId == PortraitKits.Action;

    /// <summary>R-1630: what a portrait item unlocks, none for another item.</summary>
    public IReadOnlyList<QuestInfoRow> PortraitOf(uint item) => PortraitKits.Rows(portraits.Value[item], L.Language);

    /// <summary>R-1622, R-1631: the whole portrait for a line of the tab without frame, the image of the part for the others.</summary>
    public IReadOnlyList<uint> LayersOf(InfoTarget page)
        => page is not { Kind: InfoKind.Sources, Tab: CollectibleKind.PortraitFrame, Id: >= PortraitKits.FirstBackground } ? []
            : Find(page) is not null ? PortraitKits.Layers(portraits.Value[ItemOf(page)])
            : PortraitImage(page.Id) is not 0 and var image ? [image] : [];

    /// <summary>The image of a part of a portrait, 0 for none.</summary>
    public uint PortraitImage(uint part) => (uint)Math.Max(0, PortraitReader.RowOf(data, part)?.Image ?? 0);

    /// <summary>R-1323: what a portrait frame asks for.</summary>
    private void AddFrame(uint frame, Action<Text, string?, Func<QuestInfoRow, QuestInfoRow>?> add)
    {
        const byte Free = 10; // UnlockType1
        const byte ByQuest = 2; // UnlockType2
        const byte ByAchievement = 11;
        const byte AfterQuest = 1; // PrerequisiteType
        const byte AfterDuty = 3;
        const uint FirstPerson = 1000000; // ENpcResident
        if (FrameOf(frame) is not { } condition || condition.UnlockType1 is Free or 0)
        {
            add(Text.ColumnObtained, L.T(Text.FrameFree), null);
            return;
        }

        if (condition.UnlockType2 == ByAchievement && data.GetExcelSheet<Achievement>().GetRowOrDefault(condition.UnlockCriteria2.RowId) is { } achievement)
        {
            add(Text.ColumnAchievement, achievement.Name.ExtractText(), r => r with { Icon = achievement.Icon, Inside = new InfoTarget(InfoKind.Sources, achievement.RowId, CollectibleKind.Achievement) });
        }

        var item = FrameItem(frame);
        if (condition.UnlockCriteria2.RowId >= FirstPerson && (item == 0 || !catalog.Origins.Of(item).Any()) && catalog.Origins.Merchant(condition.UnlockCriteria2.RowId) is { } person)
        {
            add(Text.InfoGiver, person.Zone is null ? person.Name : $"{person.Name} ({person.Zone})", r => r with { Place = person.Place, Inside = new InfoTarget(InfoKind.Merchant, condition.UnlockCriteria2.RowId) });
        }

        var asked = condition.UnlockType2 == ByQuest ? condition.UnlockCriteria2.RowId : condition.PrerequisiteType == AfterQuest ? condition.Prerequisite.RowId : 0;
        if (asked != 0 && data.GetExcelSheet<Quest>().GetRowOrDefault(asked) is { } quest)
        {
            add(Text.OriginQuest, quest.Name.ExtractText().TrimStart('\uE0BE', '\uE0BF', ' '), r => r with { Quest = quest.RowId });
        }

        if (condition.PrerequisiteType == AfterDuty
            && catalog.DutyTabs.SelectMany(t => t.Catalog.Details.Values).FirstOrDefault(d => !d.Public && d.Instance == condition.Prerequisite.RowId) is { } duty
            && Duties.KindOf(duty) is { } kind)
        {
            add(Text.OriginDuty, Names.Capitalize(duty.Name), r => r with { Icon = duty.Icon, Inside = new InfoTarget(InfoKind.Duty, duty.Id, kind) });
        }
    }

    private Collectible? Find(InfoTarget line) => catalog.Collectibles.GetValueOrDefault(line.Tab)?.FirstOrDefault(c => c.Id == line.Id || c.Variants.Contains(line.Id));

    /// <summary>R-1324: the title, then what the game says of the line, null for nothing.</summary>
    /// <param name="name">As its list writes it, null when it has not the line.</param>
    public IReadOnlyList<QuestInfoRow> Rows(InfoTarget line, string? name)
    {
        var first = new QuestInfoRow(name ?? Find(line)?.Name ?? (line.Tab == CollectibleKind.PortraitFrame ? PortraitReader.RowOf(data, line.Id)?.Name : null) ?? string.Empty) { IsHeader = true };
        return Told(line) is { } told && SheetSources.Worded(told) is { Length: > 0 } text ? [first, new QuestInfoRow(L.T(LabelOf(line.Tab)), text.Trim()) { Wraps = true }] : [first];
    }

    /// <summary>R-1324: what the text is.</summary>
    private static Text LabelOf(CollectibleKind kind) => kind switch
    {
        CollectibleKind.Achievement or CollectibleKind.Title or CollectibleKind.PortraitFrame => Text.ColumnCondition,
        CollectibleKind.Vista => Text.SheetHint,
        _ => Text.SheetDescription,
    };

    private string? Told(InfoTarget line)
    {
        var id = line.Id;
        return line.Tab switch
        {
            CollectibleKind.Achievement => data.GetExcelSheet<Achievement>().GetRowOrDefault(id)?.Description.ExtractText(),
            CollectibleKind.Title => AchievementsOf(id).Select(a => a.Description.ExtractText()).FirstOrDefault(),
            CollectibleKind.Vista => data.GetExcelSheet<Adventure>().GetRowOrDefault(id)?.Impression.ExtractText(),
            CollectibleKind.Mount => data.GetExcelSheet<MountTransient>().GetRowOrDefault(id) is { } mount ? $"{mount.DescriptionEnhanced.ExtractText()}\n{mount.Tooltip.ExtractText()}" : null,
            CollectibleKind.TripleTriadCard => data.GetExcelSheet<TripleTriadCard>().GetRowOrDefault(id)?.Description.ExtractText(),
            CollectibleKind.BlueMagic => data.GetExcelSheet<AozActionTransient>().GetRowOrDefault(id)?.Description.ExtractText(),
            CollectibleKind.Minion => data.GetExcelSheet<CompanionTransient>().GetRowOrDefault(id) is { } minion ? $"{minion.DescriptionEnhanced.ExtractText()}\n{minion.Tooltip.ExtractText()}" : null,
            CollectibleKind.FashionAccessory => data.GetExcelSheet<Ornament>().GetRowOrDefault(id) is { } worn ? data.GetExcelSheet<OrnamentTransient>().GetRowOrDefault(worn.Transient)?.Text.ExtractText() : null,
            CollectibleKind.Orchestrion => $"{(ItemOf(line) is not 0 and var roll ? data.GetExcelSheet<Item>().GetRowOrDefault(roll)?.Description.ExtractText() : null)}\n{data.GetExcelSheet<Orchestrion>().GetRowOrDefault(id)?.Description.ExtractText()}", // R-1339
            CollectibleKind.PortraitFrame => Names.Capitalize(catalog.FrameSources.For(id).Select(s => s.Label).FirstOrDefault()),
            CollectibleKind.Beast => BeastText(id, 8),
            _ => ItemOf(line) is not 0 and var item ? data.GetExcelSheet<Item>().GetRowOrDefault(item)?.Description.ExtractText() : null, // R-1670
        };
    }

    /// <summary>What stays at the top.</summary>
    public IReadOnlyList<QuestInfoRow> Facts(InfoTarget line)
    {
        var rows = new List<QuestInfoRow>();
        void Add(Text label, string? value, Func<QuestInfoRow, QuestInfoRow>? more = null)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                var row = new QuestInfoRow(L.T(label), value.Trim());
                rows.Add(more is null ? row : more(row));
            }
        }

        var id = line.Id;
        switch (line.Tab)
        {
            case CollectibleKind.Achievement when data.GetExcelSheet<Achievement>().GetRowOrDefault(id) is { } achievement:
                Add(Text.ColumnCategory, achievement.AchievementCategory.ValueNullable?.Name.ExtractText());
                Add(Text.ColumnPoints, achievement.Points.ToString(CultureInfo.CurrentCulture));
                if (achievement.Type is 6 or 9 && data.GetExcelSheet<Quest>().GetRowOrDefault(achievement.Key.RowId) is { } quest)
                {
                    Add(Text.OriginQuest, quest.Name.ExtractText(), r => r with { Quest = quest.RowId });
                }

                if (achievement.Title.RowId != 0)
                {
                    Add(Text.TabTitles, TitleName(achievement.Title.RowId), r => r with { Inside = new InfoTarget(InfoKind.Sources, achievement.Title.RowId, CollectibleKind.Title) });
                }

                if (achievement.Item.RowId != 0 && Single(achievement.Item.RowId) is { } given)
                {
                    Add(Text.InfoItem, given.Name, r => r with { Icon = given.Icon, ItemId = given.Id, Name = given.Name, Inside = new InfoTarget(InfoKind.Item, given.Id) });
                }

                break;
            case CollectibleKind.Title:
                foreach (var by in AchievementsOf(id))
                {
                    Add(Text.ColumnAchievement, by.Name.ExtractText(), r => r with { Icon = by.Icon, Inside = new InfoTarget(InfoKind.Sources, by.RowId, CollectibleKind.Achievement) });
                }

                break;
            case CollectibleKind.Vista when catalog.Vistas.Sources.For(id).FirstOrDefault() is { } vista:
                if (GateOf(id) is { } gate) // R-2490
                {
                    var person = gate.Ready ? catalog.Origins.Merchant(Millith) : null; // R-2491
                    Add(Text.ColumnCondition, Names.Capitalize(gate.Told(VistaPerson, L.Language)), r => r with { Met = gate.Open, Place = person?.Place, Inside = person is null ? null : new InfoTarget(InfoKind.Merchant, Millith) });
                }

                Add(Text.ColumnRegion, vista.Category);
                Add(Text.InfoPlace, vista.Facts?.Place, r => r with { Place = catalog.Places.GetValueOrDefault((CollectibleKind.Vista, id)) });
                Add(Text.ColumnEmote, vista.Facts?.Emote, r => data.GetExcelSheet<Adventure>().GetRowOrDefault(id)?.Emote is { RowId: > 0 } asked ? r with { Icon = asked.ValueNullable?.Icon ?? 0, Inside = new InfoTarget(InfoKind.Sources, asked.RowId, CollectibleKind.Emote) } : r); // R-1346
                var now = HoursOf(id); // R-1326
                Add(Text.ColumnHours, vista.Facts?.Hours, r => r with { Met = now == HoursState.Open ? true : null, Near = now == HoursState.Soon });
                var sky = WeatherOf(id); // R-2130
                Add(Text.FishWeather, vista.Facts?.Weather, r => r with { Met = sky == HoursState.Open ? true : null, Near = sky == HoursState.Soon });
                break;
            case CollectibleKind.Orchestrion:
                Add(Text.ColumnCategory, data.GetExcelSheet<OrchestrionUiparam>().GetRowOrDefault(id)?.OrchestrionCategory.ValueNullable?.Name.ExtractText());
                foreach (var copy in (Find(line)?.RecipeList ?? []).SelectMany(r => r).Distinct().Select(Single).OfType<LootItem>())
                {
                    Add(Text.ColumnFadedCopy, copy.Name, r => r with { Icon = copy.Icon, ItemId = copy.Id, Name = copy.Name, Inside = new InfoTarget(InfoKind.Item, copy.Id) });
                }

                break;
            case CollectibleKind.Emote when data.GetExcelSheet<Emote>().GetRowOrDefault(id) is { } emote:
                Add(Text.ColumnCategory, emote.EmoteCategory.ValueNullable?.Name.ExtractText());
                Add(Text.SheetCommand, emote.TextCommand.ValueNullable is { } command
                    ? string.Join(", ", new[] { command.Command, command.ShortCommand, command.Alias, command.ShortAlias }.Select(c => c.ExtractText()).Where(c => c.Length > 0).Distinct()) : null);
                break;
            case CollectibleKind.Minion when data.GetExcelSheet<Companion>().GetRowOrDefault(id) is { } minion:
                Add(Text.SheetFamily, minion.MinionRace.ValueNullable?.Name.ExtractText());
                Add(Text.SheetBehaviour, minion.Behavior.ValueNullable?.Name.ExtractText());
                break;
            case CollectibleKind.Mount when data.GetExcelSheet<Mount>().GetRowOrDefault(id) is { } mount:
                Add(Text.SheetSeats, (mount.ExtraSeats + 1).ToString(CultureInfo.CurrentCulture));
                break;
            case CollectibleKind.TripleTriadCard when CardOf(id) is { } card:
                Add(Text.FacetRarity, new string('★', card.Stars));
                Add(Text.FacetType, card.TypeId == 0 ? L.T(Text.CardNormal) : Cards.TypeOf(card), r => r with { Symbol = (uint)(Cards.Symbol(card) ?? 0) }); // R-1357
                break;
            case CollectibleKind.PortraitFrame:
                Add(Text.ColumnCategory, PortraitReader.RowOf(data, id)?.Category);
                AddFrame(id, Add);
                break;
            case CollectibleKind.Facewear when data.GetExcelSheet<GlassesStyle>().GetRowOrDefault(id) is { } style:
                Add(Text.SheetColours, style.Glasses.Count(g => g.RowId != 0).ToString(CultureInfo.CurrentCulture), r => r with
                {
                    Tooltip = string.Join("\n", style.Glasses.Where(g => g.RowId != 0).Select(g => g.ValueNullable?.Name.ExtractText()).Where(n => !string.IsNullOrWhiteSpace(n))),
                });
                break;
            case CollectibleKind.Barding:
                Add(Text.InfoCompany, data.GetExcelSheet<BuddyEquip>().GetRowOrDefault(id) is { GrandCompany.RowId: not 0 } barding ? barding.GrandCompany.ValueNullable?.Name.ExtractText() : null);
                if (RecipeFor(ItemOf(line)) is { } recipe)
                {
                    Add(Text.TabCraft, L.T(Text.RecipeShow), r => r with { Inside = recipe });
                }

                break;
            case CollectibleKind.Beast:
                AddBeast(id, rows);
                break;
        }

        if (ItemOf(line) is not 0 and var unlocks && Single(unlocks) is { } item)
        {
            Add(Text.ColumnObtained, item.Name, r => r with { Icon = item.Icon, ItemId = item.Id, Name = item.Name, Inside = new InfoTarget(InfoKind.Item, item.Id) });
        }

        return rows;
    }

    private IEnumerable<Achievement> AchievementsOf(uint title)
        => catalog.Titles.Achievements.GetValueOrDefault(title, []).Select(a => data.GetExcelSheet<Achievement>().GetRowOrDefault(a)).OfType<Achievement>();

    private string? TitleName(uint id)
        => data.GetExcelSheet<Title>().GetRowOrDefault(id) is { } title ? Titles.Name(title.Masculine.ExtractText(), title.Feminine.ExtractText()) : null;

    /// <summary>R-173: read raw, nothing when the sheet is not as expected.</summary>
    private string Said(uint label) => data.GetExcelSheet<Addon>().GetRowOrDefault(label)?.Text.ExtractText().Trim() ?? string.Empty;

    /// <summary>R-1348: its class, how it hits and its techniques; the game tells more of an action under the cursor.</summary>
    private void AddBeast(uint id, List<QuestInfoRow> rows)
    {
        if (BeastReader.Of(data, id) is not { } beast)
        {
            return;
        }

        void Add(Text label, string name, uint icon, uint action = 0, uint glyph = 0)
        {
            if (!string.IsNullOrWhiteSpace(name))
            {
                rows.Add(new QuestInfoRow(L.T(label), name) { Icon = icon, ActionId = action, Glyph = glyph });
            }
        }

        Add(Text.BeastClass, beast.ClassName, 0);
        Add(Text.AutoAttack, beast.ElementName, beast.ElementIcon, glyph: beast.ElementGlyph);
        Add(Text.BeastTrick, beast.Trick.Name, beast.Trick.Icon, beast.Trick.Id);
        Add(Text.BeastRelease, beast.Release.Name, beast.Release.Icon, beast.Release.Id);
        Add(Text.BeastBorrow, beast.Borrow.Name, beast.Borrow.Icon, beast.Borrow.Id);
    }

    /// <summary>R-1347: the category of its own, after the ways to get the line.</summary>
    public IReadOnlyList<QuestInfoRow> Besides(InfoTarget line) => line.Tab == CollectibleKind.Minion ? Verminion(line.Id) : [];

    /// <summary>R-1347: the figures of Lord of Verminion, with the words of the game.</summary>
    private List<QuestInfoRow> Verminion(uint id)
    {
        if (data.GetExcelSheet<Companion>().GetRowOrDefault(id) is not { HP: > 0 } minion || data.GetExcelSheet<CompanionTransient>().GetRowOrDefault(id) is not { } told)
        {
            return [];
        }

        QuestInfoRow Line(uint label, object value) => new(Said(label), Convert.ToString(value, CultureInfo.CurrentCulture) ?? string.Empty) { Compact = true };
        var rows = new List<QuestInfoRow>
        {
            new(Said(9452)) { IsHeader = true },
            Line(9604, minion.HP) with { Beside = Line(9603, minion.Cost) },
            Line(9605, told.Attack) with { Beside = Line(9606, told.Defense) },
            Line(9607, told.Speed),
            Line(9609, Said(told.HasAreaAttack ? 9611u : 9610u)),
        };
        var strong = SheetFacets.StrengthsOf(told).Select(s => L.T(SheetFacets.Strengths[s])).ToList();
        if (strong.Count > 0)
        {
            rows.Add(new QuestInfoRow(L.T(Text.StrongAgainst), Names.Capitalize(string.Join(", ", strong)) ?? string.Empty) { Compact = true });
        }

        if (told.SpecialActionName.ExtractText() is { Length: > 0 } technique)
        {
            var type = told.MinionSkillType.ValueNullable?.Name.ExtractText();
            rows.Add(new QuestInfoRow(Said(9613), string.IsNullOrWhiteSpace(type) ? technique : $"{technique} ({type})") { Compact = true });
            rows.Add(Line(9623, minion.SkillCost));
            rows.Add(new QuestInfoRow(string.Empty, told.SpecialActionDescription.ExtractText().Trim()) { Wraps = true });
        }

        return rows;
    }

    private string? BeastText(uint id, int column)
    {
        var sheet = data.GetExcelSheet<Lumina.Excel.RawRow>(name: "XBMPet");
        return sheet.Columns.Count > column && sheet.Columns[column].Type == Lumina.Data.Structs.Excel.ExcelColumnDataType.String && sheet.GetRowOrDefault(id) is { } row
            ? row.ReadStringColumn(column).ExtractText() : null;
    }
}
