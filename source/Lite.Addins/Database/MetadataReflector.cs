// SPDX-License-Identifier: Apache-2.0
using System;
using System.Buffers.Binary;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

namespace Lite.Addins.Database;

// Handles are scoped to one metadata image. Never load a scanned assembly into the runtime.
internal sealed partial class MetadataReflector : IAssemblyReflector, IDisposable
{
  private readonly Dictionary<string, Image> _images = new();
  private IAssemblyLocator _locator;

  private readonly record struct Entity(Image Image, EntityHandle Handle)
  {
    public MetadataReader Reader => Image.Reader;
    public TypeDefinition Definition => Reader.GetTypeDefinition((TypeDefinitionHandle)Handle);
    public FieldDefinition Field => Reader.GetFieldDefinition((FieldDefinitionHandle)Handle);
  }

  private sealed class Image : IDisposable
  {
    public readonly string Path;
    private readonly PEReader _pe;
    public readonly MetadataReader Reader;
    public readonly string Name;
    public readonly string FullName;
    public readonly SignatureProvider Provider;
    public readonly Entity Assembly;
    private Dictionary<string, TypeDefinitionHandle> _types;

    public Image(string path, MetadataReflector owner)
    {
      Path = path;
      // Snapshot only metadata so large embedded payloads stay off the scan path.
      using var input = File.OpenRead(path);
      _pe = new PEReader(input, PEStreamOptions.PrefetchMetadata);
      try
      {
        if (!_pe.HasMetadata)
          throw new BadImageFormatException("Missing managed metadata.", path);
        Reader = _pe.GetMetadataReader();
        if (!Reader.IsAssembly)
          throw new BadImageFormatException("Expected a managed assembly.", path);
        var identity = Reader.GetAssemblyDefinition().GetAssemblyName();
        Name = identity.Name;
        FullName = identity.FullName;
        Assembly = new Entity(this, MetadataTokens.EntityHandle(TableIndex.Assembly, 1));
        Provider = new SignatureProvider(owner, this);
      }
      catch
      {
        _pe.Dispose();
        throw;
      }
    }

    public Entity? Find(string name)
    {
      _types ??= Reader.TypeDefinitions.ToDictionary(h => Provider.GetName(h), h => h);
      return _types.TryGetValue(name, out var handle) ? new Entity(this, handle) : null;
    }

    public void Dispose() => _pe.Dispose();
  }

  public void Initialize(IAssemblyLocator locator) => _locator = locator;

  private Image Open(string file)
  {
    string path = Path.GetFullPath(file);
    if (!_images.TryGetValue(path, out var image))
    {
      image = new Image(path, this);
      _images.Add(path, image);
    }

    return image;
  }

  public object LoadAssembly(string file) => Open(file);

  public void UnloadAssembly(object assembly)
  {
    var image = (Image)assembly;
    // The scanner keeps the core image as a lookup root for the entire scan.
    if (image.Path == typeof(MetadataReflector).Assembly.Location)
      return;

    if (_images.TryGetValue(image.Path, out var current) && current == image)
    {
      _images.Remove(image.Path);
      image.Dispose();
    }
  }

  public void Dispose()
  {
    foreach (var image in _images.Values)
      image.Dispose();

    _images.Clear();
  }

  public string GetAssemblyName(object assembly) => ((Image)assembly).Name;

  public IEnumerable GetAssemblyReferences(object asm)
  {
    var reader = ((Image)asm).Reader;
    foreach (var handle in reader.AssemblyReferences)
      yield return reader.GetAssemblyReference(handle).GetAssemblyName().FullName;
  }

