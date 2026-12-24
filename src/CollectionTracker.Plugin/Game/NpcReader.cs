using CollectionTracker.Core.Collectibles;
using Dalamud.Plugin.Services;
using Lumina.Excel.Sheets;

namespace CollectionTracker.Game;

/// <summary>Spec F108: the named people of the game, with what its sheets say of them.</summary>
internal static class NpcReader
{
    private const int MaxDepth = 3;

    /// <param name="keepers">R-1200: those who keep a game of chance.</param>
    public static NpcCatalog Load(IDataManager data, MerchantPlaces people, IReadOnlySet<uint> keepers)
    {
        var bases = data.GetExcelSheet<ENpcBase>();
        var quests = new Dictionary<uint, List<NpcQuest>>();
        foreach (var quest in data.GetExcelSheet<Quest>().Where(q => q.JournalGenre.RowId != 0 && !q.Name.IsEmpty && q.IssuerStart.RowId != 0)) // not the former versions, out of the journal
        {
            if (!quests.TryGetValue(quest.IssuerStart.RowId, out var given))
            {
                quests[quest.IssuerStart.RowId] = given = [];
            }

            given.Add(QuestOf(quest));
        }

        var clients = data.GetExcelSheet<SatisfactionNpc>().Select(s => s.Npc.RowId).Where(n => n != 0).ToHashSet();
        var articles = new[] { Dalamud.Game.ClientLanguage.French, Dalamud.Game.ClientLanguage.English, Dalamud.Game.ClientLanguage.German }.Select(l => data.GetExcelSheet<ENpcResident>(l)).ToList();
        var rows = new List<NpcRow>();
        foreach (var person in data.GetExcelSheet<ENpcResident>().Where(n => !n.Singular.IsEmpty))
        {
            if (people.Describe(person.RowId) is not { } known)
            {
                continue;
            }

            var own = bases.GetRowOrDefault(person.RowId);
            var roles = people.ShopsOf(person.RowId).Any() ? NpcRoles.Merchant : NpcRoles.None;
            var cards = new List<TripleTriad>();
            foreach (var handler in own?.ENpcData.Select(h => h.RowId).Where(h => h != 0) ?? [])
            {
                roles |= RoleOf(data, handler, cards, 0);
            }

            var given = quests.GetValueOrDefault(person.RowId) ?? [];
            roles |= (given.Count > 0 ? NpcRoles.Quests : NpcRoles.None) | (clients.Contains(person.RowId) ? NpcRoles.Deliveries : NpcRoles.None);
            var (sells, exchanges) = people.Trades(person.RowId);
            var map = known.Zone is null ? null : people.MapOf(person.RowId);
            rows.Add(new NpcRow(person.RowId, known.Name)
            {
                Title = Clean(person.Title.ExtractText()),
                Zone = known.Zone,
                Region = map?.PlaceNameRegion.ValueNullable?.Name.ExtractText(),
                Expansion = map?.TerritoryType.ValueNullable is { } territory ? (int)territory.ExVersion.RowId : null,
                Place = known.Place,
                Roles = roles,
                People = own is { } body ? PeopleOf(body) : null,
                Quests = given,
                Cards = [.. cards.SelectMany(c => c.ItemPossibleReward).Select(r => r.RowId).Where(r => r != 0).Distinct()],
                Matches = [.. cards.Select(MatchOf)],
                Sells = sells,
                Exchanges = exchanges,
                Prizes = keepers.Contains(person.RowId),
                Body = own is { } figure ? BodyOf(figure, articles.Count(a => a.GetRowOrDefault(person.RowId)?.Article == 1) > 1) : null, // R-1130
            });
        }

        return Npcs.Build(rows, Ui.L.Language);
    }

    /// <summary>What a person does, directly or through a choice; the upper half of an id tells its sheet.</summary>
    private static NpcRoles RoleOf(IDataManager data, uint handler, List<TripleTriad> cards, int depth)
    {
        switch (handler >> 16)
        {
            case 0x02 or 0x12: // Warp, ChocoboTaxiStand
                return NpcRoles.Travel;
            case 0x06: // GuildleveAssignment
                return NpcRoles.Leves;
            case 0x23 when data.GetExcelSheet<TripleTriad>().TryGetRow(handler, out var opponent):
                if (opponent.ItemPossibleReward.Any(r => r.RowId != 0)) // not the lessons
                {
                    cards.Add(opponent);
                }

                return NpcRoles.Cards;
            case 0x32 when depth < MaxDepth && data.GetExcelSheet<TopicSelect>().TryGetRow(handler, out var topic):
                return topic.Shop.Where(s => s.RowId != 0).Aggregate(NpcRoles.None, (all, s) => all | RoleOf(data, s.RowId, cards, depth + 1));
            case 0x36 when depth < MaxDepth && data.GetExcelSheet<PreHandler>().TryGetRow(handler, out var before) && before.Target.RowId != 0:
                return RoleOf(data, before.Target.RowId, cards, depth + 1);
            default:
                return NpcRoles.None;
        }
    }

