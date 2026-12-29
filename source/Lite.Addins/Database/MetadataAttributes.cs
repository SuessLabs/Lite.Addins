// SPDX-License-Identifier: Apache-2.0

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using AttributeData = System.Reflection.Metadata.CustomAttribute;

namespace Lite.Addins.Database;

internal sealed partial class MetadataReflector
{
  // Do not resolve arbitrary serialized type names through the runtime loader.
  private static readonly Dictionary<string, Type> KnownAttributes =
    typeof(IAssemblyReflector).Assembly.GetExportedTypes()
      .Where(t => !t.IsAbstract && typeof(Attribute).IsAssignableFrom(t))
      .Append(typeof(AssemblyDescriptionAttribute))
      .Append(typeof(AssemblyCopyrightAttribute))
      .ToDictionary(t => t.FullName);

  private readonly record struct AttributeEntry(Image Image, AttributeData Data, TypeName Type)
  {
    public IEnumerable<string> ParameterTypes()
    {
      var handle = Data.Constructor;
      var signature = handle.Kind == HandleKind.MethodDefinition
        ? Image.Reader.GetMethodDefinition((MethodDefinitionHandle)handle).DecodeSignature(Image.Provider, null)
        : Image.Reader.GetMemberReference((MemberReferenceHandle)handle).DecodeMethodSignature(Image.Provider, null);
      return signature.ParameterTypes.Select(t => t.Name);
    }
  }

  private IEnumerable<AttributeEntry> Attributes(object obj, bool inherit)
  {
    var target = obj is Image image ? image.Assembly : (Entity)obj;
    foreach (var entity in Hierarchy(target)) {
      foreach (var handle in entity.Reader.GetCustomAttributes(entity.Handle)) {
        var data = entity.Reader.GetCustomAttribute(handle);
        var ctor = data.Constructor;
        EntityHandle parent = ctor.Kind == HandleKind.MethodDefinition
          ? entity.Reader.GetMethodDefinition((MethodDefinitionHandle)ctor).GetDeclaringType()
          : entity.Reader.GetMemberReference((MemberReferenceHandle)ctor).Parent;
        yield return new AttributeEntry(entity.Image, data, entity.Image.Provider.Describe(parent));
      }
      if (!inherit)
        yield break;
    }
  }

  public object GetCustomAttribute(object obj, Type type, bool inherit) =>
    GetCustomAttributes(obj, type, inherit).FirstOrDefault();

  public object[] GetCustomAttributes(object obj, Type type, bool inherit)
  {
    var result = new List<object>();
    foreach (var entry in Attributes(obj, inherit)) {
      // Only instantiate the framework's own attribute types. User-defined
      // extension attributes are read as data by GetRawCustomAttributes.
      if (!KnownAttributes.TryGetValue(entry.Type.Name, out var actual) || !type.IsAssignableFrom(actual))
        continue;
      var signature = entry.ParameterTypes().ToArray();
      var ctor = actual.GetConstructors().FirstOrDefault(c =>
        c.GetParameters().Select(p => p.ParameterType.FullName).SequenceEqual(signature));
      if (ctor == null)
        throw new MissingMethodException(actual.FullName, ".ctor");

      var decoded = entry.Data.DecodeValue(entry.Image.Provider);
      var parameters = ctor.GetParameters();
      var arguments = new object[parameters.Length];
      for (int i = 0; i < arguments.Length; i++) {
        var parameterType = parameters[i].ParameterType;
        // Type-valued arguments use the name properties below, never a loaded plug-in Type.
        arguments[i] = parameterType == typeof(Type) ? typeof(object)
          : ToValue(parameterType, decoded.FixedArguments[i].Value);
      }
      var attribute = ctor.Invoke(arguments);
      for (int i = 0; i < parameters.Length; i++) {
        if (parameters[i].ParameterType == typeof(Type)) {
          string name = parameters[i].Name;
          SetTypeName(attribute, char.ToUpperInvariant(name[0]) + name[1..], (TypeName)decoded.FixedArguments[i].Value);
        }
      }
      foreach (var arg in decoded.NamedArguments) {
        var property = actual.GetProperty(arg.Name);
        if (property?.PropertyType == typeof(Type))
          SetTypeName(attribute, arg.Name, (TypeName)arg.Value);
        else if (property != null)
          property.SetValue(attribute, ToValue(property.PropertyType, arg.Value));
      }
      result.Add(attribute);
    }
    return result.ToArray();
  }

