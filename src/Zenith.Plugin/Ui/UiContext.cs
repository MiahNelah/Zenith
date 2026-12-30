using Zenith.Core.Localization;
using Zenith.Core.Overview;
using Zenith.Core.Sources;
using Dalamud.Plugin.Services;

namespace Zenith.Ui;

/// <summary>State shared by every view: configuration, wishlist (F22), expansion names (F21), textures.</summary>
internal sealed class UiContext(Configuration config, Action save, ITextureProvider textures, IReadOnlyList<string> expansionNames, Func<ulong> character)
{
    public Configuration Config { get; } = config;

    public ITextureProvider Textures { get; } = textures;

    /// <summary>Incremented when the wishlist changes.</summary>
    public int WishlistVersion { get; private set; }

    public void Save() => save();

    /// <summary>Incremented when the order of the tabs changes, or which ones are hidden.</summary>
    public int TabOrderVersion { get; private set; }

    /// <summary>R-520, R-521: sections in the player's order.</summary>
    public IReadOnlyList<string> Ordered(IReadOnlyList<string> sections) => TabFamilies.Order(Config.TabOrder, sections, Config.FamilyOrder); // R-1923

    /// <summary>R-522: empty for the original order.</summary>
    public void SetTabOrder(IEnumerable<string> sections)
    {
        Config.TabOrder = [.. sections];
        TabOrderVersion++;
        Save();
    }

    /// <summary>R-2282.</summary>
    public IReadOnlyList<TabFamily> Families => TabFamilies.InOrder(Config.FamilyOrder);

    /// <summary>R-2282: empty for the original order.</summary>
    public void SetFamilyOrder(IEnumerable<string> families)
    {
        Config.FamilyOrder = [.. families];
        TabOrderVersion++;
        Save();
    }

    /// <summary>R-2283: a tab or a family.</summary>
    public void SetHidden(string id, bool hidden)
    {
        _ = hidden ? Config.HiddenTabs.Add(id) : Config.HiddenTabs.Remove(id);
        TabOrderVersion++;
        Save();
    }

    /// <summary>R-2322: incremented when what is searched changes.</summary>
    public int SearchVersion { get; private set; }

    /// <summary>R-2322: like the eye, by the tab, the one it is under and its family.</summary>
    public bool Searches(string section) => TabVisibility.Shows(Config.UnsearchedTabs, section);

    public void SetSearched(string id, bool searched)
    {
        _ = searched ? Config.UnsearchedTabs.Remove(id) : Config.UnsearchedTabs.Add(id);
        SearchVersion++;
        Save();
    }

    /// <summary>R-920: incremented when what is followed changes.</summary>
    public int TrackingVersion { get; private set; }

    public bool Follows(string? section) => Tracking.Follows(section, Config.TrackingOff, Config.UntrackedTabs);

    /// <summary>R-2403: the choice made for this tab, whatever the main switch says: for the notifications and the advice.</summary>
    public bool Watches(string? section) => Tracking.Follows(section, false, Config.UntrackedTabs);

    public void SetTracking(bool on)
    {
        Config.TrackingOff = !on;
        TrackingVersion++;
    }

    public void SetTracking(string section, bool on)
    {
        Tracking.Set(Config.UntrackedTabs, section, on);
        TrackingVersion++;
    }

    /// <summary>R-2150: incremented when the types with a red star change.</summary>
    public int StarVersion { get; private set; }

    public bool Starred(string? section) => Core.Collectibles.StarTypes.Has(Config.StarTypes, section);

    public Native.Toggle StarToggle(string section, string label) => new(label, () => Config.StarTypes.Contains(section), on =>
    {
        _ = on ? Config.StarTypes.Add(section) : Config.StarTypes.Remove(section);
        StarVersion++;
    });

    /// <summary>R-944: the page of the main scenario.</summary>
    public void SetEpic(bool on)
    {
        Config.HideEpic = !on;
        TrackingVersion++;
    }

    /// <summary>R-924: the setting of a tab, kept while nothing is followed.</summary>
    public Native.Toggle TrackingToggle(string section, string label) => new(label, () => !Config.UntrackedTabs.Contains(section), on => SetTracking(section, on));

    /// <summary>R-930: incremented when what is hidden changes.</summary>
    public int SpoilerVersion { get; private set; }

    public void SetSpoilers(Action<SpoilerRules> change)
    {
        change(Config.Spoilers);
        SpoilerVersion++;
    }

    /// <summary>R-946: where the story is simulated, null for the real one; never saved.</summary>
    public int? SimulatedStory { get; private set; }

    public void SimulateStory(int? stage)
    {
        SimulatedStory = stage;
        SpoilerVersion++;
    }

    /// <summary>R-375: shows the "not read" warnings as if nothing had been read; never saved.</summary>
    public bool SimulateUnread { get; set; }

