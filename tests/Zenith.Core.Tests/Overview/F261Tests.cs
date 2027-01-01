using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Overview;

namespace Zenith.Core.Tests.Overview;

/// <summary>Spec F261: what the wishes cost, each currency apart.</summary>
[Trait("Feature", "F261")]
public sealed class F261Tests
{
    private const uint Gil = 1;
    private const uint Seals = 20;
    private const uint Totem = 500;
    private const uint Gear = 900;

    private static readonly HashSet<uint> None = [];

    private static BudgetWish Wish(uint item) => new(item, $"objet {item}", 7);

    private static ShopOffer Offer(params (uint, uint)[] costs) => new(string.Join(" + ", costs.Select(c => $"{c.Item2}x{c.Item1}")), costs, "Marchand", "Zone");

    private static CurrencyKind KindOf(uint c) => c < 100 ? CurrencyKind.Money : c < Gear ? CurrencyKind.Token : CurrencyKind.Gear;

    private static Budget Of(IReadOnlyDictionary<uint, ShopOffer[]> shops, IEnumerable<BudgetWish> wishes, Func<uint, int?>? held = null, Func<ShopOffer, bool?>? open = null, IReadOnlySet<uint>? kept = null, uint company = 0)
        => Budget.Of(wishes, i => shops.GetValueOrDefault(i, []), held ?? (_ => 0), open ?? (_ => true), KindOf, kept ?? None, company);

    private static string Told(Budget budget) => string.Join(' ', budget.Lines.Select(l => $"{l.Currency}:{l.Needed}"));

    [Fact]
    [Trait("Spec", "R-2501")]
    public void Each_currency_is_bought_with_alone()
    {
        var shops = new Dictionary<uint, ShopOffer[]> { [2] = [Offer((Gil, 100)), Offer((Seals, 30))], [3] = [Offer((Gil, 50))], [4] = [Offer((Seals, 5), (Totem, 2))] };
        var budget = Of(shops, [Wish(2), Wish(3), Wish(4)], c => c == Gil ? 120 : 40);
        Assert.Equal("1:150 20:35 500:2", Told(budget));
        Assert.Equal([30L, 0L, 0L], budget.Lines.Select(l => l.Missing!.Value));
        Assert.Equal(["30x20"], budget.Lines[0].Parts.First(p => p.Wish.Item == 2).Others);
    }

    [Fact]
    [Trait("Spec", "R-2501")]
    public void A_wish_counts_once_and_not_when_it_is_kept()
    {
        var shops = new Dictionary<uint, ShopOffer[]> { [2] = [Offer((Gil, 100))], [3] = [Offer((Gil, 50))] };
        Assert.Equal("1:100", Told(Of(shops, [Wish(2), Wish(2), Wish(3)], kept: new HashSet<uint> { 3 })));
    }

    [Fact]
    [Trait("Spec", "R-2503")]
    public void Of_two_prices_in_a_currency_the_open_one_then_the_simplest_then_the_lowest()
    {
        var shops = new Dictionary<uint, ShopOffer[]> { [2] = [Offer((Totem, 3)), Offer((Totem, 9)), Offer((Totem, 7)), Offer((Totem, 1), (Gil, 5))] };
        Assert.Equal(7, Of(shops, [Wish(2)], open: o => o.Costs[0].Count != 3).Lines.Single(l => l.Currency == Totem).Needed);
        var closed = Of(shops, [Wish(2)], open: _ => false).Lines.Single(l => l.Currency == Totem);
        Assert.Equal((3L, false), (closed.Needed, closed.Parts[0].Open)); // counted all the same
    }

    [Fact]
    [Trait("Spec", "R-2503")]
    public void Only_the_grand_company_of_the_character()
    {
        ShopOffer Of2(uint company) => Offer((19 + company, 10)) with { Company = (company, 1) };
        var shops = new Dictionary<uint, ShopOffer[]> { [2] = [Of2(1), Of2(2), Of2(3)] };
        Assert.Equal("21:10", Told(Of(shops, [Wish(2)], company: 2)));
        Assert.Equal("20:10 21:10 22:10", Told(Of(shops, [Wish(2)])));
    }

    [Fact]
    [Trait("Spec", "R-2503")]
    [Trait("Category", "Adversarial")]
    public void A_price_that_is_not_fully_known_is_no_price()
    {
        var shops = new Dictionary<uint, ShopOffer[]> { [2] = [Offer((0, 4))], [3] = [Offer((Gil, 0))], [4] = [Offer()], [5] = [Offer((Gil, 9)) with { Seller = null }], [6] = [Offer((Gil, 1)) with { Seller = null }, Offer((Gil, 8))] };
        var budget = Of(shops, [Wish(0), Wish(0), Wish(2), Wish(3), Wish(4), Wish(5), Wish(6)]);
        Assert.Equal("1:17", Told(budget));
        Assert.Equal(5, budget.Unpriced.Count); // those without item are all kept
        Assert.Null(Of(shops, [Wish(5)], _ => null).Lines[0].Missing);
    }

