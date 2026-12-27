using Zenith.Core.Localization;
using Zenith.Ui.Native;

namespace Zenith.Services;

/// <summary>Specs F161, F163: the names and the sheets of the other languages, once asked for. Used from the game's thread.</summary>
internal sealed class OtherLanguages : IDisposable
{
    private readonly CancellationTokenSource closing = new();
    private readonly CancellationToken token; // still there once closed
    private readonly SearchNames search;
    private readonly MemoryCleanup cleanup;
    private readonly NamesOnDemand<NameTable> names;
    private readonly Dictionary<Language, Task<NameTable>> tables = []; // those that the sheets use, F162
    private Task<NameTable>? searched;
    private Task? searching;
    private (int Kept, bool Searched) counted;
    private bool held;
    private bool busy;

    /// <param name="read">The table of the names in some languages; not on the game's thread.</param>
    /// <param name="tell">The sheets in a language, while its names are read; nor is this.</param>
    public OtherLanguages(
        Language client, NativeSources own, SearchNames search, Func<IReadOnlyCollection<Language>, CancellationToken, NameTable> read,
        Func<Language, Task<NameTable>, CancellationToken, NativeSources> tell, MemoryCleanup cleanup)
    {
        (this.search, this.cleanup, token) = (search, cleanup, closing.Token);
        names = new NamesOnDemand<NameTable>(languages => Task.Run(() => read(languages, token), token));
        Sheets = new SheetLanguage<NativeSources>(client, own, language =>
        {
            var table = tables[language] = names.For(client, language);
            return Task.Run(() => tell(language, table, token), token);
        });
        Most = Use;
    }

    public SheetLanguage<NativeSources> Sheets { get; }

    /// <summary>R-1520.</summary>
    public LanguageUse Use
    {
        get
        {
            static NameTable? Read(Task<NameTable>? table) => table is { IsCompletedSuccessfully: true } ? table.Result : null;
            var all = Read(searched);
            return new LanguageUse([.. Sheets.Kept.Order().Select(l => (l, LanguageUse.Of(Read(tables.GetValueOrDefault(l)), all)))], Sheets.Reading, all?.Size ?? 0);
        }
    }

    /// <summary>R-1520: when they took the most.</summary>
    public LanguageUse Most { get; private set; }

    /// <summary>Also without any window.</summary>
    public void Update()
    {
        if (search.TakeAsked()) // R-1512
        {
            searched = names.For(Enum.GetValues<Language>());
            searching = search.Read(searched, token);
        }

        Sheets.Update();
        var now = (Sheets.Kept.Count, searched is { IsCompletedSuccessfully: true });
        if (now != counted)
        {
            counted = now;
            Most = LanguageUse.Most(Most, Use with { Reading = null });
        }

        LetGo();
    }

    /// <summary>R-1515, R-1516.</summary>
    private void LetGo()
    {
        var (hadSome, wasBusy) = (held, busy);
        (held, busy) = (Sheets.Holds, Sheets.Reading is not null || searching is { IsCompleted: false });
        if (hadSome && !held)
        {
            tables.Clear();
            if (searching is null) // else the search has them
            {
                names.Release();
            }

            cleanup.Ask("the last sheet was closed");
        }
        else if (wasBusy && !busy)
        {
            cleanup.Ask("names were read");
        }
    }

    public void Dispose()
    {
        cleanup.Dispose();
        closing.Cancel();
        closing.Dispose();
    }
}
