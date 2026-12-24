using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Localization;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Collectibles;

[Trait("Feature", "F121")]
public sealed class SpotMapTests
{
    private const string Spawns = "BNpcBaseId,BNpcNameId,TerritoryTypeId,Position,Subtype\n";

    private static QuestPlace At(uint map, float x, float z) => new(null, $"Zone {map}", x, 0, z, map + 100, map);

    private static IReadOnlyList<SpotZone> Zones(params MapSpot[] spots) => SpotMap.Zones(SpotMap.Rows("t", spots, Language.French));

    private static Supplement Of(string spawns) => Supplement.FromCsv("ItemId,SourceItemId,ItemSupplementSource\n", "BNpcNameId,ItemId\n", Spawns + spawns, "FateId,ItemId\n", "ItemId\n", "ItemId\n");

    [Fact]
    [Trait("Spec", "R-1230")]
    public void A_mark_says_its_name_and_its_place()
    {
        var mark = Zones(new MapSpot(At(1, 0, 0), " Loup ", SpotMap.Monster)).Single().Spots.Single();
        Assert.Equal((SpotMap.Monster, "Loup\nX : 21,5   Y : 21,5"), (mark.Icon, SpotMap.Describe(mark, Language.French)));
    }

    [Fact]
    [Trait("Spec", "R-1230")]
    [Trait("Category", "Adversarial")]
    public void Without_a_place_there_is_no_mark()
    {
        Assert.Empty(Zones(new MapSpot(null, "a"), new MapSpot(At(0, 1, 1), "b")));
        Assert.False(InfoPages.Useful(SpotMap.Rows("t", [new MapSpot(null, "a")], Language.French)));
    }

    [Fact]
    [Trait("Spec", "R-1233")]
    [Trait("Category", "Adversarial")]
    public void What_is_at_the_same_place_shares_a_mark_but_not_with_another_icon()
    {
        var marks = Zones(new MapSpot(At(1, 5, 5), "a", 1), new MapSpot(At(1, 5, 5), "b", 1), new MapSpot(At(1, 5, 5), "a", 1), new MapSpot(At(1, 5, 5), "c", 2)).Single().Spots;
        Assert.Equal([["a", "b"], ["c"]], marks.Select(m => m.Names));
    }

    [Property]
    [Trait("Spec", "R-1233")]
    [Trait("Category", "Adversarial")]
    public bool Never_more_marks_than_the_map_holds_and_each_on_a_real_spot(short[] xs, byte icons)
    {
        var spots = xs.SelectMany((x, i) => Enumerable.Range(0, 5).Select(k => new MapSpot(At(1, x / 40f, (i * 37 % 900) + k), $"n{i}", (uint)(i % (icons + 1))))).ToArray();
        var zones = Zones(spots);
        return spots.Length == 0 ? zones.Count == 0 : zones.Single().Spots is { Count: > 0 and <= SpotMap.Most } marks && marks.All(m => spots.Any(s => s.Place == m.Place && s.Icon == m.Icon));
    }

    [Fact]
    [Trait("Spec", "R-1233")]
    [Trait("Category", "Adversarial")]
    public void A_long_list_of_names_is_cut()
    {
        var mark = Zones([.. Enumerable.Range(0, 20).Select(i => new MapSpot(At(1, 0, 0), $"n{i}", 1))]).Single().Spots.Single();
        Assert.Equal(20, mark.Names.Count);
        Assert.Equal("… (+12)", SpotMap.Describe(mark, Language.English).Split('\n')[8]);
    }

    [Fact]
    [Trait("Spec", "R-1232")]
    public void The_spawns_of_a_monster_are_kept_and_read_again()
    {
        var made = Of("1,7,140,5;5;0,0\n1,7,140,20;20;0,0\n1,7,140,5.1;5;0,0\n1,8,140,3;3;0,0\n");
        Assert.Equal(2, made.Spawns[(7, 140)].Count);
        Assert.Equal((made.Monsters[7][0].X, made.Monsters[7][0].Y), made.Spawns[(7, 140)][0]);
        Assert.DoesNotContain((8u, 140u), made.Spawns.Keys);
        var read = Supplement.Parse(made.Serialize());
        Assert.Equal(made.Spawns[(7, 140)], read.Spawns[(7, 140)]);
        Assert.Equal(made.Serialize(), read.Serialize());
    }

    [Property(MaxTest = 40)]
    [Trait("Spec", "R-1232")]
    [Trait("Category", "Adversarial")]
    public bool The_spawns_are_few_and_real(ushort[] at)
    {
        var points = at.Select(a => ((a % 400) / 10.0, (a / 160 % 400) / 10.0)).ToList();
        var made = Of(string.Concat(points.Select(p => FormattableString.Invariant($"1,7,140,{p.Item1};{p.Item2};0,0\n"))));
        return made.Spawns.Values.All(s => s.Count is > 1 and <= 24 && s.All(points.Contains));
    }

    [Theory]
    [Trait("Spec", "R-1232")]
    [Trait("Category", "Adversarial")]
    [InlineData("[140,1,2,3]")]
    [InlineData("[140,1,2]")]
    public void Half_a_point_is_left_out(string place)
        => Assert.Empty(Supplement.Parse("{\"version\":1,\"containers\":{},\"garden\":{},\"drops\":{},\"monsters\":{\"7\":[" + place + "]},\"fates\":{},\"store\":[],\"retired\":[]}").Spawns);

    [Fact]
    [Trait("Spec", "R-1232")]
    [Trait("Category", "Adversarial")]
    public void Monsters_of_the_same_name_share_their_spots()
    {
        var made = Monsters.Build([new MonsterRow(1, "Loup") { Zones = [new MonsterZone("A", Place: At(1, 0, 0))] }, new MonsterRow(2, "loup") { Zones = [new MonsterZone("A", Place: At(1, 9, 9)), new MonsterZone("A")] }]);
        Assert.Equal(2, made.Details[1].Zones.Single().Places.Count);
        Assert.Empty(new MonsterZone("B").Places);
    }
}
