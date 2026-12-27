using System.Reflection;
using System.Runtime.CompilerServices;

namespace Zenith.Core.Diagnostics;

/// <summary>Spec R-1532, I-1530: about how much memory some objects hold. It only looks at them, and may be used while they change.</summary>
public sealed record ObjectMemory(long Bytes, long Objects)
{
    private const int Head = 16; // what .NET adds to an object
    private const int Smallest = 24;
    private const int StopEvery = 4096;

    /// <param name="own">The types to count, with those of .NET that they hold.</param>
    public static ObjectMemory Measure(IEnumerable<object?> roots, Func<Type, bool> own, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var types = new Dictionary<Type, Layout>();
        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var waiting = new Stack<object>(); // not recursive: some chains are very long
        long bytes = 0;
        foreach (var root in roots)
        {
            See(root);
        }

        while (waiting.TryPop(out var found))
        {
            if (seen.Count % StopEvery == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            bytes += SizeOf(found);
            if (found is Array array)
            {
                var element = LayoutOf(array.GetType().GetElementType()!);
                if (!element.Plain)
                {
                    foreach (var value in array)
                    {
                        Follow(value, element);
                    }
                }
            }
            else if (found is not string)
            {
                Inside(found, LayoutOf(found.GetType()));
            }
        }

        return new ObjectMemory(bytes, seen.Count);

        void See(object? value)
        {
            if (value is not null && LayoutOf(value.GetType()).Counted && seen.Add(value))
            {
                waiting.Push(value);
            }
        }

        void Follow(object? value, Layout type)
        {
            if (value is not null && type.Value)
            {
                Inside(value, type); // a part of what holds it, not an object
            }
            else
            {
                See(value);
            }
        }

        void Inside(object holder, Layout type)
        {
            foreach (var (field, layout) in type.Fields)
            {
                Follow(field.GetValue(holder), layout);
            }
        }

        long SizeOf(object value) => Math.Max(Smallest, (value switch
        {
            string text => Head + sizeof(int) + (sizeof(char) * (text.Length + 1L)),
            Array array => Head + sizeof(long) + (array.LongLength * LayoutOf(array.GetType().GetElementType()!).Size),
            _ => Head + LayoutOf(value.GetType()).Content,
        } + 7) & ~7L);

        Layout LayoutOf(Type type)
        {
            if (types.TryGetValue(type, out var known))
            {
                return known;
            }

            var made = types[type] = new Layout { Value = type.IsValueType, Size = SizeIn(type), Counted = Counts(type, own) };
            if (type.IsPrimitive || type.IsEnum || type.IsPointer || type.IsFunctionPointer || type.IsByRefLike)
            {
                (made.Plain, made.Content) = (true, made.Size);
                return made;
            }

            if (type.IsArray || type == typeof(string) || !(made.Counted || made.Value))
            {
                return made; // its fields are not looked at
            }

            for (var level = type; level is not null; level = level.BaseType) // private fields are only given by the type that has them
            {
                foreach (var field in level.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    var layout = LayoutOf(field.FieldType);
                    made.Content += layout.Size;
                    if (!layout.Plain)
                    {
                        made.Fields.Add((field, layout));
                    }
                }
            }

            made.Plain = made.Value && made.Fields.Count == 0;
            return made;
        }
    }

    /// <summary>What the types of <paramref name="assembly"/> keep for all.</summary>
    public static IEnumerable<object?> Shared(Assembly assembly)
        => assembly.GetTypes().Where(t => !t.ContainsGenericParameters)
            .SelectMany(t => t.GetFields(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
            .Where(f => !f.IsLiteral && !f.FieldType.IsPointer && !f.FieldType.IsFunctionPointer && !f.FieldType.IsByRefLike)
            .Select(f => f.GetValue(null));

    private static int SizeIn(Type type) => type.IsValueType && !type.IsByRefLike ? RuntimeHelpers.SizeOf(type.TypeHandle) : IntPtr.Size;

    /// <summary>I-1530: threads, timers, types and weak references lead to what others hold.</summary>
    private static bool Counts(Type type, Func<Type, bool> own)
        => type.IsArray || own(type)
           || (type.Assembly.GetName().Name is { } name && name.StartsWith("System.", StringComparison.Ordinal)
               && !typeof(MemberInfo).IsAssignableFrom(type) && !typeof(Assembly).IsAssignableFrom(type) && !typeof(Module).IsAssignableFrom(type)
               && type.Namespace is not ("System.Threading" or "System.Runtime.Loader") && !typeof(WeakReference).IsAssignableFrom(type));

    private sealed class Layout
    {
        public bool Value { get; init; }

        public bool Counted { get; init; }

        /// <summary>In a field.</summary>
        public int Size { get; init; }

        /// <summary>Of all its fields.</summary>
        public long Content { get; set; }

        /// <summary>Holds no object.</summary>
        public bool Plain { get; set; }

        public List<(FieldInfo Field, Layout Type)> Fields { get; } = [];
    }
}
