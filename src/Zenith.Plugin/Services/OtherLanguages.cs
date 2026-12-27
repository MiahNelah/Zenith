using Zenith.Core.Localization;
using Zenith.Ui.Native;

namespace Zenith.Services;

/// <summary>Specs F159, F161: the names and the sheets of the other languages, once asked for, while the setting allows them. Used from the game's thread.</summary>
/// <param name="read">The table of the names in some languages; not on the game's thread.</param>
/// <param name="tell">The sheets in a language, while its names are read; nor is this.</param>
internal sealed class OtherLanguages(
    Func<bool> wanted, SearchNames search, Func<IReadOnlyCollection<Language>, CancellationToken, NameTable> read, Func<Language, Task<NameTable>, CancellationToken, NativeSources> tell, MemoryCleanup cleanup) : IDisposable
{
    private CancellationTokenSource? session;
    private NamesOnDemand<NameTable>? names;
    private Language client;
    private Task? searching;
    private bool held;
    private bool busy;

    public SheetLanguage<NativeSources> In(Language client, NativeSources own)
    {
        this.client = client;
        return Sheets = new SheetLanguage<NativeSources>(client, own, Load, false);
    }

    private SheetLanguage<NativeSources>? Sheets { get; set; }

    private Task<NativeSources> Load(Language language)
    {
        var (table, token) = (names!.For(client, language), session!.Token);
        return Task.Run(() => tell(language, table, token), token);
    }

    /// <summary>R-1492: follows the setting, also without any window.</summary>
    public void Update()
    {
        if (Sheets is null)
        {
            return;
        }

        if (wanted() != Sheets.Enabled)
        {
            var used = Sheets.Holds || searching is not null;
            Stop();
            if (used)
            {
                cleanup.Ask("the other languages were turned off");
            }

            if (wanted())
            {
                session = new CancellationTokenSource();
                var token = session.Token;
                names = new NamesOnDemand<NameTable>(languages => Task.Run(() => read(languages, token), token));
                Sheets.Enable();
            }
        }

        if (names is not null && search.TakeAsked()) // R-1512
        {
            searching = search.Read(names.For(Enum.GetValues<Language>()), session!.Token);
        }

        Sheets.Update();
        LetGo(Sheets);
    }

    /// <summary>R-1515, R-1516.</summary>
    private void LetGo(SheetLanguage<NativeSources> sheets)
    {
        var (hadSome, wasBusy) = (held, busy);
        (held, busy) = (sheets.Holds, sheets.IsReading || searching is { IsCompleted: false });
        if (hadSome && !held)
        {
            if (searching is null) // else the search has them
            {
                names?.Release();
            }

            cleanup.Ask("the last sheet was closed");
        }
        else if (wasBusy && !busy)
        {
            cleanup.Ask("names were read");
        }
    }

    private void Stop()
    {
        session?.Cancel();
        session?.Dispose();
        (session, names, searching, held, busy) = (null, null, null, false, false);
        search.Clear();
        Sheets?.Disable();
    }

    public void Dispose()
    {
        cleanup.Dispose();
        Stop();
    }
}
