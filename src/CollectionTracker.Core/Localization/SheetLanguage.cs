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

/// <summary>Spec F154: the language of the sheets, chosen for a while. Used from one thread; only the reading is elsewhere.</summary>
/// <typeparam name="T">What shows the sheets in a language.</typeparam>
public sealed class SheetLanguage<T>
    where T : class
{
    private readonly Language client;
    private readonly T own;
    private readonly Func<Language, Task<T>> load;

    /// <param name="own">In the client's language.</param>
    public SheetLanguage(Language client, T own, Func<Language, Task<T>> load)
    {
        (this.client, this.own, this.load) = (client, own, load);
        (Chosen, Current) = (client, own);
    }

    /// <summary>What the buttons tell; the sheets follow once it is read.</summary>
    public Language Chosen { get; private set; }

    public T Current { get; private set; }

    /// <summary>Changes with <see cref="Current"/>.</summary>
    public int Version { get; private set; }

    public bool IsClient => ReferenceEquals(Current, own);

    private (Language Language, Task<T> Task)? reading;
    private (Language Language, T Sheets)? kept; // R-1447: one other language at most

    public void Choose(Language language)
    {
        if (language == Chosen)
        {
            return;
        }

        Chosen = language;
        reading = null; // the former choice does not count any more
        if (language == client)
        {
            Show(own);
        }
        else if (kept is { } known && known.Language == language)
        {
            Show(known.Sheets);
        }
        else
        {
            reading = (language, load(language));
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

    /// <summary>At every update of a window: shows what has been read since.</summary>
    /// <returns>The error of a reading that failed, once.</returns>
    public Exception? Update()
    {
        if (reading is not { Task.IsCompleted: true } done)
        {
            return null;
        }

        reading = null;
        if (done.Task.IsCompletedSuccessfully)
        {
            kept = (done.Language, done.Task.Result);
            Show(done.Task.Result);
            return null;
        }

        Chosen = client;
        Show(own);
        return done.Task.Exception?.GetBaseException() ?? new OperationCanceledException();
    }

    /// <summary>R-1446: no sheet is open any more.</summary>
    public void Reset()
    {
        Choose(client);
        kept = null;
    }
}
