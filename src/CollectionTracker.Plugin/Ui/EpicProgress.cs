using CollectionTracker.Core.Collectibles;
using CollectionTracker.Core.Overview;
using CollectionTracker.Game;
using CollectionTracker.Services;

namespace CollectionTracker.Ui;

/// <summary>Spec F93.</summary>
internal sealed class EpicProgress(GameDataCatalog catalog, CollectibleTracker tracker, UiContext ui)
{
    private readonly Lazy<List<EpicQuest>> quests = new(() =>
    {
        var patches = EmbeddedSources.LoadQuestPatches();
        return [.. catalog.Quests.Graph.Rows.Values.Where(q => q is { Listed: true, Expansion: not null } && Quests.TypeOf(q) == QuestType.Main)
            .OrderBy(q => q.Level).ThenBy(q => q.Sort).Select(q => new EpicQuest(q.Id, q.Expansion!.Value, patches.Of(q.Id, q.Expansion.Value), q.Level))];
    });

    private (int Tracker, int? Simulated)? version;
    private EpicView? view;
    private (int? Stage, StorySimulation? Story) simulated;

    /// <summary>R-944.</summary>
    public bool Shown => !ui.Config.HideEpic && ui.Follows(Sections.Of(CollectibleKind.Quest));

    /// <summary>R-946: the choices of the simulation.</summary>
    public IReadOnlyList<(int Expansion, string Patch)> Stages => Epic.Stages(quests.Value);

    /// <summary>R-946: null for the real story.</summary>
    public StorySimulation? Simulation
    {
        get
        {
            if (simulated.Stage != ui.SimulatedStory)
            {
                simulated = (ui.SimulatedStory, Epic.Simulate(quests.Value, ui.SimulatedStory));
            }

            return simulated.Story;
        }
    }

    /// <summary>null without character; the same object while nothing changes.</summary>
    public EpicView? Current
    {
        get
        {
            var now = (tracker.Version, ui.SimulatedStory);
            if (version != now)
            {
                version = now;
                view = tracker.UnlockTest(CollectibleKind.Quest) is { } done && tracker.AvailableTest(CollectibleKind.Quest) is { } available
                    ? Epic.Build(quests.Value.Where(q => tracker.QuestPossible(q.Id) && tracker.QuestCounted(q.Id)), Simulation is { } story ? story.Done : done, Simulation is { } at ? at.Available : available) // R-940
                    : null;
            }

            return view;
        }
    }
}
