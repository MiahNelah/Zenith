using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Outfits;
using Zenith.Core.Sources;

namespace Zenith.Ui;

/// <summary>Translated labels of domain values, and colours.</summary>
internal static class Labels
{
    public static readonly Vector4 Green = new(0.45f, 0.85f, 0.45f, 1f);
    public static readonly Vector4 Yellow = new(0.95f, 0.80f, 0.35f, 1f);
    public static readonly Vector4 Blue = new(0.50f, 0.75f, 1.00f, 1f);
    public static readonly Vector4 Grey = new(0.60f, 0.60f, 0.60f, 1f);
    public static readonly Vector4 Red = new(0.95f, 0.45f, 0.45f, 1f);
    public static readonly Vector4 White = new(1f, 1f, 1f, 1f);
    public static readonly Vector4 Faint = new(0.45f, 0.45f, 0.45f, 0.8f);

    /// <summary>Label added by the outfit source builder for Mog Station items (spec R-63).</summary>
    private const string MogStationLabel = "Mog Station";

    public static string Of(CompletionState state) => L.T(state switch
    {
        CompletionState.NotStarted => Text.CompletionNotStarted,
        CompletionState.InProgress => Text.CompletionInProgress,
        CompletionState.Complete => Text.CompletionComplete,
        _ => Text.CompletionNotApplicable,
    });

    public static Vector4 OfState(Core.Overview.RowStatus state) => state switch { Core.Overview.RowStatus.Owned => Green, Core.Overview.RowStatus.Available => Yellow, Core.Overview.RowStatus.Missing => Red, _ => Grey };

    public static Vector4 ColorOf(CompletionState state) => state switch
    {
        CompletionState.Complete => Green,
        CompletionState.InProgress => Yellow,
        CompletionState.NotStarted => Red,
        _ => Grey,
    };

    public static string Of(PieceState state) => L.T(state switch
    {
        PieceState.Registered => Text.PieceRegistered,
        PieceState.InArmoire => Text.PieceInArmoire,
        PieceState.InDresser => Text.PieceInDresser,
        PieceState.InOtherSet => Text.PieceInOtherSet,
        PieceState.InInventory => Text.PieceInInventory,
        PieceState.InSaddlebag => Text.PieceInSaddlebag,
        PieceState.InRetainer => Text.PieceInRetainer,
        _ => Text.PieceMissing,
    });

    public static Vector4 ColorOf(PieceState state) => state switch
    {
        PieceState.Registered or PieceState.InDresser or PieceState.InArmoire => Green,
        PieceState.Missing => Red,
        PieceState.InOtherSet => Blue,
        _ => Yellow,
    };

    public static string Of(PieceCounting counting) => counting switch
    {
        PieceCounting.ExcludedArmoire => L.T(Text.CountingExcludedArmoire),
        PieceCounting.ExcludedGender => L.T(Text.CountingExcludedGender),
        _ => string.Empty,
    };

    public static string Of(EquipSlot slot) => L.T(Armours.SlotLabel(slot));

    public static string Of(OwnershipSource source) => L.T(source switch
    {
        OwnershipSource.Dresser => Text.SourceDresser,
        OwnershipSource.Armoire => Text.SourceArmoire,
        OwnershipSource.Inventory => Text.SourceInventory,
        OwnershipSource.Saddlebag => Text.SourceSaddlebag,
        _ => Text.SourceRetainers,
    });

    public static string Of(GenderFilter filter) => L.T(filter switch
    {
        GenderFilter.Wearable => Text.GenderWearable,
        GenderFilter.OppositeOnly => Text.GenderOppositeOnly,
        _ => Text.GenderAll,
    });

    public static string Of(SetSortOrder sort) => L.T(sort switch
    {
        SetSortOrder.Name => Text.SortName,
        SetSortOrder.Progress => Text.SortProgress,
        SetSortOrder.State => Text.ColumnStatus,
        SetSortOrder.Pieces => Text.ColumnPieces,
        _ => Text.SortGameOrder,
    });