    [Fact]
    [Trait("Spec", "R-2501")]
    [Trait("Category", "Adversarial")]
    public void A_total_goes_beyond_an_int()
        => Assert.Equal(6_000_000_000L, Of(new Dictionary<uint, ShopOffer[]> { [2] = [Offer((Gil, 3_000_000_000))], [3] = [Offer((Gil, 3_000_000_000))] }, [Wish(2), Wish(3)]).Lines[0].Needed);

    [Fact]
    [Trait("Spec", "R-2504")]
    [Trait("Spec", "R-2508")]
    public void A_currency_shows_its_wishes_when_it_is_opened()
    {
        var shops = new Dictionary<uint, ShopOffer[]> { [2] = [Offer((Gil, 1500))], [3] = [Offer((Totem, 2))], [4] = [Offer((Gear, 1))] };
        var budget = Of(shops, [Wish(2), Wish(3), Wish(4), Wish(0)], open: o => o.Costs[0].Currency != Gil);
        IReadOnlyList<ItemRow> Rows(params string[] opened) => budget.Rows(opened.ToHashSet(), c => ($"devise {c}", 1), Language.French);
        var closed = Rows();
        Assert.Equal(["Devises", "Objets d'échange", "Équipement à échanger", "+ Sans prix en boutique (1)"], closed.Where(r => r.IsHeader).Select(r => r.Name));
        var gil = closed.First(r => r.FoldKey == "1");
        Assert.Equal(("+ devise 1 (1)", "Bloqués : 1", RowStatus.Available), (gil.Name, gil.StatusText, gil.Status));
        Assert.Equal(["1 500", "0", "1 500", ""], gil.Cells);
        Assert.Equal(["Nécessaire", "Possédé", "Manquant", "Marchand"], Budget.Columns.Select(c => c.Title(Language.French)));
        Assert.Equal(Enumerable.Range(0, gil.Cells.Count), Budget.Columns.Select(c => c.Cell));
        var opened = Rows("1", Budget.UnpricedKey);
        Assert.Equal(closed.Count + 2, opened.Count);
        var part = opened[opened.Index().First(r => r.Item.FoldKey == "1").Index + 1];
        Assert.Equal(("objet 2", "Bloqué", RowStatus.Missing), (part.Name, part.StatusText, part.Status));
        Assert.Equal(["1 500", "", "", "Marchand (Zone)"], part.Cells);
        Assert.Contains("condition non remplie", part.Tooltip, StringComparison.Ordinal);
        Assert.Equal([2u, 0u], opened.Select(budget.WishOf).OfType<BudgetWish>().Select(w => w.Item)); // neither the currencies nor the titles
        Assert.Equal("1", GroupFolds.Key(gil));
        Assert.Equal([0, 1, 2, 0, 1, 0, 1, 0, 1], opened.Select(r => r.Depth)); // R-2509
        Assert.NotEqual(part, part with { Depth = 1 });
    }

    [Theory]
    [InlineData(100, true, true, true)]
    [InlineData(99, true, true, false)]
    [InlineData(100, false, false, false)]
    [InlineData(100, true, false, false)] // one of them waits
    [InlineData(100, true, null, true)]
    [Trait("Spec", "R-2502")]
    public void A_currency_is_green_only_when_all_can_be_bought(int held, bool? first, bool? second, bool green)
    {
        var shops = new Dictionary<uint, ShopOffer[]> { [2] = [Offer((Gil, 60))], [3] = [Offer((Gil, 40))] };
        var budget = Of(shops, [Wish(2), Wish(3)], _ => held, o => o.Costs[0].Count == 60 ? first : second);
        Assert.Equal(100, budget.Lines[0].Needed); // counted all the same
        Assert.Equal(green, budget.Rows(new HashSet<string>(), _ => ("", 0), Language.French).Single(r => r.FoldKey == "1").Status == RowStatus.Owned);
    }

    [Fact]
    [Trait("Spec", "R-2504")]
    public void Nothing_to_count_has_no_line()
        => Assert.Empty(Of(new Dictionary<uint, ShopOffer[]>(), []).Rows(new HashSet<string>(), _ => ("", 0), Language.French));
}
