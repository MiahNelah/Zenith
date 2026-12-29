using Zenith.Core.Overview;

namespace Zenith.Core.Collectibles;

/// <summary>Spec F225: the types that can have a red star, chosen one by one; the tab need not be followed.</summary>
public static class StarTypes
{
    /// <summary>R-2150: the sections an item of the game leads to; <see cref="Sections.Outfit"/> stands for all the equipment.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        Sections.Outfit,
        .. new[]
        {
            CollectibleKind.Mount, CollectibleKind.Minion, CollectibleKind.Barding, CollectibleKind.FashionAccessory, CollectibleKind.Facewear, CollectibleKind.Hairstyle, CollectibleKind.Emote,
            CollectibleKind.Orchestrion, CollectibleKind.TripleTriadCard, CollectibleKind.PortraitFrame,
        }.Select(Sections.Of),
    ];

    /// <summary>The type of a section, null for those without a star.</summary>
    public static string? Of(string? section) => section switch
    {
        nameof(CollectibleKind.Armour) or nameof(CollectibleKind.Weapon) or nameof(CollectibleKind.Tool) => Sections.Outfit,
        nameof(CollectibleKind.PortraitKit) => nameof(CollectibleKind.PortraitFrame),
        nameof(CollectibleKind.FadedRoll) => nameof(CollectibleKind.Orchestrion),
        _ => All.FirstOrDefault(s => s == section),
    };

    public static bool Has(IReadOnlySet<string> chosen, string? section)
    {
        ArgumentNullException.ThrowIfNull(chosen);
        return Of(section) is { } type && chosen.Contains(type);
    }
}
