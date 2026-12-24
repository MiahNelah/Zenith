using CollectionTracker.Core.Sources;

namespace CollectionTracker.Core.Localization;

/// <summary>Spec R-183: display names of FFXIV Collect source categories.</summary>
public static class CategoryLabels
{
    private static readonly Dictionary<string, string> French = new(SourceCategories.Comparer)
    {
        ["Premium"] = "Boutique en ligne",
        ["NPC"] = "PNJ",
    };

    private static readonly Dictionary<string, string> German = new(SourceCategories.Comparer)
    {
        ["Premium"] = "Mogry-Station",
    };

    private static readonly Dictionary<string, string> Japanese = new(SourceCategories.Comparer)
    {
        ["Achievement"] = "アチーブメント",
        ["Allied Society"] = "友好部族",
        ["Beastmaster"] = "魔獣使い",
        ["Blue Mage"] = "青魔道士",
        ["Bozja"] = "ボズヤ",
        ["Chaotic Raid"] = "滅アライアンスレイド",
        ["Cosmic Exploration"] = "コスモエクスプローラー",
        ["Crafting"] = "製作",
        ["Deep Dungeon"] = "ディープダンジョン",
        ["Dungeon"] = "ダンジョン",
        ["Eureka"] = "エウレカ",
        ["Event"] = "シーズナルイベント",
        ["FATE"] = "F.A.T.E.",
        ["Gathering"] = "採集",
        ["Gold Saucer"] = "ゴールドソーサー",
        ["Hunts"] = "モブハント",
        ["Island Sanctuary"] = "無人島開拓",
        ["NPC"] = "NPC",
        ["Occult Crescent"] = "蜃気楼の島",
        ["Other"] = "その他",
        ["Premium"] = "モグステーション",
        ["Purchase"] = "購入",
        ["PvP"] = "PvP",
        ["Quest"] = "クエスト",
        ["Raid"] = "レイド",
        ["Skybuilders"] = "蒼天街復興",
        ["Treasure Hunt"] = "トレジャーハント",
        ["Trial"] = "討伐・討滅戦",
        ["V&C Dungeon"] = "ヴァリアントダンジョン",
        ["Venture"] = "リテイナーベンチャー",
        ["Voyages"] = "探索",
        ["Wondrous Tails"] = "ワンダラーパレット",
        ["Mog Station"] = "モグステーション",
        ["Crystalline Conflict"] = "クリスタルコンフリクト",
    };

    private static readonly Dictionary<string, string> None = new(SourceCategories.Comparer);

    public static IReadOnlyDictionary<string, string> Reviewed(Language language) => language switch
    {
        Language.French => French,
        Language.German => German,
        Language.Japanese => Japanese,
        _ => None,
    };

    public static string Name(Language language, string? category, IReadOnlyDictionary<string, string>? generated)
    {
        var key = category?.Trim() ?? string.Empty;
        if (key.Length == 0 || SourceCategories.Comparer.Equals(key, SourceCategories.Unknown))
        {
            return Loc.Get(language, Text.CategoryUnknown);
        }

        if (Reviewed(language).TryGetValue(key, out var reviewed))
        {
            return reviewed;
        }

        if (language != Language.English && generated is not null
            && (generated.TryGetValue(key, out var name) || TryGetIgnoreCase(generated, key, out name))
            && !string.IsNullOrWhiteSpace(name))
        {
            return name.Trim();
        }

        return key;
    }

    private static bool TryGetIgnoreCase(IReadOnlyDictionary<string, string> names, string key, out string name)
    {
        foreach (var (k, v) in names)
        {
            if (SourceCategories.Comparer.Equals(k, key))
            {
                name = v;
                return true;
            }
        }

        name = string.Empty;
        return false;
    }
}
