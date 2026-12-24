namespace CollectionTracker.Core.Localization;

/// <summary>R-1445.</summary>
public static class SheetLanguages
{
    /// <summary>In the order of the buttons.</summary>
    public static IReadOnlyList<(Language Language, string Letter, string Name)> Buttons { get; } =
    [
        (Language.Japanese, "J", "日本語"),
        (Language.English, "E", "English"),
        (Language.German, "D", "Deutsch"),
        (Language.French, "F", "Français"),
    ];
}

/// <summary>Specs F154, F157: the language of the sheets, chosen for a while. Used from one thread; only the reading is elsewhere.</summary>
/// <typeparam name="T">What shows the sheets in a language.</typeparam>
public sealed class SheetLanguage<T>
    where T : class
{
    /// <summary>R-1471.</summary>
    public static readonly TimeSpan Kept = TimeSpan.FromMinutes(5);

    private readonly Language client;
    private readonly T own;
    private readonly Func<Language, Task<T>> load;
    private readonly TimeProvider time;
    private readonly Dictionary<Language, T> known = []; // R-1471
    private (Language Language, Task<T> Task)? reading; // one at a time
    private long since; // back to the client's language

    /// <param name="own">In the client's language.</param>
    public SheetLanguage(Language client, T own, Func<Language, Task<T>> load, TimeProvider? time = null)
    {
        (this.client, this.own, this.load, this.time) = (client, own, load, time ?? TimeProvider.System);
        (Chosen, Current) = (client, own);
    }

    /// <summary>What the buttons tell; the sheets follow once it is read.</summary>
    public Language Chosen { get; private set; }

    public T Current { get; private set; }

    /// <summary>Changes with <see cref="Current"/>.</summary>
    public int Version { get; private set; }

    public bool IsClient => ReferenceEquals(Current, own);

    public void Choose(Language language)
    {
        if (language == Chosen)
        {
            return;
        }

        Chosen = language;
        if (language == client)
        {
            since = time.GetTimestamp();
            Show(own);
        }
        else if (known.TryGetValue(language, out var sheets))
        {
            Show(sheets);
        }
        else
        {
            reading ??= (language, load(language));
        }
    }

    private void Show(T sheets)
    {
        if (!ReferenceEquals(Current, sheets))
        {
            Current = sheets;
            Version++;
        }
    }

    /// <summary>At every update of the game: shows what has been read since, reads what was chosen meanwhile, lets go of what is not used any more.</summary>
    /// <returns>The error of a reading that failed, once.</returns>
    public Exception? Update()
    {
        if (reading is { Task.IsCompleted: true } done)
        {
            reading = null;
            if (done.Task.IsCompletedSuccessfully)
            {
                known[done.Language] = done.Task.Result;
            }
            else if (done.Language == Chosen)
            {
                Chosen = client;
                since = time.GetTimestamp();
                Show(own);
                return done.Task.Exception?.GetBaseException() ?? new OperationCanceledException();
            }
        }

        if (Chosen == client)
        {
            if (known.Count > 0 && time.GetElapsedTime(since) >= Kept)
            {
                known.Clear();
            }
        }
        else if (known.TryGetValue(Chosen, out var sheets))
        {
            Show(sheets);
        }
        else
        {
            reading ??= (Chosen, load(Chosen));
        }

        return null;
    }

    /// <summary>R-1446: no sheet is open any more.</summary>
    public void Reset() => Choose(client);
}
