using System.Numerics;
using Zenith.Core.Collectibles;
using Zenith.Core.Localization;
using Zenith.Core.Notifications;
using Zenith.Core.Overview;
using FFXIVClientStructs.FFXIV.Component.GUI;
using KamiToolKit.Core.Enums;
using KamiToolKit.UI.Nodes;
using KamiToolKit.UI.Nodes.Components;
using KamiToolKit.UI.Nodes.Layout;
using KamiToolKit.UI.Nodes.Parts;

namespace Zenith.Ui.Native;

/// <summary>Spec F239: the families on the left, the tabs of the chosen one on the right with everything that is set tab by tab.</summary>
internal sealed class TabSettings(NativeSources sources)
{
    private const float Gap = 6f;
    private const float RowHeight = 28f;
    private const float Pitch = RowHeight + 4f; // fourteen lines at most
    private const float Side = 24f;
    private const float ButtonStep = Side + 2f;
    private const float ButtonsWidth = (4 * ButtonStep) + Gap;
    private const float LeftWidth = 290f;
    private const float FollowWidth = 80f;
    private const float ModeWidth = 230f;
    private const float SoundWidth = 120f;
    private const float Top = NativeSeparator.CategoryHeight + 22f; // the headings, then the names of the columns

    private readonly List<Entry> families = [];
    private readonly List<Entry> tabs = [];
    private readonly Dictionary<string, ResNode> panes = new(StringComparer.Ordinal);
    private readonly List<(CheckboxNode Box, Func<bool> Read)> boxes = [];
    private string chosen = TabFamilies.Equipment; // kept while the window is closed
    private (int Order, int Search)? shown;

    private UiContext Ui => sources.Ui;

    /// <summary>R-421, R-1571.</summary>
    public static bool Notifies(CollectibleTab tab) => !Sections.IsInformation(tab.Section) && !Duties.Repeats(tab.Kind);

    public void Build(ResNode root, Vector2 size)
    {
        NativeSeparator.Category(root, L.T(Text.TabsMain), Vector2.Zero, LeftWidth);
        foreach (var family in Ui.Families)
        {
            families.Add(FamilyLine(root, family));
        }

        var under = Top + (families.Count * Pitch) + Gap;
        var reset = new TextButtonNode
        {
            Position = new Vector2(0f, under),
            Size = new Vector2(LeftWidth, RowHeight),
            String = L.T(Text.NativeTabOrderReset),
            OnClick = () =>
            {
                Ui.SetFamilyOrder([]);
                Ui.SetTabOrder([]);
            },
        };
        reset.AttachNode(root);
        var help = AddText(root, new Vector2(0f, under + RowHeight + Gap), new Vector2(LeftWidth, 66f), L.T(Text.TabsHelp), Inks.Grey);
        help.AlignmentType = AlignmentType.TopLeft;
        help.TextFlags = TextFlags.WordWrap | TextFlags.MultiLine;

        NativeSeparator.Vertical(root, LeftWidth + (2 * Gap), 0f, size.Y);
        var left = LeftWidth + (4 * Gap);
        var width = size.X - left;
        var titles = Titles();
        foreach (var card in sources.SideContents()) // R-2286
        {
            titles[SideContents.IdOf(card.Id)] = card.Title;
        }

        foreach (var family in TabFamilies.All)
        {
            var pane = new ResNode { Position = new Vector2(left, 0f), Size = new Vector2(width, size.Y), IsVisible = false };
            pane.AttachNode(root);
            panes[family.Id] = pane;
            NativeSeparator.Category(pane, L.T(family.Title), Vector2.Zero, width);
            var followX = width - RowHeight - SoundWidth - ModeWidth - FollowWidth - (3 * Gap);
            AddText(pane, new Vector2(followX, NativeSeparator.CategoryHeight), new Vector2(FollowWidth, 20f), L.T(Text.NativeTracking), Inks.Grey);
            AddText(pane, new Vector2(followX + FollowWidth, NativeSeparator.CategoryHeight), new Vector2(ModeWidth, 20f), L.T(Text.NativeNotifications), Inks.Grey);
            foreach (var section in WithCards(family.Members).Where(titles.ContainsKey))
            {
                tabs.Add(TabLine(pane, family.Id, section, titles[section], width, followX));
            }

            if (family.Id == TabFamilies.Equipment)
            {
                AddGearRules(pane, Top + (tabs.Count(t => t.Family == family.Id) * Pitch) + (2 * Gap), width);
            }
        }

        Choose(chosen);
        shown = null;
        Sync();
    }

