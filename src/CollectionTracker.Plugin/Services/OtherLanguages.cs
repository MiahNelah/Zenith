using CollectionTracker.Core.Localization;
using CollectionTracker.Ui.Native;

namespace CollectionTracker.Services;

/// <summary>Spec F159: the names and the sheets of the other languages, only while the setting asks for them. Used from the game's thread.</summary>
/// <param name="read">The table of the names; not on the game's thread.</param>
/// <param name="tell">The sheets in a language; nor is this.</param>
internal sealed class OtherLanguages(Func<bool> wanted, SearchNames search, Func<CancellationToken, NameTable> read, Func<Language, NameTable, CancellationToken, NativeSources> tell) : IDisposable
{
    private CancellationTokenSource? session;
    private Task<NameTable>? names;

    public SheetLanguage<NativeSources> In(Language client, NativeSources own) => Sheets = new SheetLanguage<NativeSources>(client, own, Load, false);

    private SheetLanguage<NativeSources>? Sheets { get; set; }

    private Task<NativeSources> Load(Language language)
    {
        var (table, token) = (names!, session!.Token);
        return Task.Run(async () => tell(language, await table.ConfigureAwait(false), token), token);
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
            Stop();
            if (wanted())
            {
                session = new CancellationTokenSource();
                var token = session.Token;
                names = Task.Run(() => read(token), token);
                search.Read(names, token);
                Sheets.Prepare();
            }
        }

        Sheets.Update();
    }

    private void Stop()
    {
        session?.Cancel();
        session?.Dispose();
        (session, names) = (null, null);
        search.Clear();
        Sheets?.Disable();
    }

    public void Dispose() => Stop();
}
