namespace CollectionTracker.Plugin.Tests.Safety;

/// <summary>Spec R-97: KamiToolKit is referenced only from the native UI namespace.</summary>
public static class NativeUiPolicy
{
    public const string ToolkitAssembly = "KamiToolKit";

    public const string Namespace = "CollectionTracker.Ui.Native";

    public static IReadOnlyList<string> Violations(IEnumerable<IlInstruction> instructions)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        return
        [
            .. instructions
                .Where(i => i.Target is { } t && string.Equals(t.Assembly, ToolkitAssembly, StringComparison.OrdinalIgnoreCase) && !IsNative(i.CallerType))
                .Select(i => $"R-97 {i.CallerType}::{i.CallerMethod}: {ToolkitAssembly} used outside {Namespace}: {i.Target}."),
        ];
    }

    /// <summary>A type of the namespace or of a sub-namespace, nested types included; never a look-alike prefix.</summary>
    private static bool IsNative(string callerType) => callerType.StartsWith(Namespace + ".", StringComparison.Ordinal);
}
