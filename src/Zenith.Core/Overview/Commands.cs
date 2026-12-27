namespace Zenith.Core.Overview;

/// <summary>R-451: what the chat command opens.</summary>
public enum CommandTarget
{
    Window,
    Settings,
}

/// <summary>Spec R-451.</summary>
public static class Commands
{
    /// <summary>R-1690: "/zenith 4551", the number that a sheet shows; null for anything else.</summary>
    public static uint? Sheet(string? argument)
        => uint.TryParse(argument?.Trim(), System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var id) && id != 0 ? id : null;

    /// <summary>"config" opens the settings; anything else (nothing, "native", unknown) the window.</summary>
    public static CommandTarget Resolve(string? argument)
        => string.Equals(argument?.Trim(), "config", StringComparison.OrdinalIgnoreCase) ? CommandTarget.Settings : CommandTarget.Window;
}