    public static string Of(CollectibleKind kind) => Areas.GroupOf(kind) is { } content ? Category(content) : L.T(kind switch
    {
        CollectibleKind.Minion => Text.TabMinions,
        CollectibleKind.Mount => Text.TabMounts,
        CollectibleKind.Emote => Text.TabEmotes,
        CollectibleKind.Hairstyle => Text.TabHairstyles,
        CollectibleKind.Orchestrion => Text.TabOrchestrion,
        CollectibleKind.PortraitFrame => Text.TabPortraitFrames,
        CollectibleKind.FashionAccessory => Text.TabFashionAccessories,
        CollectibleKind.Facewear => Text.TabFacewear,
        CollectibleKind.BlueMagic => Text.TabBlueMagic,
        CollectibleKind.Beast => Text.TabBeasts,
        CollectibleKind.Achievement => Text.TabAchievements,
        CollectibleKind.Title => Text.TabTitles,
        CollectibleKind.Fish => Text.TabFish, // R-460
        CollectibleKind.Vista => Text.TabVistas,
        CollectibleKind.Barding => Text.TabBardings,
        CollectibleKind.Leve => Text.TabLeves,
        CollectibleKind.Instance => Text.TabInstances, // F167
        CollectibleKind.Dungeon => Text.TabDungeons,
        CollectibleKind.VariantDungeon => Text.TabVariantDungeons, // F188
        CollectibleKind.DeepDungeon => Text.TabDeepDungeons,
        CollectibleKind.TreasureDungeon => Text.TabTreasureDungeons, // F232
        CollectibleKind.Trial => Text.TabTrials,
        CollectibleKind.Raid => Text.TabRaids,
        CollectibleKind.AllianceRaid => Text.TabAllianceRaids, // F184
        CollectibleKind.Quest => Text.TabQuests,
        CollectibleKind.Weapon => Text.TabWeapons,
        CollectibleKind.Tool => Text.TabTools,
        CollectibleKind.Armour => Text.TabArmour,
        CollectibleKind.Craft => Text.TabCraft,
        CollectibleKind.Voyage => Text.TabVoyages,
        CollectibleKind.Memento => Text.TabMementos,
        CollectibleKind.HuntingLog => Text.TabHuntingLog,
        CollectibleKind.Delivery => Text.NpcDeliveries, // F164
        CollectibleKind.Tribe => Text.TabTribes, // F165
        CollectibleKind.Job => Text.TabJobs, // F166
        CollectibleKind.AetherCurrent => Text.TabCurrents,
        CollectibleKind.Event => Text.TabEvents,
        CollectibleKind.Fate => Text.TabFates, // R-696
        CollectibleKind.Misc => Text.TabMisc, // R-720
        CollectibleKind.SideContent => Text.TabSideContents, // R-1250
        CollectibleKind.OtherMisc => Text.TabOther,
        CollectibleKind.Currency => Text.TabCurrency,
        CollectibleKind.SoulCrystal => Text.TabSoulCrystals,
        CollectibleKind.Coffer => Text.TabCoffers,
        CollectibleKind.TreasureMap => Text.TabTreasureMaps,
        CollectibleKind.FadedRoll => Text.TabFadedRolls,
        CollectibleKind.PortraitKit => Text.TabPortraitKits,
        CollectibleKind.Tackle => Text.TabBaits,
        CollectibleKind.Material => Text.TabMaterial,
        CollectibleKind.Consumable => Text.TabConsumable,
        CollectibleKind.Furnishing => Text.TabFurnishing,
        CollectibleKind.HouseExterior => Text.TabHouseExterior,
        CollectibleKind.HouseInterior => Text.TabHouseInterior,
        CollectibleKind.OutdoorFurnishing => Text.TabOutdoor,
        CollectibleKind.Tabletop => Text.TabTabletop,
        CollectibleKind.WallMounted => Text.TabWallMounted,
        CollectibleKind.Painting => Text.TabPainting,
        CollectibleKind.Materia => Text.TabMateria,
        CollectibleKind.Dye => Text.TabDye,
        CollectibleKind.Monster => Text.TabMonsters, // R-760
        CollectibleKind.Npc => Text.TabNpcs, // R-1100
        CollectibleKind.Gardening => Text.TabGardening,
        CollectibleKind.Vessel => Text.TabVessel,
        _ => Text.TabCards,
    });

    /// <summary>Kinds whose game order is a number shown in its own column (cards, blue magic).</summary>
    public static bool HasNumber(CollectibleKind kind) => kind is CollectibleKind.TripleTriadCard or CollectibleKind.BlueMagic or CollectibleKind.Vista; // R-465

    public static string Of(RestorationState state) => state switch
    {
        RestorationState.Complete => L.T(Text.RestorationComplete),
        RestorationState.Partial => L.T(Text.RestorationPartial),
        _ => string.Empty,
    };

    /// <summary>R-477: an activity is done, not obtained.</summary>
    public static bool IsActivity(CollectibleKind kind) => kind is CollectibleKind.Leve or CollectibleKind.Quest || Duties.IsDuty(kind);

    public static string Of(OwnershipFilter filter) => L.T(filter switch
    {
        OwnershipFilter.Available => Text.StatusUnlocked,
        OwnershipFilter.Locked => Text.StatusLocked,
        OwnershipFilter.Owned => Text.FilterOwned,
        OwnershipFilter.Missing => Text.FilterMissing,
        OwnershipFilter.Restorable => Text.FilterRestorable,
        OwnershipFilter.Untracked => Text.CraftUntracked,
        _ => Text.FilterAll,
    });

    public static string Of(CollectibleSort sort, CollectibleKind kind) => L.T(sort switch
    {
        CollectibleSort.Name => Text.SortName,
        CollectibleSort.Id => Text.SortId,
        _ => HasNumber(kind) ? Text.SortNumber : Text.SortGameOrder,
    });

    public static string Category(string category) => L.Category(category);

    /// <summary>R-900: a source without its category.</summary>
    public static string OfSource(SetSource source) => source.Label.Trim() == MogStationLabel ? L.T(Text.MogStation) : source.Label.Trim();

    public static string Describe(SetSource source)
    {
        var label = OfSource(source);
        return source.Category == MiscItems.Item ? label // R-771: "Item" says nothing
            : label.Length == 0 ? Category(source.Category) : $"{Category(source.Category)} — {label}";
    }
}
