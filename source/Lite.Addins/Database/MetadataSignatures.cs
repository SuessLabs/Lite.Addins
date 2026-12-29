// SPDX-License-Identifier: Apache-2.0
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using System.Text;

namespace Lite.Addins.Database;

internal sealed partial class MetadataReflector
{
  private readonly record struct TypeName(string Name, string Assembly, string DefinitionName = null)
  {
    public string QualifiedName => Assembly == null ? Name : Name + ", " + Assembly;
    public override string ToString() => Name;
  }

  // Decode signatures into names rather than runtime types. This also works when a
  // referenced assembly is absent or targets a different runtime from the scanner.
  private sealed class SignatureProvider(MetadataReflector owner, Image image) :
    ISignatureTypeProvider<TypeName, object>, ICustomAttributeTypeProvider<TypeName>
  {
    private MetadataReader Reader => image.Reader;
    private readonly Dictionary<EntityHandle, TypeName> _names = new();

    private string FullName(StringHandle ns, StringHandle name) =>
      ns.IsNil ? Reader.GetString(name) : Reader.GetString(ns) + "." + Reader.GetString(name);

    public string GetName(TypeDefinitionHandle handle)
    {
      var type = Reader.GetTypeDefinition(handle);
      return type.IsNested
        ? GetName(type.GetDeclaringType()) + "+" + Reader.GetString(type.Name)
        : FullName(type.Namespace, type.Name);
    }

    public TypeName Describe(EntityHandle handle)
    {
      if (!_names.TryGetValue(handle, out var name))
      {
        name = handle.Kind switch
        {
          HandleKind.TypeDefinition => GetTypeFromDefinition(Reader, (TypeDefinitionHandle)handle, 0),
          HandleKind.TypeReference => GetTypeFromReference(Reader, (TypeReferenceHandle)handle, 0),
          HandleKind.TypeSpecification => GetTypeFromSpecification(Reader, null, (TypeSpecificationHandle)handle, 0),
          _ => throw new BadImageFormatException("Invalid type handle.")
        };

        _names.Add(handle, name);
      }

      return name;
    }

    public TypeName GetTypeFromDefinition(MetadataReader reader, TypeDefinitionHandle handle, byte kind) =>
      new(GetName(handle), image.Identity.FullName);

    public TypeName GetTypeFromReference(MetadataReader reader, TypeReferenceHandle handle, byte kind)
    {
      var type = reader.GetTypeReference(handle);
      var scope = type.ResolutionScope;
      if (scope.Kind == HandleKind.TypeReference)
      {
        var parent = Describe(scope);
        return new(parent.Name + "+" + reader.GetString(type.Name), parent.Assembly);
      }

      string assembly = scope.Kind == HandleKind.AssemblyReference
        ? reader.GetAssemblyReference((AssemblyReferenceHandle)scope).GetAssemblyName().FullName
        : image.Identity.FullName;

      return new(FullName(type.Namespace, type.Name), assembly);
    }

    public TypeName GetTypeFromSpecification(MetadataReader reader, object context, TypeSpecificationHandle handle, byte kind) =>
      reader.GetTypeSpecification(handle).DecodeSignature(this, context);

    public TypeName GetPrimitiveType(PrimitiveTypeCode code) =>
      new("System." + code, typeof(object).Assembly.FullName);

    public TypeName GetSystemType() => new("System.Type", typeof(Type).Assembly.FullName);

    public bool IsSystemType(TypeName type) => type.Name == "System.Type";

    public TypeName GetTypeFromSerializedName(string name)
    {
      if (name == null)
        return default;

      int comma = FindDelimiter(name, 0);
      string assembly = comma == name.Length ? image.Identity.FullName : name[(comma + 1)..].TrimStart();
      string type = name[..comma];
      int open = type.IndexOf('[');

      if (open >= 0 && open + 1 == type.Length)
        throw new BadImageFormatException("Unterminated type name.");

      if (open < 0 || !type[..open].Contains('`') || type[open + 1] is ']' or '*' or ',')
        return new(type, assembly);

      // The compiler omits the assembly for local generic arguments. Once the
      // name leaves this image, the runtime would look for them in the host.
      var qualified = new StringBuilder(type[..open]);
      int end = open;

      do
      {
        int start = end + 1;
        qualified.Append(type[end]);
        end = FindDelimiter(type, start);
        if (end == type.Length || start == end)
          throw new BadImageFormatException("Invalid generic type name.");

        string argument = type[start..end].Trim();
        if (argument.StartsWith('[') && argument.EndsWith(']'))
          argument = argument[1..^1];

        qualified.Append('[').Append(GetTypeFromSerializedName(argument).QualifiedName).Append(']');
      } while (type[end] == ',');
      return new(qualified.Append(type[end..]).ToString(), assembly, type[..open]);
    }

    private static int FindDelimiter(string name, int start)
    {
      int depth = 0;
      for (int i = start; i < name.Length; i++)
      {
        switch (name[i])
        {
          case '\\': i++; break;
          case '[': depth++; break;
          case ']' when depth == 0:
          case ',' when depth == 0: return i;
          case ']': depth--; break;
        }
      }

      return name.Length;
    }

    public PrimitiveTypeCode GetUnderlyingEnumType(TypeName type)
    {
      if (owner.Find(image, type) is Entity entity)
      {
        foreach (var handle in entity.Definition.GetFields())
        {
          var field = entity.Reader.GetFieldDefinition(handle);
          if (entity.Reader.StringComparer.Equals(field.Name, "value__"))
          {
            var signature = entity.Reader.GetBlobReader(field.Signature);
            signature.ReadSignatureHeader();
            return (PrimitiveTypeCode)signature.ReadSignatureTypeCode();
          }
        }
      }

      return PrimitiveTypeCode.Int32;
    }

    public TypeName GetGenericInstantiation(TypeName type, ImmutableArray<TypeName> arguments) =>
      new(type.Name + "[" + string.Join(",", arguments.Select(a => "[" + a.QualifiedName + "]")) + "]",
          type.Assembly, type.Name);

    public TypeName GetArrayType(TypeName type, ArrayShape shape) =>
      new(type.Name + "[" + new string(',', shape.Rank - 1) + "]", type.Assembly);

    public TypeName GetSZArrayType(TypeName type) => new(type.Name + "[]", type.Assembly);

    public TypeName GetByReferenceType(TypeName type) => new(type.Name + "&", type.Assembly);

    public TypeName GetPointerType(TypeName type) => new(type.Name + "*", type.Assembly);

    public TypeName GetPinnedType(TypeName type) => type;

    public TypeName GetModifiedType(TypeName modifier, TypeName type, bool required) => type;

    public TypeName GetGenericMethodParameter(object context, int index) => new("!!" + index, null);

    public TypeName GetGenericTypeParameter(object context, int index) => new("!" + index, null);

    public TypeName GetFunctionPointerType(MethodSignature<TypeName> signature) => new("System.IntPtr", typeof(IntPtr).Assembly.FullName);
  }
}
