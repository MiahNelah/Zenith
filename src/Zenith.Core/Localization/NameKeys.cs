using Zenith.Core.Collectibles;

namespace Zenith.Core.Localization;

/// <summary>Spec R-1481: the sheet that names each thing.</summary>
public static class NameKeys
{
    public const string Item = "Item";
    public const string Quest = "Quest";
    public const string Zone = "TerritoryType";
    public const string Person = "ENpcResident";
    public const string Monster = "BNpcName";
    public const string Fate = "Fate";
    public const string Leve = "Leve";
    public const string Duty = "ContentFinderCondition";
    public const string Minion = "Companion";
    public const string Mount = "Mount";
    public const string Accessory = "Ornament";
    public const string Memento = "McGuffin";
    public const string Spell = "AozAction";
    public const string Hairstyle = "CharaMakeCustomize";
    public const string Tribe = "BeastTribe";
    public const string Job = "ClassJob";

    /// <summary>The recipes and the fish have the names of their items.</summary>
    public const string Recipe = "Recipe";
    public const string Fish = "Fish";

    /// <summary>Not a sheet: the lines of the calendar.</summary>
    public const string Event = "Event";

    /// <summary>Null when the number of a tab is not that of a sheet: its name is then found by its text.</summary>
    public static NameKey? Of(CollectibleKind kind, uint id) => kind == CollectibleKind.PortraitFrame && PortraitKits.PartOf(id) is { Part: not PortraitPart.Frame } part ? new NameKey(PortraitKits.SheetOf(part.Part), part.Row) // R-1623
            : SheetOf(kind) is { } sheet && id != 0 ? new NameKey(sheet, id) : null;

    private static string? SheetOf(CollectibleKind kind) => kind switch
    {
        CollectibleKind.Minion => Minion,
        CollectibleKind.Mount => Mount,
        CollectibleKind.TripleTriadCard => "TripleTriadCard",
        CollectibleKind.Emote => "Emote",
        CollectibleKind.Hairstyle => Hairstyle,
        CollectibleKind.Orchestrion => "Orchestrion",
        CollectibleKind.PortraitFrame => "BannerFrame",
        CollectibleKind.FashionAccessory => Accessory,
        CollectibleKind.Facewear => "GlassesStyle",
        CollectibleKind.BlueMagic => Spell,
        CollectibleKind.Achievement => "Achievement",
        CollectibleKind.Title => "Title",
        CollectibleKind.Vista => "Adventure",
        CollectibleKind.Barding => "BuddyEquip",
        CollectibleKind.Leve => Leve,
        CollectibleKind.Instance or CollectibleKind.Dungeon or CollectibleKind.Raid or CollectibleKind.AllianceRaid or CollectibleKind.Trial or CollectibleKind.VariantDungeon or CollectibleKind.DeepDungeon or CollectibleKind.TreasureDungeon => Duty,
        CollectibleKind.Quest => Quest,
        CollectibleKind.Fate => Fate,
        CollectibleKind.Monster => Monster,
        CollectibleKind.Npc or CollectibleKind.Delivery => Person,
        CollectibleKind.Memento => Memento,
        CollectibleKind.Tribe => Tribe,
        CollectibleKind.Job => Job,
        CollectibleKind.Craft => Recipe,
        CollectibleKind.Fish => Fish,
        CollectibleKind.Event => Event,
        CollectibleKind.Weapon or CollectibleKind.Tool or CollectibleKind.Armour => Item,
        _ when MiscItems.Kinds.Contains(kind) => Item,
        _ when Areas.Kinds.Contains(kind) => Zone,
        _ => null,
    };

    /// <summary>What a page is about.</summary>
    public static NameKey? Of(InfoTarget? page) => page is not { Id: not 0 } at ? null : at.Kind switch
    {
        InfoKind.Fate => new NameKey(Fate, at.Id),
        InfoKind.Leve => new NameKey(Leve, at.Id),
        InfoKind.Merchant => new NameKey(Person, at.Id),
        InfoKind.Monster => new NameKey(Monster, at.Id),
        InfoKind.Duty => new NameKey(Duty, at.Id),
        InfoKind.Area => new NameKey(Zone, at.Id),
        InfoKind.Event => new NameKey(Event, at.Id),
        InfoKind.Sources or InfoKind.Standing or InfoKind.Job => Of(at.Tab, at.Id),
        InfoKind.Item or InfoKind.Use or InfoKind.Container or InfoKind.Desynthesis or InfoKind.Reduction or InfoKind.Outfit => new NameKey(Item, at.Id),
        _ => null,
    };
}
