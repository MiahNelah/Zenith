using System.Reflection;
using System.Runtime.CompilerServices;
using Dalamud.Plugin.Services;

namespace Zenith.Ui.Native;

/// <summary>R-1911: compiles the code of the windows on a thread of its own, so that the first opening does not wait for it. Runs none of it.</summary>
internal static class CodeWarmUp
{
    private static readonly string[] Parts = ["Zenith.Ui", "Zenith.Core.Overview", "KamiToolKit"];

    public static void Start(IPluginLog log, CancellationToken token)
    {
        var thread = new Thread(() => Run(log, token)) { IsBackground = true, Priority = ThreadPriority.Lowest, Name = "Zenith warm-up" };
        thread.Start();
    }

    private static void Run(IPluginLog log, CancellationToken token)
    {
        var since = System.Diagnostics.Stopwatch.StartNew();
        var (done, failed) = (0, 0);
        try
        {
            foreach (var type in Types())
            {
                foreach (var method in type.GetMembers(BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic).OfType<MethodBase>())
                {
                    if (token.IsCancellationRequested)
                    {
                        return; // the plugin is being unloaded
                    }

                    if (method.IsAbstract || method.ContainsGenericParameters || (method.Attributes & MethodAttributes.PinvokeImpl) != 0 || (method.MethodImplementationFlags & (MethodImplAttributes.CodeTypeMask | MethodImplAttributes.InternalCall)) != 0
                        || method is ConstructorInfo { IsStatic: true })
                    {
                        continue;
                    }

                    try
                    {
                        RuntimeHelpers.PrepareMethod(method.MethodHandle, type.IsGenericType ? [.. type.GetGenericArguments().Select(a => a.TypeHandle)] : null);
                        done++;
                    }
                    catch (Exception e) when (e is TypeLoadException or IOException or MissingMemberException or ArgumentException or BadImageFormatException or InvalidProgramException or NotSupportedException)
                    {
                        failed++; // compiled when it is used, as before
                    }
                }
            }
        }
        catch (Exception e) when (e is ReflectionTypeLoadException or TypeLoadException or IOException)
        {
            log.Warning(e, "The code of the windows could not be made ready.");
        }

        log.Information("The code of the windows is ready: {Done} methods, {Failed} left out, {Elapsed} ms.", done, failed, since.ElapsedMilliseconds);
    }

    /// <summary>Those of the windows, with the generic ones that they hold or come from.</summary>
    private static IEnumerable<Type> Types()
    {
        const BindingFlags Fields = BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        var plain = new[] { typeof(CodeWarmUp).Assembly, typeof(Core.Overview.WarmUp).Assembly, typeof(KamiToolKit.UI.Nodes.TextNode).Assembly }
            .SelectMany(a => a.GetTypes()).Where(t => !t.ContainsGenericParameters && Parts.Any(p => t.Namespace?.StartsWith(p, StringComparison.Ordinal) == true)).ToList();
        var seen = new HashSet<Type>(plain);
        var made = new Queue<Type>(plain.SelectMany(t => t.GetFields(Fields).Select(f => f.FieldType)));
        foreach (var type in plain)
        {
            yield return type;
        }

        while (made.TryDequeue(out var type))
        {
            for (var one = type; one is { IsGenericType: true, ContainsGenericParameters: false } && one.Assembly == typeof(KamiToolKit.UI.Nodes.TextNode).Assembly && seen.Add(one); one = one.BaseType)
            {
                yield return one;
                foreach (var field in one.GetFields(Fields))
                {
                    made.Enqueue(field.FieldType);
                }
            }
        }
    }
}
