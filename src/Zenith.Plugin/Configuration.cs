using Zenith.Core.Collectibles;
using Zenith.Core.Outfits;
using Dalamud.Configuration;

namespace Zenith;

[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public const int CurrentVersion = 8;

    /// <summary>A file without it is of version 1.</summary>
    public int Version { get; set; } = 1;

    /// <summary>R-937, R-1110; false when there was nothing to do.</summary>
    public bool Upgrade()
    {
        if (Version >= CurrentVersion)
        {
            return false;
        }

        if (Version < 2)
        {
            Spoilers = Spoilers.Upgraded();
        }

        if (Version < 3)
        {
            (ExcludeLegacy, ExcludePremium, ExcludeEvents, ExcludeGameMaster) = (true, false, false, true); // R-1110
            OppositeGender = OppositeGenderPolicy.Exclude;
        }

        if (Version < 4)
        {
            Split(nameof(CollectibleKind.Raid), nameof(CollectibleKind.AllianceRaid)); // R-1741
            Raids.IncludeCategories.ExceptWith([Duties.AllianceRaid, Duties.ChaoticRaid]); // else the list would be empty
        }

        if (Version < 5)
        {
            Split(nameof(CollectibleKind.Dungeon), nameof(CollectibleKind.VariantDungeon)); // R-1782
            Split(nameof(CollectibleKind.Dungeon), nameof(CollectibleKind.DeepDungeon));
            Dungeons.IncludeCategories.ExceptWith([Duties.VariantDungeon, Duties.DeepDungeon]);
        }

        if (Version < 6)
        {
            Split(nameof(CollectibleKind.Dungeon), nameof(CollectibleKind.TreasureDungeon)); // R-2212
            Dungeons.IncludeCategories.Remove(Duties.TreasureDungeon);
        }

        if (Version < 7)
        {
            Reminders = false; // R-2281: both were saved with their first default
            LogbookHideAfter = LogbookHideAfter == 0 ? DefaultHideAfter : LogbookHideAfter;
        }

        TooltipBar = false; // R-2303: it was saved with its first default
        if (LogbookHideAfter == 0)
        {
            (LogbookAutoHide, LogbookHideAfter) = (false, DefaultHideAfter); // R-2289: "never" is now a box
        }

        if (UntrackedRules == Core.Overview.TrackingRules.FirstDefault)
        {
            UntrackedRules = Core.Overview.TrackingRules.Default; // R-2290: never changed by the player
        }

        Version = CurrentVersion;
        return true;
    }

    /// <summary>R-1741, R-1782: a tab taken out of another one starts with the choices made for it.</summary>
    private void Split(string from, string to)
    {
        foreach (var some in (HashSet<string>[])[UntrackedTabs, ListTabs])
        {
            if (some.Contains(from))
            {
                some.Add(to);
            }
        }

        if (Notifications.TryGetValue(from, out var told))
        {
            Notifications.TryAdd(to, told);
        }

        if (Columns.TryGetValue(from, out var columns))
        {
            Columns.TryAdd(to, new Dictionary<string, bool>(columns));
        }
    }

    public ArmoirePolicy Armoire { get; set; } = ArmoirePolicy.CountAsAcquired;

    public OppositeGenderPolicy OppositeGender { get; set; } = OppositeGenderPolicy.Exclude;

    public GenderFilter GenderFilter { get; set; } = GenderFilter.Any;

    public HashSet<CompletionState> States { get; set; } = [];

    public HashSet<string> IncludeCategories { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> ExcludeCategories { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public SetSortOrder Sort { get; set; } = SetSortOrder.Name;

    /// <summary>R-1663: the column that sorts the outfits instead of <see cref="Sort"/>.</summary>
    public string? OutfitSortColumn { get; set; }

    public bool Descending { get; set; }

    /// <summary>R-1110: the global filters; content left out of every count.</summary>
    public bool ExcludePremium { get; set; }

    public bool ExcludeEvents { get; set; }

    /// <summary>R-1162.</summary>
    public bool ExcludePastEvents { get; set; }

    public bool ExcludeLegacy { get; set; } = true;

    public bool ExcludeGameMaster { get; set; } = true;

    /// <summary>R-1120: what is not followed.</summary>
    public Core.Overview.TrackingRule UntrackedRules { get; set; } = Core.Overview.TrackingRules.Default;

    /// <summary>R-2320: the colours leave the outfits and their pieces followed.</summary>
    public bool ColoursSpareOutfits { get; set; } = true;

    /// <summary>Spec R-260: local chat message when a set is completed (off by default).</summary>
    public bool NotifySetCompletion { get; set; }

    /// <summary>
    /// R-407: the places the recommendations examine. Booleans, not a set: a deserialized set would be added to its
    /// default content and a removed source would come back.
    /// </summary>
    public bool AdviceBags { get; set; } = true;

    public bool AdviceArmory { get; set; } = true;

    public bool AdviceEquipped { get; set; }

    public bool AdviceSaddlebag { get; set; } = true;

    public bool AdviceRetainers { get; set; } = true;

    /// <summary>R-1392.</summary>
    public bool AdviceDresser { get; set; } = true;

    /// <summary>R-408: leave out the items of the saved gearsets (off by default).</summary>
    public bool AdviceSkipGearsets { get; set; }

    /// <summary>R-409: leave out the gear the retainers wear (off by default).</summary>
    public bool AdviceSkipRetainerGear { get; set; }

    public bool Examines(Core.Overview.AdviceSource source) => source switch
    {
        Core.Overview.AdviceSource.Bags => AdviceBags,
        Core.Overview.AdviceSource.Armory => AdviceArmory,
        Core.Overview.AdviceSource.Equipped => AdviceEquipped,
        Core.Overview.AdviceSource.Saddlebag => AdviceSaddlebag,
        Core.Overview.AdviceSource.Dresser => AdviceDresser,
        _ => AdviceRetainers,
    };

    public void SetExamined(Core.Overview.AdviceSource source, bool on)
    {
        switch (source)
        {
            case Core.Overview.AdviceSource.Bags: AdviceBags = on; break;
            case Core.Overview.AdviceSource.Armory: AdviceArmory = on; break;
            case Core.Overview.AdviceSource.Equipped: AdviceEquipped = on; break;
            case Core.Overview.AdviceSource.Saddlebag: AdviceSaddlebag = on; break;
            case Core.Overview.AdviceSource.Dresser: AdviceDresser = on; break;
            default: AdviceRetainers = on; break;
        }
    }

    /// <summary>R-421: notification of each type (section key); a missing type is off (R-426 for outfits).</summary>
    public Dictionary<string, Core.Notifications.NotifySetting> Notifications { get; set; } = [];

    /// <summary>R-1685.</summary>
    public Core.Notifications.CardPlace CardPlace { get; set; }

    /// <summary>R-1933.</summary>
    public LootWindowMode LootWindow { get; set; }

    /// <summary>R-1932.</summary>
    public bool LootHideOwned { get; set; }

    /// <summary>R-2230: off until the player wants it.</summary>
    public bool Logbook { get; set; }

    /// <summary>R-2231.</summary>
    public bool LogbookInDuties { get; set; } = true;

    /// <summary>R-2095: not shown.</summary>
    [Newtonsoft.Json.JsonProperty("HereHidden")] // its first name, in the saved settings
    public LogbookSections LogbookHidden { get; set; }

    /// <summary>R-2289.</summary>
    public bool LogbookAutoHide { get; set; } = true;

    /// <summary>R-2101: in seconds, kept while <see cref="LogbookAutoHide"/> is off.</summary>
    [Newtonsoft.Json.JsonProperty("HereHideAfter")] // its first name, in the saved settings
    public int LogbookHideAfter { get; set; } = DefaultHideAfter;

    private const int DefaultHideAfter = 5; // R-2281

    /// <summary>R-2094.</summary>
    [Newtonsoft.Json.JsonProperty("HereClosed")] // its first name, in the saved settings
    public LogbookSections LogbookClosed { get; set; }

    /// <summary>R-2140.</summary>
    public LogbookCalls LogbookCalls { get; set; } = LogbookCalls.All;

    /// <summary>R-2112: all of them; R-2281: off until the player wants them.</summary>
    public bool Reminders { get; set; }

    /// <summary>R-2112: not shown.</summary>
    public ReminderKinds RemindersHidden { get; set; }

    /// <summary>R-2110.</summary>
    public bool RemindersClosed { get; set; }

    /// <summary>R-1961, R-2030: the star of the wishes.</summary>
    public bool ShopColours { get; set; } = true;

    /// <summary>R-2150: the types with a red star, see <see cref="Core.Collectibles.StarTypes"/>.</summary>
    public HashSet<string> StarTypes { get; set; } = [];

    /// <summary>R-2030.</summary>
    public bool ShopObtained { get; set; }

    /// <summary>R-2071.</summary>
    public bool TooltipBar { get; set; } // R-2303

    /// <summary>R-1934.</summary>
    public bool LootOnRight { get; set; } = Core.Overview.ScreenSide.Default.Right;

    public float LootTop { get; set; } = Core.Overview.ScreenSide.Default.Top;

    /// <summary>R-420: the page opened with the native window; empty for the recap.</summary>
    public string StartPage { get; set; } = string.Empty;

    /// <summary>R-2190: the page last shown, never the settings.</summary>
    public string LastPage { get; set; } = string.Empty;

    /// <summary>R-2180: opens the window; null for none.</summary>
    public Core.Overview.KeyCombo? Shortcut { get; set; }

    /// <summary>R-2456: nothing opens during a fight.</summary>
    public bool CombatLock { get; set; } = true;

    /// <summary>R-2460: what the shortcut does not open under the mouse, by <see cref="Core.Overview.HoverKind"/>.</summary>
    public HashSet<string> HoverOff { get; set; } = [];

    /// <summary>R-520: section keys in the player's order; empty for the original one.</summary>
    public List<string> TabOrder { get; set; } = [];

    /// <summary>R-2282: the families in the player's order; empty for the original one.</summary>
    public List<string> FamilyOrder { get; set; } = [];

    /// <summary>R-2283: the tabs and the families not listed.</summary>
    public HashSet<string> HiddenTabs { get; set; } = [];

    /// <summary>R-2322: the tabs and the families the global search leaves out.</summary>
    public HashSet<string> UnsearchedTabs { get; set; } = [];

    /// <summary>R-920: nothing is followed.</summary>
    public bool TrackingOff { get; set; }

    /// <summary>R-920: sections left out.</summary>
    public HashSet<string> UntrackedTabs { get; set; } = [];

    /// <summary>R-1723.</summary>
    public RaidMode RaidMode { get; set; }

    /// <summary>R-1743.</summary>
    public Dictionary<CollectibleKind, StandingFilter> StandingFilters { get; set; } = [];

    /// <summary>R-1821.</summary>
    public EventFilter EventFilter { get; set; }

    /// <summary>R-1727: the tabs shown as a list although they have cards.</summary>
    public HashSet<string> ListTabs { get; set; } = [];

    /// <summary>R-944.</summary>
    public bool HideEpic { get; set; }

    /// <summary>R-930.</summary>
    public Core.Overview.SpoilerRules Spoilers { get; set; } = new();

    /// <summary>R-912: by section, the columns that are not as they are by default.</summary>
    public Dictionary<string, Dictionary<string, bool>> Columns { get; set; } = [];

    /// <summary>R-2040: the recap was left on its expansions.</summary>
    public bool RecapByExpansion { get; set; }

    /// <summary>R-432: tabs without progress bar (one-line header).</summary>
    public bool HideTabBars { get; set; }

    /// <summary>R-1211: how long before a schedule is told, in minutes on Earth.</summary>
    public int ScheduleNotice { get; set; } = 10;

    /// <summary>R-1172, R-1210: false: the colour of its name tells the state of a line.</summary>
    public bool QuestStateText { get; set; }

    /// <summary>R-1329.</summary>
    public bool CompactHeads { get; set; } = true;

    /// <summary>R-1344.</summary>
    public bool HideDescriptions { get; set; }

    /// <summary>R-1490: takes much memory.</summary>
    public bool OtherLanguages { get; set; }

    public static readonly System.Numerics.Vector4 DefaultBarColor = new(0.36f, 0.62f, 0.95f, 1f);

    public static readonly System.Numerics.Vector4 DefaultBarDoneColor = new(0.35f, 0.75f, 0.38f, 1f);

    public static readonly System.Numerics.Vector4 DefaultBarBackColor = new(0.10f, 0.10f, 0.13f, 0.85f);

    public static readonly System.Numerics.Vector4 DefaultBarFilterColor = new(1f, 0xDB / 255f, 0x38 / 255f, 1f); // R-963: #FFDB38FF

    /// <summary>R-490, R-493: the progress bars.</summary>
    public Core.Overview.BarShape BarShape { get; set; } = Core.Overview.BarShape.Flat;

    public System.Numerics.Vector4 BarColor { get; set; } = DefaultBarColor;

    /// <summary>R-1611: when everything is obtained.</summary>
    public System.Numerics.Vector4 BarDoneColor { get; set; } = DefaultBarDoneColor;

    public System.Numerics.Vector4 BarBackColor { get; set; } = DefaultBarBackColor;

    /// <summary>R-963.</summary>
    public System.Numerics.Vector4 BarFilterColor { get; set; } = DefaultBarFilterColor;

    /// <summary>R-234: every section grouped by expansion.</summary>
    public bool GroupAllByExpansion { get; set; }

    /// <summary>Outfit list grouped by expansion (spec F21).</summary>
    public bool GroupOutfitsByExpansion { get; set; }

    /// <summary>Former shared wishlist, moved to the first character (spec R-240).</summary>
    public HashSet<string> Wishlist { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Wishlist entries "Section:id" per character, keyed by content id in hexadecimal (spec F22, R-240).</summary>
    public Dictionary<string, HashSet<string>> Wishlists { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Selected section in the side bar: "Recap", "Wishlist", or a section name.</summary>
    public string SelectedView { get; set; } = "Recap";

    public CollectibleFilterSettings Minions { get; set; } = new();

    public CollectibleFilterSettings Mounts { get; set; } = new();

    public CollectibleFilterSettings Cards { get; set; } = new();

    public CollectibleFilterSettings Emotes { get; set; } = new();

    public CollectibleFilterSettings Hairstyles { get; set; } = new();

    public CollectibleFilterSettings Orchestrion { get; set; } = new();

    public CollectibleFilterSettings PortraitFrames { get; set; } = new();

    public CollectibleFilterSettings FashionAccessories { get; set; } = new();

    public CollectibleFilterSettings Facewear { get; set; } = new();

    public CollectibleFilterSettings BlueMagic { get; set; } = new();

    public CollectibleFilterSettings Beasts { get; set; } = new();

    public CollectibleFilterSettings Achievements { get; set; } = new();

    public CollectibleFilterSettings Titles { get; set; } = new();

    public CollectibleFilterSettings Fish { get; set; } = new(); // F43

    public CollectibleFilterSettings Vistas { get; set; } = new();

    public CollectibleFilterSettings Bardings { get; set; } = new();

    public CollectibleFilterSettings Leves { get; set; } = new();

    public CollectibleFilterSettings Dungeons { get; set; } = new();

    public CollectibleFilterSettings Trials { get; set; } = new(); // F50

    public CollectibleFilterSettings Raids { get; set; } = new();

    public CollectibleFilterSettings Quests { get; set; } = new(); // F52

    public CollectibleFilterSettings Weapons { get; set; } = new();

    public CollectibleFilterSettings Tools { get; set; } = new();

    public CollectibleFilterSettings Armours { get; set; } = new(); // F59

    public CollectibleFilterSettings Crafts { get; set; } = new(); // F60

    public CollectibleFilterSettings Fates { get; set; } = new(); // F65

    public Dictionary<CollectibleKind, CollectibleFilterSettings> Items { get; set; } = []; // F68

    /// <summary>R-723: made once with the default exclusion, then as the player leaves them.</summary>
    private CollectibleFilterSettings ItemsOf(CollectibleKind kind)
    {
        if (!Items.TryGetValue(kind, out var settings))
        {
            Items[kind] = settings = new CollectibleFilterSettings();
            settings.ExcludeCategories.UnionWith(MiscItems.ExclusionOf(kind));
        }

        return settings;
    }

    public CollectibleFilterSettings For(CollectibleKind kind) => kind switch
    {
        CollectibleKind.Minion => Minions,
        CollectibleKind.Mount => Mounts,
        CollectibleKind.Emote => Emotes,
        CollectibleKind.Hairstyle => Hairstyles,
        CollectibleKind.Orchestrion => Orchestrion,
        CollectibleKind.PortraitFrame => PortraitFrames,
        CollectibleKind.FashionAccessory => FashionAccessories,
        CollectibleKind.Facewear => Facewear,
        CollectibleKind.BlueMagic => BlueMagic,
        CollectibleKind.Beast => Beasts,
        CollectibleKind.Achievement => Achievements,
        CollectibleKind.Title => Titles,
        CollectibleKind.Fish => Fish,
        CollectibleKind.Vista => Vistas,
        CollectibleKind.Barding => Bardings,
        CollectibleKind.Leve => Leves,
        CollectibleKind.Dungeon => Dungeons,
        CollectibleKind.Trial => Trials,
        CollectibleKind.Raid => Raids,
        CollectibleKind.Quest => Quests,
        CollectibleKind.Weapon => Weapons,
        CollectibleKind.Tool => Tools,
        CollectibleKind.Armour => Armours,
        CollectibleKind.Craft => Crafts,
        CollectibleKind.Fate => Fates,
        _ when Standings.IsRanked(kind) || kind is CollectibleKind.Instance or CollectibleKind.AllianceRaid or CollectibleKind.VariantDungeon or CollectibleKind.DeepDungeon or CollectibleKind.TreasureDungeon or CollectibleKind.HuntingLog or CollectibleKind.AetherCurrent or CollectibleKind.Memento or CollectibleKind.Voyage or CollectibleKind.Event or CollectibleKind.Monster or CollectibleKind.Npc or CollectibleKind.FieldOperation or CollectibleKind.SideContent || Areas.Kinds.Contains(kind) || MiscItems.Kinds.Contains(kind) => ItemsOf(kind),
        _ => Cards,
    };
}

/// <summary>Filters of one collectible tab (spec F13).</summary>
[Serializable]
public sealed class CollectibleFilterSettings
{
    public OwnershipFilter Ownership { get; set; } = OwnershipFilter.All;

    public HashSet<string> IncludeCategories { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> ExcludeCategories { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public CollectibleSort Sort { get; set; } = CollectibleSort.Order;

    /// <summary>R-953: the column that sorts instead, null for none.</summary>
    public string? SortColumn { get; set; }

    public bool Descending { get; set; }

    public bool GroupByExpansion { get; set; }
}
