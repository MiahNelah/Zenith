using System.Buffers.Binary;

namespace Zenith.Core.Collectibles;

/// <summary>What is looked for in a zone file: the numbers are the game's.</summary>
public enum ZoneObject
{
    None = 0,

    /// <summary>A person, by its ENpcBase row.</summary>
    Person = 8,

    /// <summary>R-1407: a thing to touch, by its EObj row.</summary>
    Thing = 45,

    /// <summary>An area, by its own id.</summary>
    Area = 49,
}

/// <summary>
/// R-694, R-696: the places of objects in a zone file (LGB). An object begins with its type, its id and the place of its name,
/// then its position, rotation and scale; a person's row follows. Reading every layer in full takes minutes, this takes
/// a fraction of a second.
/// </summary>
public static class ZoneFiles
{
    /// <summary>R-2352: how far the areas go around their middle; one without a likely size is not there.</summary>
    public static IReadOnlyDictionary<uint, float> FindRadii(ReadOnlySpan<byte> file, IReadOnlySet<uint> wanted)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        const int Step = 4;
        const int OwnIdAt = 4, WidthAt = 36, DepthAt = 44;
        const float Least = 5f, Most = 500f;
        var found = new Dictionary<uint, float>();
        for (var i = 0; i + DepthAt + sizeof(float) <= file.Length; i += Step)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(file[i..]) != (uint)ZoneObject.Area || BinaryPrimitives.ReadUInt32LittleEndian(file[(i + OwnIdAt)..]) is var id && !wanted.Contains(id))
            {
                continue;
            }

            var (width, depth) = (BinaryPrimitives.ReadSingleLittleEndian(file[(i + WidthAt)..]), BinaryPrimitives.ReadSingleLittleEndian(file[(i + DepthAt)..]));
            if (width is >= Least and <= Most && depth is >= Least and <= Most) // false for NaN
            {
                found.TryAdd(id, Math.Max(width, depth));
            }
        }

        return found;
    }

    public static IReadOnlyDictionary<uint, (float X, float Z)> FindPlaces(ReadOnlySpan<byte> file, IReadOnlySet<uint> wanted, ZoneObject kind)
    {
        ArgumentNullException.ThrowIfNull(wanted);
        const int Step = 4;
        const int OwnIdAt = 4, XAt = 12, ZAt = 20, RowAt = 48;
        const float Farthest = 4096f;
        var idAt = kind is ZoneObject.Person or ZoneObject.Thing ? RowAt : OwnIdAt;
        var size = Math.Max(ZAt, idAt) + sizeof(uint);
        var found = new Dictionary<uint, (float X, float Z)>();
        for (var i = 0; i + size <= file.Length; i += Step)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(file[i..]) != (uint)kind || BinaryPrimitives.ReadUInt32LittleEndian(file[(i + idAt)..]) is var id && !wanted.Contains(id))
            {
                continue;
            }

            var (x, z) = (BinaryPrimitives.ReadSingleLittleEndian(file[(i + XAt)..]), BinaryPrimitives.ReadSingleLittleEndian(file[(i + ZAt)..]));
            if (float.Abs(x) <= Farthest && float.Abs(z) <= Farthest) // false for NaN
            {
                found.TryAdd(id, (x, z));
            }
        }

        return found;
    }
}
