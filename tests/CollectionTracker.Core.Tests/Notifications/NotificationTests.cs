using CollectionTracker.Core.Localization;
using CollectionTracker.Core.Notifications;
using FsCheck.Xunit;

namespace CollectionTracker.Core.Tests.Notifications;

[Trait("Feature", "F40")]
public sealed class NotificationTests
{
    [Fact]
    [Trait("Spec", "R-422")]
    public void Modes_are_none_every_channel_toast_and_dalamud()
    {
        Assert.Equal(3 + Enum.GetValues<ChatChannel>().Length, NotifyChoices.Modes.Count); // R-430: the item card (R-429) is not offered
        Assert.Equal(NotifyMode.None, NotifyChoices.Modes[0].Mode);
        Assert.Equal(NotifyMode.Dalamud, NotifyChoices.Modes[^1].Mode);
    }

    [Fact]
    [Trait("Spec", "R-422")]
    public void Off_is_the_default()
        => Assert.Equal(0, NotifyChoices.IndexOf(NotifySetting.Off));

    [Fact]
    [Trait("Spec", "R-422")]
    public void Choosing_a_mode_keeps_the_sound()
    {
        var setting = new NotifySetting(Sound: 4);
        var chosen = NotifyChoices.WithMode(setting, NotifyChoices.Modes.Count - 2); // R-430: the banner is just before Dalamud again
        Assert.Equal(new NotifySetting(NotifyMode.Toast, ChatChannel.SystemMessage, 4), chosen);
    }

    [Fact]
    [Trait("Spec", "R-422")]
    public void Chat_labels_name_the_channel()
    {
        Assert.Equal("Chat : linkshell 3", NotifyChoices.ModeLabel(NotifyMode.Chat, ChatChannel.Linkshell3, Language.French));
        Assert.Equal("Chat : linkshell inter-mondes 8", NotifyChoices.ModeLabel(NotifyMode.Chat, ChatChannel.CrossLinkshell8, Language.French));
        Assert.Equal("Aucune", NotifyChoices.ModeLabel(NotifyMode.None, ChatChannel.Echo, Language.French));
    }

    [Fact]
    [Trait("Spec", "R-423")]
    public void Sounds_are_none_then_sixteen()
    {
        var sounds = NotifyChoices.Sounds(Language.French);
        Assert.Equal(17, sounds.Count);
        Assert.Equal("Aucun", sounds[0]);
        Assert.Equal("Son 16", sounds[16]);
        Assert.Equal(16, NotifyChoices.WithSound(NotifySetting.Off, 16).Sound);
    }

    [Fact]
    [Trait("Spec", "R-424")]
    public void Unlocked_text_names_tab_and_item()
        => Assert.Equal("Nouveau — Mascottes : Chocobo bébé", NotifyChoices.Unlocked("Mascottes", "Chocobo bébé", Language.French));

    [Fact]
    [Trait("Spec", "R-426")]
    public void The_old_outfit_option_becomes_a_system_message()
    {
        Assert.Equal(new NotifySetting(NotifyMode.Chat), NotifyChoices.Resolve(null, "Outfit", true, "Outfit"));
        Assert.Equal(NotifySetting.Off, NotifyChoices.Resolve(null, "Mount", true, "Outfit"));
        Assert.Equal(NotifySetting.Off, NotifyChoices.Resolve(null, "Outfit", false, "Outfit"));
    }

    [Fact]
    [Trait("Spec", "R-424")]
    public void New_items_are_reported_after_the_first_observation()
    {
        var watcher = new UnlockWatcher();
        Assert.Empty(watcher.Observe(1, true, new HashSet<uint> { 1, 2 }));
        Assert.Equal([3u, 5u], watcher.Observe(1, true, new HashSet<uint> { 1, 2, 5, 3 }));
        Assert.Empty(watcher.Observe(1, true, new HashSet<uint> { 1, 2, 5, 3 }));
    }

    [Fact]
    [Trait("Spec", "R-420")]
    public void The_saved_start_page_is_used_when_it_exists()
    {
        Assert.Equal("Mount", StartPages.Resolve("Mount", ["Recap", "Mount"], "Recap"));
        Assert.Equal("Recap", StartPages.Resolve(null, ["Recap", "Mount"], "Recap"));
    }

    [Property]
    [Trait("Spec", "R-422")]
    public bool Every_entry_round_trips(byte pick, byte sound)
    {
        var index = pick % NotifyChoices.Modes.Count;
        var setting = NotifyChoices.WithMode(new NotifySetting(Sound: (byte)(sound % 17)), index);
        return NotifyChoices.IndexOf(setting) == index && setting.Sound == sound % 17;
    }
}

[Trait("Feature", "F40")]
[Trait("Category", "Adversarial")]
public sealed class NotificationAdversarialTests
{
    [Fact]
    [Trait("Spec", "R-424")]
    public void Unknown_state_reports_nothing_and_keeps_the_reference()
    {
        var watcher = new UnlockWatcher();
        watcher.Observe(1, true, new HashSet<uint> { 1 });
        Assert.Empty(watcher.Observe(1, false, new HashSet<uint>()));
        Assert.Equal([2u], watcher.Observe(1, true, new HashSet<uint> { 1, 2 }));
    }