    /// <summary>R-1183: by the first number of the zone.</summary>
    public static IReadOnlyDictionary<uint, IReadOnlyList<NpcQuest>> QuestsIn(IDataManager data, IEnumerable<AreaSource> areas)
    {
        var lineOf = areas.SelectMany(a => a.Territories.Select(t => (Zone: t, Line: a.Territories[0]))).ToDictionary(a => a.Zone, a => a.Line);
        return data.GetExcelSheet<Quest>().Where(q => q.JournalGenre.RowId != 0 && !q.Name.IsEmpty) // not the former versions, out of the journal
            .Select(q => (Quest: q, Line: lineOf.GetValueOrDefault(q.IssuerLocation.ValueNullable?.Territory.RowId ?? 0))).Where(q => q.Line != 0)
            .GroupBy(q => q.Line).ToDictionary(g => g.Key, g => (IReadOnlyList<NpcQuest>)[.. g.Select(q => QuestOf(q.Quest) with { Place = MapPlaces.AtLevel(q.Quest.IssuerLocation.ValueNullable) })]);
    }

    internal static NpcQuest QuestOf(Quest quest)
        => new(quest.RowId, quest.Name.ExtractText().TrimStart('\uE0BE', '\uE0BF', ' '), quest.ClassJobLevel[0] + quest.QuestLevelOffset, (uint)Math.Max(0, quest.JournalGenre.ValueNullable?.Icon ?? 0));

    /// <summary>R-1135.</summary>
    private static CardMatch MatchOf(TripleTriad match)
        => new(match.Fee, [.. match.TripleTriadRule.Where(r => r.RowId != 0).Select(r => r.ValueNullable?.Name.ExtractText()).OfType<string>().Where(r => r.Length > 0)], match.UsesRegionalRules, match.StartTime, match.EndTime)
        {
            Quests = [.. match.PreviousQuest.Where(q => q.RowId != 0).Select(q => q.ValueNullable).OfType<Quest>().Select(QuestOf)],
        };

    /// <summary>R-1130.</summary>
    /// <param name="proper">The name takes no article in two languages out of three: the sheet of one language has mistakes.</param>
    private static NpcBody BodyOf(ENpcBase body, bool proper)
    {
        var human = body.ModelChara.RowId == 0 && body.Race.RowId != 0;
        return new NpcBody(
            proper,
            body.ModelChara.RowId,
            human ? $"{body.Race.RowId} {body.Gender} {body.Tribe.RowId}" : null,
            human ? string.Join(' ', body.Race.RowId, body.Gender, body.Tribe.RowId, body.BodyType, body.Height, body.Face, body.HairStyle, body.HairColor, body.SkinColor, body.EyeHeterochromia, body.EyeColor, body.Eyebrows, body.EyeShape, body.Nose, body.Jaw, body.Mouth, body.FacialFeature) : null);
    }

    /// <summary>The race and the tribe, null for a body that is not one of the characters'.</summary>
    private static string? PeopleOf(ENpcBase body)
    {
        if (body.ModelChara.RowId != 0 || body.Race.RowId == 0 || body.Race.ValueNullable is not { } race)
        {
            return null;
        }

        var woman = body.Gender == 1;
        var name = (woman ? race.Feminine : race.Masculine).ExtractText();
        var tribe = body.Tribe.RowId != 0 && body.Tribe.ValueNullable is { } clan ? (woman ? clan.Feminine : clan.Masculine).ExtractText() : string.Empty;
        return tribe.Length == 0 ? name : $"{name} ({tribe})";
    }

    /// <summary>Without the German endings.</summary>
    private static string Clean(string raw) => raw.Replace("[a]", string.Empty, StringComparison.Ordinal).Replace("[p]", string.Empty, StringComparison.Ordinal);
}
