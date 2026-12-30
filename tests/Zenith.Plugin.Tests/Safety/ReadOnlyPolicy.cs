namespace Zenith.Plugin.Tests.Safety;

/// <summary>A FFXIVClientStructs member the plugin may use (spec R-90, R-93). <see cref="AddressAllowed"/>: ldflda permitted (R-95).</summary>
public sealed record AllowedMember(string Type, string Name, string Signature, bool AddressAllowed = false);

/// <summary>
/// Spec F10: pure evaluation of the read-only rules over decoded IL. <paramref name="allowEventDelegate"/>: the
/// gateway may build the UI event delegate (R-98), which is otherwise a forbidden "+Delegates" type (R-91).
/// <paramref name="writable"/>: the only fields it may write (R-1962).
/// </summary>
public sealed class ReadOnlyPolicy(string gatewayType, IReadOnlyCollection<AllowedMember> allowlist, bool allowEventDelegate = false, IReadOnlyCollection<AllowedMember>? writable = null)
{
    public const string EventDelegate = "FFXIVClientStructs.FFXIV.Component.GUI.AtkEventListener+Delegates+ReceiveEvent";

    public const string GameAssembly = "FFXIVClientStructs";

    private static readonly string[] ForbiddenNestedTypes = ["+MemberFunctionPointers", "+Addresses", "+Delegates", "+StaticAddressPointers"];

    private static readonly HashSet<string> IndirectWrites = new(StringComparer.Ordinal)
    {
        "stobj", "initobj", "cpobj", "cpblk", "initblk", "calli",
    };

    private static readonly HashSet<string> FieldWrites = new(StringComparer.Ordinal) { "stfld", "stsfld" };

    private static readonly HashSet<string> FieldAddresses = new(StringComparer.Ordinal) { "ldflda", "ldsflda" };

    private static readonly (string Type, string? Member)[] ForbiddenDalamud =
    [
        ("Dalamud.Plugin.Services.IGameInteropProvider", null),
        ("Dalamud.Plugin.Services.ISigScanner", null),
        ("Dalamud.Game.ISigScanner", null),
        ("Dalamud.Hooking.Hook`1", null),
        ("Dalamud.Plugin.Services.ICommandManager", "ProcessCommand"),
        ("Dalamud.Plugin.Services.ICommandManager", "DispatchCommand"), // R-2170, and those below
        ("Dalamud.Plugin.Services.ITargetManager", null),
        ("Dalamud.Plugin.Services.IKeyState", "SetRawValue"),
        ("Dalamud.Plugin.Services.IKeyState", "set_Item"),
        ("Dalamud.Plugin.IDalamudPluginInterface", "GetIpcSubscriber"),
        ("Dalamud.Plugin.IDalamudPluginInterface", "GetIpcProvider"),
        ("Dalamud.Utility.Util", "OpenLink"),
        ("System.Diagnostics.Process", "Start"),
    ];

    private readonly HashSet<(string, string, string)> allowed = allowlist.Select(a => (a.Type, a.Name, a.Signature)).ToHashSet();

    private readonly HashSet<(string, string, string)> addressAllowed =
        allowlist.Where(a => a.AddressAllowed).Select(a => (a.Type, a.Name, a.Signature)).ToHashSet();

    private readonly HashSet<(string, string, string)> written = (writable ?? []).Select(a => (a.Type, a.Name, a.Signature)).ToHashSet();

    public string GatewayType { get; } = gatewayType;

    public IReadOnlyCollection<AllowedMember> Allowlist { get; } = allowlist;

    public IReadOnlyList<string> Violations(IEnumerable<IlInstruction> instructions)
    {
        ArgumentNullException.ThrowIfNull(instructions);
        var violations = new List<string>();
        foreach (var i in instructions)
        {
            var where = $"{i.CallerType}::{i.CallerMethod}";
            var inGateway = IsGateway(i.CallerType);

            if (inGateway && (i.OpCode.StartsWith("stind", StringComparison.Ordinal) || IndirectWrites.Contains(i.OpCode)))
            {
                violations.Add($"R-95 {where}: forbidden indirect write or raw call '{i.OpCode}'.");
            }

            if (i.Target is not { } target)
            {
                continue;
            }

            if (IsForbiddenDalamud(target) && !IsWorldHover(i.CallerType, target))
            {
                violations.Add($"R-92 {where}: forbidden Dalamud API {target}.");
            }

            if (!IsGame(target) || target.Kind == TargetKind.Type)
            {
                continue; // type tokens (ldtoken, sizeof) neither read nor write anything by themselves
            }

            var key = (target.Type, target.Name, target.Signature);
            if (!inGateway)
            {
                violations.Add($"R-94 {where}: game member used outside {GatewayType}: {target}.");
            }
            else if (target.Name.StartsWith("set_", StringComparison.Ordinal)
                     || (ForbiddenNestedTypes.Any(n => target.Type.Contains(n, StringComparison.Ordinal)) && !IsAllowedEventDelegate(target)))
            {
                violations.Add($"R-91 {where}: setter or raw function pointer table {target}.");
            }
            else if (target.Kind == TargetKind.Field && FieldWrites.Contains(i.OpCode))
            {
                if (i.OpCode == "stfld" && written.Contains(key))
                {
                    continue;
                }

                // Checked before the allowlist: a write must be reported as such whatever the allowlist says.
                violations.Add($"R-95 {where}: '{i.OpCode}' writes game field {target}.");
            }
            else if (target.Kind == TargetKind.Field && FieldAddresses.Contains(i.OpCode) && !addressAllowed.Contains(key))
            {
                violations.Add($"R-95 {where}: '{i.OpCode}' takes the address of game field {target}.");
            }
            else if (!allowed.Contains(key))
            {
                violations.Add($"R-90 {where}: game member not in the allowlist: {target}.");
            }
        }

        return violations;
    }

    /// <summary>R-98: only the constructor of the event delegate, and only where the policy allows it.</summary>
    private bool IsAllowedEventDelegate(MemberTarget target)
        => allowEventDelegate && target.Type == EventDelegate && target.Name == ".ctor";

    /// <summary>The gateway itself or any type nested in it (compiler-generated closures included).</summary>
    private bool IsGateway(string callerType)
        => callerType == GatewayType || callerType.StartsWith(GatewayType + "+", StringComparison.Ordinal);

    /// <summary>Assembly names are case-insensitive in .NET; a look-alike name is not the game.</summary>
    private static bool IsGame(MemberTarget target) => string.Equals(target.Assembly, GameAssembly, StringComparison.OrdinalIgnoreCase);

    public const string WorldGateway = "Zenith.Services.WorldHover";

    /// <summary>R-2451: one reading of the targets, from one class (asked for by the user on 2026-12-30). A type token does nothing.</summary>
    private static bool IsWorldHover(string caller, MemberTarget target)
        => caller == WorldGateway && target.Type == "Dalamud.Plugin.Services.ITargetManager" && target.Name == "get_MouseOverTarget";

    private static bool IsForbiddenDalamud(MemberTarget target)
        => target.Type.StartsWith("System.Net.", StringComparison.Ordinal) || ForbiddenDalamud.Any(f => target.Type == f.Type && (f.Member is null || target.Name == f.Member));
}
