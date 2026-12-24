namespace CollectionTracker.Core.Overview;

/// <summary>R-451: what the chat command opens.</summary>
public enum CommandTarget
{
    Window,
    Settings,
}

/// <summary>Spec R-451.</summary>
public static class Commands
{
    /// <summary>"config" opens the settings; anything else (nothing, "native", unknown) the window.</summary>
    public static CommandTarget Resolve(string? argument)
        => string.Equals(argument?.Trim(), "config", StringComparison.OrdinalIgnoreCase) ? CommandTarget.Settings : CommandTarget.Window;
}
