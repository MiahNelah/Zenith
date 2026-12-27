namespace Zenith.Core.Localization;

/// <summary>Spec R-1511: the last names read, and nothing that was not asked. Used from one thread; only the reading is elsewhere.</summary>
/// <param name="read">Starts to read the names in these languages.</param>
public sealed class NamesOnDemand<T>(Func<IReadOnlyCollection<Language>, Task<T>> read)
{
    private Task<T>? last;
    private IReadOnlyCollection<Language> languages = [];

    public Task<T> For(params IReadOnlyCollection<Language> languages)
    {
        ArgumentNullException.ThrowIfNull(languages);
        if (last is null or { IsFaulted: true } or { IsCanceled: true } || languages.Except(this.languages).Any())
        {
            last = last is { IsCompleted: false } before ? After(before, languages) : read(languages);
            this.languages = languages;
        }

        return last;
    }

    private async Task<T> After(Task<T> before, IReadOnlyCollection<Language> languages)
    {
        await ((Task)before).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing); // whoever asked for it is told
        return await read(languages).ConfigureAwait(false);
    }

    /// <summary>Whoever has the names keeps them; they are read again when asked for.</summary>
    public void Release() => (last, languages) = (null, []);
}
