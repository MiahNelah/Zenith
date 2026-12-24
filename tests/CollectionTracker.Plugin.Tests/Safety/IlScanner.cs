using System.Collections.Immutable;
using System.Reflection;
using System.Reflection.Emit;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace CollectionTracker.Plugin.Tests.Safety;

public enum TargetKind
{
    Method,
    Field,
    Type,
}

/// <summary>An external member or type referenced by an IL instruction.</summary>
public sealed record MemberTarget(string Assembly, string Type, string Name, string Signature, TargetKind Kind)
{
    public override string ToString() => Kind == TargetKind.Type ? $"[{Assembly}]{Type}" : $"[{Assembly}]{Type}::{Name} {Signature}";
}

/// <summary>One IL instruction of a method of the analysed assembly. <see cref="Target"/> is null for instructions without an external token.</summary>
public sealed record IlInstruction(string CallerType, string CallerMethod, string OpCode, MemberTarget? Target);

/// <summary>Decodes the IL of every method body of an assembly file without loading it.</summary>
public static class IlScanner
{
    private static readonly Dictionary<short, OpCode> OpCodesByValue = typeof(OpCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(f => (OpCode)f.GetValue(null)!)
        .ToDictionary(o => o.Value);

    public static IReadOnlyList<IlInstruction> Scan(string assemblyPath)
    {
        using var stream = File.OpenRead(assemblyPath);
        using var pe = new PEReader(stream);
        var md = pe.GetMetadataReader();
        var result = new List<IlInstruction>();

        foreach (var typeHandle in md.TypeDefinitions)
        {
            var type = md.GetTypeDefinition(typeHandle);
            var typeName = TypeDefName(md, type);
            foreach (var methodHandle in type.GetMethods())
            {
                var method = md.GetMethodDefinition(methodHandle);
                if (method.RelativeVirtualAddress == 0)
                {
                    continue;
                }

                var il = pe.GetMethodBody(method.RelativeVirtualAddress).GetILBytes() ?? [];
                Decode(md, typeName, md.GetString(method.Name), il, result);
            }
        }

        return result;
    }

    private static void Decode(MetadataReader md, string caller, string method, byte[] il, List<IlInstruction> output)
    {
        var offset = 0;
        while (offset < il.Length)
        {
            short value = il[offset++];
            if (value == 0xFE)
            {
                value = unchecked((short)(0xFE00 | il[offset++]));
            }

            var op = OpCodesByValue[value];
            MemberTarget? target = null;
            switch (op.OperandType)
            {
                case OperandType.InlineField or OperandType.InlineMethod or OperandType.InlineTok or OperandType.InlineType:
                    target = Resolve(md, BitConverter.ToInt32(il, offset));
                    offset += 4;
                    break;
                case OperandType.InlineSwitch:
                    offset += 4 + (4 * BitConverter.ToInt32(il, offset));
                    break;
                default:
                    offset += OperandSize(op.OperandType);
                    break;
            }

            output.Add(new IlInstruction(caller, method, op.Name ?? value.ToString(System.Globalization.CultureInfo.InvariantCulture), target));
        }
    }

    private static int OperandSize(OperandType type) => type switch
    {
        OperandType.InlineNone => 0,
        OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
        OperandType.InlineVar => 2,
        OperandType.InlineI8 or OperandType.InlineR => 8,
        _ => 4,
    };

    /// <summary>Only references to other assemblies matter; definitions of the scanned assembly yield null.</summary>
    private static MemberTarget? Resolve(MetadataReader md, int token)
    {
        var handle = MetadataTokens.EntityHandle(token);
        switch (handle.Kind)
        {
            case HandleKind.MemberReference:
                return FromMemberReference(md, (MemberReferenceHandle)handle);
            case HandleKind.MethodSpecification:
                var spec = md.GetMethodSpecification((MethodSpecificationHandle)handle);
                return spec.Method.Kind == HandleKind.MemberReference ? FromMemberReference(md, (MemberReferenceHandle)spec.Method) : null;
            case HandleKind.TypeReference:
                var (assembly, name) = TypeRefName(md, (TypeReferenceHandle)handle);
                return new MemberTarget(assembly, name, string.Empty, string.Empty, TargetKind.Type);
            case HandleKind.TypeSpecification:
                return FromTypeSpec(md, (TypeSpecificationHandle)handle) is { } t ? t with { Kind = TargetKind.Type } : null;
            default:
                return null;
        }
    }

    private static MemberTarget? FromMemberReference(MetadataReader md, MemberReferenceHandle handle)
    {
        var member = md.GetMemberReference(handle);
        string assembly, type;
        switch (member.Parent.Kind)
        {
            case HandleKind.TypeReference:
                (assembly, type) = TypeRefName(md, (TypeReferenceHandle)member.Parent);
                break;
            case HandleKind.TypeSpecification when FromTypeSpec(md, (TypeSpecificationHandle)member.Parent) is { } spec:
                (assembly, type) = (spec.Assembly, spec.Type);
                break;
            default:
                return null;
        }

        var provider = new SignatureNameProvider(md);
        var kind = member.GetKind() == MemberReferenceKind.Field ? TargetKind.Field : TargetKind.Method;
        var signature = kind == TargetKind.Field
            ? member.DecodeFieldSignature(provider, null)
            : FormatMethod(member.DecodeMethodSignature(provider, null));
        return new MemberTarget(assembly, type, md.GetString(member.Name), signature, kind);
    }

    private static MemberTarget? FromTypeSpec(MetadataReader md, TypeSpecificationHandle handle)
    {
        var provider = new SignatureNameProvider(md);
        var decoded = md.GetTypeSpecification(handle).DecodeSignature(provider, null);
        return provider.LastAssembly is { } assembly ? new MemberTarget(assembly, decoded, string.Empty, string.Empty, TargetKind.Type) : null;
    }

    private static string FormatMethod(MethodSignature<string> sig) => $"{sig.ReturnType}({string.Join(",", sig.ParameterTypes)})";

    internal static string TypeDefName(MetadataReader md, TypeDefinition type)
    {
        var name = md.GetString(type.Name);
        var declaring = type.GetDeclaringType();
        if (!declaring.IsNil)
        {
            return TypeDefName(md, md.GetTypeDefinition(declaring)) + "+" + name;
        }

        var ns = md.GetString(type.Namespace);
        return ns.Length == 0 ? name : ns + "." + name;
    }

    internal static (string Assembly, string Name) TypeRefName(MetadataReader md, TypeReferenceHandle handle)
    {
        var type = md.GetTypeReference(handle);
        var name = md.GetString(type.Name);
        switch (type.ResolutionScope.Kind)
        {
            case HandleKind.TypeReference:
                var (assembly, outer) = TypeRefName(md, (TypeReferenceHandle)type.ResolutionScope);
                return (assembly, outer + "+" + name);
            case HandleKind.AssemblyReference:
                var ns = md.GetString(type.Namespace);
                return (md.GetString(md.GetAssemblyReference((AssemblyReferenceHandle)type.ResolutionScope).Name), ns.Length == 0 ? name : ns + "." + name);
            default:
                return ("?", name);
        }
    }

    /// <summary>Renders signature types as readable names and remembers the assembly of the last referenced type.</summary>
    private sealed class SignatureNameProvider(MetadataReader md) : ISignatureTypeProvider<string, object?>
    {
        public string? LastAssembly { get; private set; }

        public string GetPrimitiveType(PrimitiveTypeCode typeCode) => typeCode.ToString().ToLowerInvariant();

        public string GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte rawTypeKind)
            => TypeDefName(reader, reader.GetTypeDefinition(handle));

        public string GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte rawTypeKind)
        {
            var (assembly, name) = TypeRefName(reader, handle);
            LastAssembly ??= assembly;
            return name;
        }

        public string GetTypeFromSpecification(MetadataReader reader, object? genericContext, TypeSpecificationHandle handle, byte rawTypeKind)
            => md.GetTypeSpecification(handle).DecodeSignature(this, genericContext);

        public string GetSZArrayType(string elementType) => elementType + "[]";

        public string GetArrayType(string elementType, ArrayShape shape) => elementType + "[" + new string(',', shape.Rank - 1) + "]";

        public string GetByReferenceType(string elementType) => elementType + "&";

        public string GetPointerType(string elementType) => elementType + "*";

        public string GetPinnedType(string elementType) => elementType + " pinned";

        public string GetGenericInstantiation(string genericType, ImmutableArray<string> typeArguments)
            => genericType + "<" + string.Join(",", typeArguments) + ">";

        public string GetGenericTypeParameter(object? genericContext, int index) => "!" + index;

        public string GetGenericMethodParameter(object? genericContext, int index) => "!!" + index;

        public string GetFunctionPointerType(MethodSignature<string> signature) => "fnptr " + FormatMethod(signature);

        public string GetModifiedType(string modifier, string unmodifiedType, bool isRequired) => unmodifiedType;
    }
}
