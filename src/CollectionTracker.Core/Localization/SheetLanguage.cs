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

/// <summary>Specs F154, F157, F158: the language of the sheets, chosen for a while. Used from one thread; only the reading is elsewhere.</summary>
/// <typeparam name="T">What shows the sheets in a language.</typeparam>
public sealed class SheetLanguage<T>
    where T : class
{
    private readonly Language client;
    private readonly T own;
    private readonly Func<Language, Task<T>> load;
    private readonly Dictionary<Language, T> known = []; // R-1471
    private (Language Language, Task<T> Task)? reading; // one at a time
    private readonly Queue<Language> ahead = []; // R-1484

    /// <param name="own">In the client's language.</param>
    /// <param name="enabled">R-1490.</param>
    public SheetLanguage(Language client, T own, Func<Language, Task<T>> load, bool enabled = true)
    {
        Enabled = enabled;
        (this.client, this.own, this.load) = (client, own, load);
        (Chosen, Current) = (client, own);
    }

    /// <summary>R-1492: false: no other language may be chosen.</summary>
    public bool Enabled { get; private set; }

    /// <summary>What the buttons tell; the sheets follow once it is read.</summary>
    public Language Chosen { get; private set; }

    public T Current { get; private set; }

    /// <summary>Changes with <see cref="Current"/>.</summary>
    public int Version { get; private set; }

    public bool IsClient => ReferenceEquals(Current, own);

    /// <summary>R-1492: lets go of everything; what is being read is not waited for.</summary>
    public void Disable()
    {
        Reset();
        Enabled = false;
        reading = null;
        known.Clear();
        ahead.Clear();
    }

    /// <summary>R-1484: reads the other languages before they are asked for, one after the other.</summary>
    public void Prepare()
    {
        Enabled = true;
        ahead.Clear();
        foreach (var language in Enum.GetValues<Language>().Where(l => l != client))
        {
            ahead.Enqueue(language);
        }
    }

    public void Choose(Language language)
    {
        if (language == Chosen || !Enabled)
        {
            return;
        }

        Chosen = language;
        if (language == client)
        {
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

    /// <summary>At every update of the game: shows what has been read since, reads what was chosen meanwhile, then the others ahead.</summary>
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
                    Show(own);
                return done.Task.Exception?.GetBaseException() ?? new OperationCanceledException();
            }
        }

        if (Chosen == client)
        {
            while (reading is null && ahead.TryDequeue(out var next))
            {
                if (!known.ContainsKey(next))
                {
                    reading = (next, load(next));
                }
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