  private static object ToValue(Type type, object value) =>
    type.IsEnum ? Enum.ToObject(type, value) : value;

  private static void SetTypeName(object attribute, string property, TypeName type)
  {
    const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    var target = attribute.GetType();
    var name = target.GetProperty(property + "Name", flags)
      ?? throw new MissingMemberException(target.FullName, property + "Name");
    name.SetValue(attribute, type.QualifiedName);
    target.GetProperty(property + "FullName", flags)?.SetValue(attribute, type.Name);
  }

  public List<CustomAttribute> GetRawCustomAttributes(object obj, Type type, bool inherit)
  {
    var result = new List<CustomAttribute>();
    foreach (var entry in Attributes(obj, inherit)) {
      if (Find(entry.Image, entry.Type) is not Entity definition)
        continue;
      var chain = Hierarchy(definition).ToList();
      if (!chain.Skip(1).Any(t => GetTypeFullName(t) == type.FullName))
        continue;

      var values = entry.Data.DecodeValue(entry.Image.Provider);
      var raw = new CustomAttribute { TypeName = entry.Type.Name };
      if (values.FixedArguments.Length > 0) {
        var ctor = FindConstructor(definition, entry);
        foreach (var handle in ctor.GetParameters()) {
          var parameter = definition.Reader.GetParameter(handle);
          if (parameter.SequenceNumber == 0)
            continue; // Return value.
          object value = values.FixedArguments[parameter.SequenceNumber - 1].Value;
          if (value != null) {
            var mapping = GetMapping(definition.Image, handle);
            string name = mapping?.Name ?? definition.Reader.GetString(parameter.Name);
            raw.Add(name, Convert.ToString(value, CultureInfo.InvariantCulture));
          }
        }
      }
      foreach (var arg in values.NamedArguments) {
        if (arg.Value == null)
          continue;
        foreach (var parent in chain) {
          var member = FindMember(parent, arg.Kind, arg.Name);
          if (member.IsNil || GetMapping(parent.Image, member) is not NodeAttributeAttribute mapping)
            continue;
          string name = string.IsNullOrEmpty(mapping.Name) ? arg.Name : mapping.Name;
          raw.Add(name, Convert.ToString(arg.Value, CultureInfo.InvariantCulture));
          break;
        }
      }
      result.Add(raw);
    }
    return result;
  }

  private NodeAttributeAttribute GetMapping(Image image, EntityHandle handle) =>
    (NodeAttributeAttribute)GetCustomAttribute(new Entity(image, handle), typeof(NodeAttributeAttribute), false);

  private static MethodDefinition FindConstructor(Entity type, AttributeEntry entry)
  {
    // Member references don't contain parameter names or NodeAttribute mappings.
    var parameters = entry.ParameterTypes().ToArray();
    foreach (var handle in type.Definition.GetMethods()) {
      var method = type.Reader.GetMethodDefinition(handle);
      if (type.Reader.StringComparer.Equals(method.Name, ".ctor") &&
          method.DecodeSignature(type.Image.Provider, null).ParameterTypes.Select(t => t.Name).SequenceEqual(parameters))
        return method;
    }
    throw new MissingMethodException(entry.Type.Name, ".ctor");
  }

  private static EntityHandle FindMember(Entity parent, CustomAttributeNamedArgumentKind kind, string name)
  {
    if (kind == CustomAttributeNamedArgumentKind.Property) {
      foreach (var handle in parent.Definition.GetProperties())
        if (parent.Reader.StringComparer.Equals(parent.Reader.GetPropertyDefinition(handle).Name, name))
          return handle;
    } else {
      foreach (var handle in parent.Definition.GetFields())
        if (parent.Reader.StringComparer.Equals(parent.Reader.GetFieldDefinition(handle).Name, name))
          return handle;
    }
    return default;
  }
}