    public void Release()
    {
        families.Clear();
        tabs.Clear();
        panes.Clear();
        boxes.Clear();
        shown = null;
    }

    /// <summary>At every update: the places and the eyes follow the settings.</summary>
    public void Sync()
    {
        foreach (var (box, read) in boxes)
        {
            if (box.IsChecked != read())
            {
                box.SetValueSilent(read()); // changed in the settings of the tab
            }
        }

        var now = (Ui.TabOrderVersion, Ui.SearchVersion);
        if (families.Count == 0 || shown == now)
        {
            return;
        }

        shown = now;
        var order = Ui.Families.Select(f => f.Id).ToList();
        foreach (var line in families)
        {
            Place(line, order.IndexOf(line.Id), order, !Ui.Config.HiddenTabs.Contains(line.Id));
        }

        var sections = Order();
        var hidden = Ui.Config.HiddenTabs;
        foreach (var family in tabs.GroupBy(t => t.Family))
        {
            var places = WithCards(sections.Where(s => TabFamilies.Of(s)?.Id == family.Key)).Where(id => family.Any(t => t.Id == id)).ToList();
            foreach (var line in family)
            {
                Place(line, places.IndexOf(line.Id), [.. TabFamilies.Siblings(sections, line.Id)], IsCard(line.Id) ? TabVisibility.ShowsCard(hidden, line.Id) : TabVisibility.Shows(hidden, line.Id));
            }
        }
    }

    /// <param name="siblings">Those it changes places with.</param>
    private void Place(Entry line, int index, List<string> siblings, bool visible)
    {
        const float Dim = 0.45f;
        line.Row.Position = new Vector2(line.Row.Position.X, Top + (index * Pitch));
        line.Label.Alpha = visible ? 1f : Dim;
        var buttons = line.Buttons;
        var hidden = Ui.Config.HiddenTabs.Contains(line.Id);
        var movable = !IsCard(line.Id); // the cards keep their order
        buttons.Up.IsVisible = movable && siblings.IndexOf(line.Id) > 0;
        buttons.Down.IsVisible = movable && siblings.IndexOf(line.Id) < siblings.Count - 1;
        buttons.Holder.Alpha = hidden ? Dim : 1f;
        buttons.Eye.TextTooltip = L.T(hidden ? Text.TabShow : Text.TabHide);
        var skipped = Ui.Config.UnsearchedTabs.Contains(line.Id);
        var searched = line.Choice is null ? Ui.Searches(line.Id) : !skipped; // a family has nothing above it
        buttons.SearchHolder.IsVisible = movable; // the cards are searched with their tab
        buttons.SearchHolder.Alpha = searched ? 1f : Dim;
        buttons.Search.TextTooltip = L.T(skipped ? Text.TabSearch : searched ? Text.TabNoSearch : Text.TabNoSearchAbove);
    }

    private void Choose(string family)
    {
        chosen = family;
        foreach (var line in families)
        {
            line.Choice!.IsSelected = line.Id == family;
        }

        foreach (var (id, pane) in panes)
        {
            pane.IsVisible = id == family;
        }
    }

    private Entry FamilyLine(ResNode root, TabFamily family)
    {
        const float Icon = 24f;
        var row = Row(root, LeftWidth);
        var buttons = AddButtons(row, family.Id, step =>
        {
            var order = Ui.Families.Select(f => f.Id).ToList();
            Ui.SetFamilyOrder(TabOrder.Move(order, order.IndexOf(family.Id), step));
        });
        var choice = new FamilyChoice { Position = new Vector2(ButtonsWidth, 0f), Size = new Vector2(LeftWidth - ButtonsWidth, RowHeight), OnClick = _ => Choose(family.Id) };
        choice.AttachNode(row);
        var icon = new IconImageNode { FitTexture = true, IconId = family.Icon, Position = new Vector2(Gap, 2f), Size = new Vector2(Icon, Icon) };
        icon.AttachNode(choice);
        var label = AddText(choice, new Vector2(Icon + (2 * Gap), 0f), new Vector2(LeftWidth - ButtonsWidth - Icon - (3 * Gap), RowHeight), L.T(family.Title));
        return new Entry(family.Id, family.Id, row, label, buttons, choice);
    }