  private Image Resolve(string identity)
  {
    if (identity == typeof(MetadataReflector).Assembly.FullName)
      return Open(typeof(MetadataReflector).Assembly.Location);

    string file = _locator?.GetAssemblyLocation(identity);
    if (file == null)
    {
      string name = new AssemblyName(identity).Name;
      foreach (string dir in (Environment.GetEnvironmentVariable("LITE_ADDINS_RESOLVER_PATH") ?? "")
          .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
      {
        string candidate = Path.Combine(dir, name + ".dll");
        if (File.Exists(candidate))
        {
          file = candidate;
          break;
        }
      }
    }

    if (file == null)
      return null;

    try
    {
      return Open(file);
    }
    catch (Exception ex) when (ex is IOException or BadImageFormatException or UnauthorizedAccessException)
    {
      // A missing or native optional dependency need not prevent scanning other extensions.
      return null;
    }
  }

  public object LoadAssemblyFromReference(object asmReference)
  {
    var image = Resolve((string)asmReference);
    if (image == null || image.Name == "Lite.Addins")
      return image;

    return image.Reader.AssemblyReferences.Any(h => image.Reader.StringComparer.Equals(
      image.Reader.GetAssemblyReference(h).Name, "Lite.Addins")) ? image : null;
  }

  private static IEnumerable<ManifestResource> Embedded(Image image)
  {
    foreach (var handle in image.Reader.ManifestResources)
    {
      var resource = image.Reader.GetManifestResource(handle);
      if (resource.Implementation.IsNil)
        yield return resource;
    }
  }

  public string[] GetResourceNames(object asm)
  {
    var image = (Image)asm;
    return Embedded(image).Select(r => image.Reader.GetString(r.Name)).ToArray();
  }

  public Stream GetResourceStream(object asm, string resourceName)
  {
    var image = (Image)asm;
    foreach (var resource in Embedded(image))
    {
      if (!image.Reader.StringComparer.Equals(resource.Name, resourceName))
        continue;

      // Reopen only while copying this resource. Never mix a replacement module
      // with offsets from the previous scan, or keep a file lock on the result.
      using var input = File.OpenRead(image.Path);
      using var pe = new PEReader(input, PEStreamOptions.LeaveOpen);
      var reader = pe.GetMetadataReader();
      if (reader.GetGuid(reader.GetModuleDefinition().Mvid) !=
          image.Reader.GetGuid(image.Reader.GetModuleDefinition().Mvid))
        throw new IOException("Assembly changed during discovery: " + image.Path);

      var headers = pe.PEHeaders;
      var directory = headers.CorHeader.ResourcesDirectory;
      if (directory.Size < sizeof(int) || resource.Offset > directory.Size - sizeof(int) ||
          !headers.TryGetDirectoryOffset(directory, out int start) ||
          start < 0 || directory.Size > input.Length - start)
        throw new BadImageFormatException("Invalid managed resource offset.");

      var section = headers.SectionHeaders[headers.GetContainingSectionIndex(directory.RelativeVirtualAddress)];
      if (directory.Size > Math.Min(section.SizeOfRawData, section.VirtualSize) -
          (directory.RelativeVirtualAddress - section.VirtualAddress))
        throw new BadImageFormatException("Invalid managed resource directory.");

      input.Position = start + resource.Offset;
      Span<byte> prefix = stackalloc byte[sizeof(int)];
      input.ReadExactly(prefix);
      int length = BinaryPrimitives.ReadInt32LittleEndian(prefix);
      if (length < 0 || length > directory.Size - resource.Offset - sizeof(int))
        throw new BadImageFormatException("Invalid managed resource length.");

      var bytes = new byte[length];
      input.ReadExactly(bytes);
      return new MemoryStream(bytes, writable: false);
    }

    throw new InvalidOperationException("Resource not found: " + resourceName);
  }

  public IEnumerable GetAssemblyTypes(object asm) => GetAssemblyTypes(asm, attributedOnly: false);

  internal IEnumerable GetAssemblyTypes(object asm, bool attributedOnly)
  {
    var image = (Image)asm;
    foreach (var handle in image.Reader.TypeDefinitions)
    {
      var type = image.Reader.GetTypeDefinition(handle);
      if (!type.IsNested && (!attributedOnly || type.GetCustomAttributes().Count != 0))
        yield return new Entity(image, handle);
    }
  }

  public object GetType(object asm, string typeName) => ((Image)asm).Find(typeName);

  public string GetTypeName(object type)
  {
    var entity = (Entity)type;
    return entity.Reader.GetString(entity.Definition.Name);
  }

  public string GetTypeFullName(object type)
  {
    var entity = (Entity)type;
    return entity.Image.Provider.Describe(entity.Handle).Name;
  }

  public string GetTypeAssemblyQualifiedName(object type) =>
    GetTypeFullName(type) + ", " + ((Entity)type).Image.FullName;

  private Entity? Find(Image image, TypeName type)
  {
    if (type.Assembly != image.FullName)
      image = Resolve(type.Assembly);
    return image?.Find(type.DefinitionName ?? type.Name);
  }

  private IEnumerable<Entity> Hierarchy(Entity current)
  {
    HashSet<Entity> seen = null;
    while (true)
    {
      yield return current;
      if (current.Handle.Kind != HandleKind.TypeDefinition || current.Definition.BaseType.IsNil)
        yield break;

      var parent = current.Image.Provider.Describe(current.Definition.BaseType);
      if (parent.Name == "System.Object" || Find(current.Image, parent) is not Entity next)
        yield break;

      seen ??= new HashSet<Entity> { current };
      if (!seen.Add(next))
        yield break;
      current = next;
    }
  }

  public IEnumerable GetBaseTypeFullNameList(object type)
  {
    var names = new List<string>();
    var visited = new HashSet<string> { GetTypeFullName(type), "System.Object" };
    void Visit(Entity current)
    {
      void Add(EntityHandle handle)
      {
        if (handle.IsNil)
          return;

        var parent = current.Image.Provider.Describe(handle);
        if (!visited.Add(parent.Name))
          return;

        names.Add(parent.Name);
        if (Find(current.Image, parent) is Entity next)
          Visit(next);
      }

      Add(current.Definition.BaseType);
      foreach (var handle in current.Definition.GetInterfaceImplementations())
        Add(current.Reader.GetInterfaceImplementation(handle).Interface);
    }

    Visit((Entity)type);
    return names;
  }

  public bool TypeIsAssignableFrom(object baseType, object type) =>
    GetBaseTypeFullNameList(type).Cast<string>().Contains(GetTypeFullName(baseType));

  public IEnumerable GetFields(object type)
  {
    var entity = (Entity)type;
    foreach (var field in entity.Definition.GetFields())
      yield return new Entity(entity.Image, field);
  }

  public string GetFieldName(object field)
  {
    var entity = (Entity)field;
    return entity.Reader.GetString(entity.Field.Name);
  }

  public string GetFieldTypeFullName(object field)
  {
    var entity = (Entity)field;
    return entity.Field.DecodeSignature(entity.Image.Provider, null).QualifiedName;
  }
}