    /// <summary>R-1110.</summary>
    public ContentExclusion Exclusion => new(Config.ExcludePremium, Config.ExcludeEvents, Config.ExcludeLegacy)
    {
        GameMaster = Config.ExcludeGameMaster,
        PastEvents = Config.ExcludePastEvents ? DateOnly.FromDateTime(DateTime.UtcNow) : null, // R-1162
        OppositeGender = Config.OppositeGender == Core.Outfits.OppositeGenderPolicy.Exclude,
        Character = Gender(),
    };

    /// <summary>F153: the names in the other languages, for what is searched.</summary>
    public Func<string?, Core.Search.OtherNames> NamesFor { get; init; } = _ => Core.Search.OtherNames.None;

    /// <summary>R-2131: the weather the game shows; framework thread only.</summary>
    public Func<Core.Collectibles.SeenWeather?> Seen { get; init; } = () => null;

    /// <summary>R-1112: null without character.</summary>
    public Func<Core.Outfits.Gender?> Gender { get; init; } = () => null;

    public bool Applies(TrackingRule rule) => Config.UntrackedRules.HasFlag(rule);

    /// <summary>R-1120.</summary>
    public void SetRule(TrackingRule rule, bool on)
    {
        Config.UntrackedRules = on ? Config.UntrackedRules | rule : Config.UntrackedRules & ~rule;
        TrackingVersion++;
    }

    /// <summary>R-2320.</summary>
    public void SetColoursSpareOutfits(bool on)
    {
        Config.ColoursSpareOutfits = on;
        TrackingVersion++;
    }

    /// <summary>R-234.</summary>
    public bool Grouped(bool section) => Config.GroupAllByExpansion || section;

    /// <summary>Per-section "group by expansion" toggle, locked on while the global setting is on (R-234).</summary>
    public bool GroupToggle(string id, ref bool section)
    {
        var global = Config.GroupAllByExpansion;
        var tooltip = L.T(global ? Text.GroupedEverywhere : Text.GroupByExpansion);
        if (Toolbar.Icon($"##group{id}", Dalamud.Interface.FontAwesomeIcon.LayerGroup, tooltip, Grouped(section), global))
        {
            section = !section;
            return true;
        }

        return false;
    }

    /// <summary>R-233: badge telling how many items the general settings leave out.</summary>
    public static Badge? ExcludedBadge(int excluded)
        => excluded > 0 ? new Badge(Dalamud.Interface.FontAwesomeIcon.EyeSlash, Labels.Grey, L.F(Text.ExcludedCount, excluded)) : null;

    /// <summary>R-240: the current character's wishlist, or null without a character.</summary>
    public HashSet<string>? CurrentWishlist
    {
        get
        {
            var migrating = Config.Wishlist.Count > 0;
            var list = Wishlist.ForCharacter(Config.Wishlists, Config.Wishlist, character());
            if (migrating && list is not null)
            {
                WishlistVersion++;
                Save();
            }

            return list;
        }
    }

    public bool IsWished(string section, uint id) => CurrentWishlist?.Contains(Wishlist.Key(section, id)) == true;

    /// <summary>R-241: an obtained item is never added.</summary>
    public void ToggleWish(string section, uint id, bool obtained)
    {
        if (CurrentWishlist is { } list)
        {
            Wishlist.Toggle(list, section, id, obtained);
            WishlistVersion++;
            Save();
        }
    }

    /// <summary>R-1791.</summary>
    public void ApplyWishes(WishGroup group)
    {
        if (CurrentWishlist is { } list)
        {
            BulkWishes.Apply(list, group);
            WishlistVersion++;
            Save();
        }
    }

    /// <summary>R-440: removes every wish of the current character.</summary>
    public void ClearWishlist()
    {
        if (CurrentWishlist is { Count: > 0 } list)
        {
            Wishlist.Clear(list);
            WishlistVersion++;
            Save();
        }
    }

    /// <summary>R-303: (un)wishes the missing pieces of a set.</summary>
    public void ToggleSetWish(Core.Outfits.SetEntry entry)
    {
        if (CurrentWishlist is { } list)
        {
            PieceWishes.ToggleSet(list, entry);
            WishlistVersion++;
            Save();
        }
    }

    /// <summary>R-304: wished sets become their missing pieces once outfit ownership is known.</summary>
    public void MigrateWishlist(Core.Outfits.CollectionView outfits, bool known)
    {
        if (CurrentWishlist is { Count: > 0 } list && PieceWishes.Migrate(list, outfits, known))
        {
            WishlistVersion++;
            Save();
        }
    }

    /// <summary>R-242: removes obtained items from the current character's wishlist.</summary>
    public void PruneWishlist(Func<string, uint, bool> obtained)
    {
        if (CurrentWishlist is { Count: > 0 } list && Wishlist.Prune(list, obtained).Count > 0)
        {
            WishlistVersion++;
            Save();
        }
    }

    /// <summary>R-200: name from the game's ExVersion sheet, in the client language.</summary>
    public string ExpansionName(int? expansion)
        => expansion is { } e && e >= 0 && e < expansionNames.Count && expansionNames[e].Length > 0
            ? expansionNames[e]
            : L.T(Text.UnknownExpansion);
}