    /// <summary>R-2286: a card of the side contents has its eye, and its notification when it had a tab (R-1646).</summary>
    private Entry TabLine(ResNode pane, string family, string section, string title, float width, float followX)
    {
        const float Indent = 18f;
        var row = Row(pane, width);
        var card = IsCard(section);
        var buttons = AddButtons(row, section, step => Ui.SetTabOrder(TabFamilies.Move(Order(), section, step)));
        var x = ButtonsWidth + (!card && TabFamilies.IsFirstLevel(section) ? 0f : Indent);
        var label = AddText(row, new Vector2(x, 0f), new Vector2(followX - x - Gap, RowHeight), title);
        if (!card && !Sections.IsInformation(section))
        {
            AddBox(row, new Vector2(followX + Gap, 4f), 20f, Ui.TrackingToggle(section, string.Empty));
        }

        if (section == Sections.Outfit || sources.Tabs.Any(t => t.Section == section && Notifies(t)))
        {
            AddNotification(row, section, followX + FollowWidth);
        }

        return new Entry(family, section, row, label, buttons, null);
    }

    /// <summary>R-2287: under the tabs of the gear.</summary>
    private void AddGearRules(ResNode pane, float y, float width)
    {
        y += NativeSeparator.Category(pane, L.T(Text.TabFilters), new Vector2(0f, y), width);
        foreach (var rule in TrackingRules.OfGear)
        {
            AddBox(pane, new Vector2(0f, y), width, new Toggle(L.T(TrackingRules.Setting(rule)), () => Ui.Applies(rule), on => Ui.SetRule(rule, on)));
            y += 26f;
            if (rule == TrackingRule.White) // R-2320: its place, it holds for every colour
            {
                const float Indent = 24f;
                AddBox(pane, new Vector2(Indent, y), width - Indent, new Toggle(L.T(Text.RuleSparesOutfits), () => Ui.Config.ColoursSpareOutfits, Ui.SetColoursSpareOutfits));
                y += 26f;
            }
        }
    }

    private void AddBox(ResNode parent, Vector2 position, float width, Toggle toggle)
    {
        var box = new CheckboxNode
        {
            Position = position,
            Size = new Vector2(width, 20f),
            String = toggle.Label,
            OnChecked = on =>
            {
                toggle.Write(on);
                Ui.Save();
            },
        };
        box.AttachNode(parent);
        box.SetValueSilent(toggle.Read());
        boxes.Add((box, toggle.Read));
    }

    /// <summary>R-421 to R-423: the mode and the sound.</summary>
    private void AddNotification(ResNode row, string section, float x)
    {
        var modes = NotifyChoices.Modes;
        var sounds = NotifyChoices.Sounds(L.Language);
        NotifySetting Setting() => sources.Notifier?.SettingOf(section) ?? NotifySetting.Off;
        void Save(NotifySetting setting)
        {
            Ui.Config.Notifications[section] = setting;
            Ui.Save();
        }

        var mode = new DropDownNode<int>
        {
            Position = new Vector2(x, 0f),
            Size = new Vector2(ModeWidth, RowHeight),
            MaxListOptions = 10,
            Options = [.. Enumerable.Range(0, modes.Count)],
            GetLabelFunction = m => NotifyChoices.ModeLabel(modes[m].Mode, modes[m].Channel, L.Language),
            OnOptionSelected = m => Save(NotifyChoices.WithMode(Setting(), m)),
        };
        mode.AttachNode(row);
        mode.SetValueSilent(NotifyChoices.IndexOf(Setting()));
        var sound = new DropDownNode<int>
        {
            Position = new Vector2(x + ModeWidth + Gap, 0f),
            Size = new Vector2(SoundWidth, RowHeight),
            MaxListOptions = 10,
            Options = [.. Enumerable.Range(0, sounds.Count)],
            GetLabelFunction = n => sounds[n],
            OnOptionSelected = n => Save(NotifyChoices.WithSound(Setting(), n)),
        };
        sound.AttachNode(row);
        sound.SetValueSilent(Setting().Sound);
        var listen = new CircleButtonNode // R-428
        {
            Position = new Vector2(x + ModeWidth + SoundWidth + (2 * Gap), 0f),
            Size = new Vector2(RowHeight, RowHeight),
            Icon = CircleButtonIcon.Volume,
            TextTooltip = L.T(Text.NativeListen),
            OnClick = () => Services.Notifier.Preview(Setting().Sound),
        };
        listen.AttachNode(row);
    }

