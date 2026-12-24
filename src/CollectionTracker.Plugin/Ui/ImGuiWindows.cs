namespace CollectionTracker.Ui;

/// <summary>R-450: the ImGui windows are disabled, the native window replaces them; their code is kept.</summary>
internal static class ImGuiWindows
{
    /// <summary>A property, not a constant: the disabled code stays compiled without unreachable-code warnings.</summary>
    public static bool Enabled { get; } = false;
}
