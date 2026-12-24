using System.Buffers.Binary;

namespace CollectionTracker.Core.Collectibles;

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