    [Fact]
    [Trait("Spec", "R-424")]
    public void Another_character_starts_a_new_reference()
    {
        var watcher = new UnlockWatcher();
        watcher.Observe(1, true, new HashSet<uint> { 1 });
        Assert.Empty(watcher.Observe(2, true, new HashSet<uint> { 1, 2, 3 }));
        Assert.Equal([4u], watcher.Observe(2, true, new HashSet<uint> { 1, 2, 3, 4 }));
    }

    [Fact]
    [Trait("Spec", "R-424")]
    public void No_character_reports_nothing()
    {
        var watcher = new UnlockWatcher();
        Assert.Empty(watcher.Observe(0, true, new HashSet<uint> { 1 }));
        Assert.Empty(watcher.Observe(0, true, new HashSet<uint> { 1, 2 }));
    }

    [Fact]
    [Trait("Spec", "R-424")]
    public void Losing_an_item_is_not_reported_and_regaining_it_is()
    {
        var watcher = new UnlockWatcher();
        watcher.Observe(1, true, new HashSet<uint> { 1, 2 });
        Assert.Empty(watcher.Observe(1, true, new HashSet<uint> { 1 }));
        Assert.Equal([2u], watcher.Observe(1, true, new HashSet<uint> { 1, 2 }));
    }

    [Fact]
    [Trait("Spec", "R-424")]
    public void The_caller_changing_its_set_does_not_change_the_reference()
    {
        var watcher = new UnlockWatcher();
        var owned = new HashSet<uint> { 1 };
        watcher.Observe(1, true, owned);
        owned.Add(2);
        Assert.Equal([2u], watcher.Observe(1, true, owned));
    }

    [Fact]
    [Trait("Spec", "R-426")]
    public void A_saved_setting_wins_over_the_old_option()
        => Assert.Equal(new NotifySetting(NotifyMode.Toast), NotifyChoices.Resolve(
            new Dictionary<string, NotifySetting> { ["Outfit"] = new(NotifyMode.Toast) }, "Outfit", true, "Outfit"));

    [Fact]
    [Trait("Spec", "R-420")]
    public void A_removed_start_page_falls_back()
    {
        Assert.Equal("Recap", StartPages.Resolve("Gone", ["Recap", "Mount"], "Recap"));
        Assert.Equal("Recap", StartPages.Resolve("", ["Recap"], "Recap"));
    }

    [Fact]
    [Trait("Spec", "R-422")]
    public void Out_of_range_choices_are_clamped()
    {
        Assert.Equal(NotifySetting.Off, NotifyChoices.WithMode(NotifySetting.Off, -3));
        Assert.Equal(NotifyMode.Dalamud, NotifyChoices.WithMode(NotifySetting.Off, 999).Mode);
        Assert.Equal(0, NotifyChoices.WithSound(NotifySetting.Off, -1).Sound);
        Assert.Equal(16, NotifyChoices.WithSound(NotifySetting.Off, 99).Sound);
    }

    [Fact]
    [Trait("Spec", "R-422")]
    public void A_corrupt_saved_value_maps_to_an_entry()
    {
        Assert.Equal(0, NotifyChoices.IndexOf(new NotifySetting((NotifyMode)42)));
        Assert.Equal(0, NotifyChoices.IndexOf(new NotifySetting(NotifyMode.Chat, (ChatChannel)200)));
    }

    [Fact]
    [Trait("Spec", "R-422")]
    public void Every_label_exists_in_every_language()
    {
        foreach (var language in Enum.GetValues<Language>())
        {
            var labels = NotifyChoices.Modes.Select(m => NotifyChoices.ModeLabel(m.Mode, m.Channel, language)).ToList();
            Assert.All(labels, l => Assert.False(string.IsNullOrWhiteSpace(l)));
            Assert.Equal(labels.Count, labels.Distinct().Count());
            Assert.Equal(17, NotifyChoices.Sounds(language).Distinct().Count());
        }
    }
}

[Trait("Feature", "F40")]
public sealed class NotificationCardTests
{
    [Fact]
    [Trait("Spec", "R-430")]
    public void The_card_is_not_offered_for_now()
    {
        Assert.False(NotifyChoices.CardEnabled);
        Assert.DoesNotContain(NotifyChoices.Modes, m => m.Mode == NotifyMode.Card);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-429")]
    public void Saved_numbers_do_not_change()
    {
        Assert.Equal(2, (int)NotifyMode.Toast);
        Assert.Equal(3, (int)NotifyMode.Dalamud);
        Assert.Equal(4, (int)NotifyMode.Card);
    }

    [Fact]
    [Trait("Category", "Adversarial")]
    [Trait("Spec", "R-430")]
    public void A_saved_card_counts_as_none()
    {
        var saved = new Dictionary<string, NotifySetting> { ["Mount"] = new(NotifyMode.Card, Sound: 3) };
        Assert.Equal(NotifyMode.None, NotifyChoices.Resolve(saved, "Mount", false, "Outfit").Mode);
        Assert.Equal(0, NotifyChoices.IndexOf(new NotifySetting(NotifyMode.Card)));
    }

    [Fact]
    [Trait("Spec", "R-429")]
    public void Banner_and_card_have_their_own_labels()
    {
        Assert.Equal("Bandeau à l'écran", NotifyChoices.ModeLabel(NotifyMode.Toast, ChatChannel.SystemMessage, Language.French));
        Assert.Equal("Vignette d'objet à l'écran (comme les atmas)", NotifyChoices.ModeLabel(NotifyMode.Card, ChatChannel.SystemMessage, Language.French));
    }
}