    private Buttons AddButtons(ResNode row, string id, Action<int> move)
    {
        var holder = new ResNode { Position = new Vector2(2 * ButtonStep, 0f), Size = new Vector2(Side, Side) }; // dimmed instead of the button, which has its own animations
        holder.AttachNode(row);
        var searchHolder = new ResNode { Position = new Vector2(3 * ButtonStep, 0f), Size = new Vector2(Side, Side) };
        searchHolder.AttachNode(row);
        return new Buttons(
            Button(row, 0f, CircleButtonIcon.UpArrow, Text.NativeMoveUp, () => move(-1)),
            Button(row, ButtonStep, CircleButtonIcon.ArrowDown, Text.NativeMoveDown, () => move(1)),
            Button(holder, 0f, CircleButtonIcon.Eye, Text.TabHide, () => Ui.SetHidden(id, !Ui.Config.HiddenTabs.Contains(id))),
            holder,
            Button(searchHolder, 0f, CircleButtonIcon.MagnifyingGlass, Text.TabNoSearch, () => Ui.SetSearched(id, Ui.Config.UnsearchedTabs.Contains(id))), // R-2322
            searchHolder);
    }

    private static CircleButtonNode Button(ResNode parent, float x, CircleButtonIcon icon, Text tooltip, Action click)
    {
        var button = new CircleButtonNode { Position = new Vector2(x, 2f), Size = new Vector2(Side, Side), Icon = icon, TextTooltip = L.T(tooltip), OnClick = click };
        button.AttachNode(parent);
        return button;
    }

    private static ResNode Row(ResNode parent, float width)
    {
        var row = new ResNode { Size = new Vector2(width, RowHeight) };
        row.AttachNode(parent);
        return row;
    }

    private static TextNode AddText(ResNode parent, Vector2 position, Vector2 size, string text, Vector4? color = null)
    {
        var node = new TextNode { Position = position, Size = size, String = text, TextFlags = TextFlags.Ellipsis, AlignmentType = AlignmentType.Left };
        if (color is { } c)
        {
            node.TextColor = c;
        }

        node.AttachNode(parent);
        return node;
    }

    private Dictionary<string, string> Titles()
    {
        var titles = sources.Tabs.ToDictionary(t => t.Section, t => t.Title, StringComparer.Ordinal);
        titles[Sections.Outfit] = OutfitView.Title;
        return titles;
    }

    private static bool IsCard(string id) => SideContents.All.Any(s => SideContents.IdOf(s.Id) == id);

    /// <summary>R-2286: the cards under their tab, in the place of the tabs they replace.</summary>
    private static IEnumerable<string> WithCards(IEnumerable<string> sections)
        => sections.Where(s => !SideContents.Replaced(s)).SelectMany(s => s == Sections.Of(CollectibleKind.SideContent) ? SideContents.All.Select(c => SideContents.IdOf(c.Id)).Prepend(s) : [s]);

    private IReadOnlyList<string> Order() => Ui.Ordered([Sections.Outfit, .. sources.Tabs.Select(t => t.Section)]);

    private sealed class FamilyChoice : SelectableNode;

    /// <param name="Holder">Around the eye.</param>
    /// <param name="SearchHolder">Around the magnifying glass.</param>
    private sealed record Buttons(CircleButtonNode Up, CircleButtonNode Down, CircleButtonNode Eye, ResNode Holder, CircleButtonNode Search, ResNode SearchHolder);

    private sealed record Entry(string Family, string Id, ResNode Row, TextNode Label, Buttons Buttons, FamilyChoice? Choice);
}
