using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Lite.Addins;
using Lite.Addins.Database;
using NUnit.Framework;

namespace UnitTests;

[TestFixture]
public class MetadataReflectorTests
{
  private AddinFileSystemExtension _files;
  private IAssemblyReflector _reader;
  private object _assembly;
  private static string Location => typeof(MetadataReflectorTests).Assembly.Location;

  [SetUp]
  public void Open()
  {
    _files = new AddinFileSystemExtension();
    _reader = _files.GetReflectorForFile(new AssemblyIndex(), Location);
    _assembly = _reader.LoadAssembly(Location);
  }

  [TearDown]
  public void Close() => _files.CleanupReflector();

  private object Definition<T>() => _reader.GetType(_assembly, typeof(T).FullName);

  [Test]
  public void ReadsEmbeddedManifestWithoutHoldingTheImageOpen()
  {
    Assert.That(_reader.GetResourceNames(_assembly), Does.Contain("TestManifest2.xml"));
    using var resource = _reader.GetResourceStream(_assembly, "TestManifest2.xml");
    _reader.UnloadAssembly(_assembly);
    Assert.That(XDocument.Load(resource).Root.Element("Header").Element("Id").Value, Is.EqualTo("Core"));
    Assert.That(_reader.LoadAssembly(Location), Is.Not.SameAs(_assembly));
  }

  [Test]
  public void ResourceReadsAreIndependentAndRejectReplacementModules()
  {
    string file = Path.GetTempFileName();
    try
    {
      File.Copy(Location, file, true);
      var copy = _reader.LoadAssembly(file);
      using var first = _reader.GetResourceStream(copy, "TestManifest2.xml");
      using var second = _reader.GetResourceStream(copy, "TestManifest3.xml");
      Assert.That(first.CanWrite, Is.False);
      Assert.Throws<InvalidOperationException>(() => _reader.GetResourceStream(copy, "missing"));
      File.Copy(typeof(ExtensionNode).Assembly.Location, file, true);
      Assert.Throws<IOException>(() => _reader.GetResourceStream(copy, "TestManifest2.xml"));
      Assert.That(XDocument.Load(first).Root.Element("Header").Element("Id").Value, Is.EqualTo("Core"));
      Assert.That(XDocument.Load(second).Root.Attribute("id").Value, Is.EqualTo("Core"));
    }
    finally
    {
      File.Delete(file);
    }
  }

  [Test]
  public void DiscoveryFilterDoesNotRestrictPublicTypeEnumeration()
  {
    var all = _reader.GetAssemblyTypes(_assembly).Cast<object>().Select(_reader.GetTypeFullName).ToArray();
    var candidates = ((MetadataReflector)_reader).GetAssemblyTypes(_assembly, attributedOnly: true)
      .Cast<object>().Select(_reader.GetTypeFullName).ToArray();
    Assert.That(all, Does.Contain(typeof(UnannotatedHelper).FullName));
    Assert.That(candidates, Does.Not.Contain(typeof(UnannotatedHelper).FullName));
    Assert.That(candidates, Does.Contain(typeof(MetadataReflectorTests).FullName));
    Assert.That(candidates, Is.SubsetOf(all));
  }

  [Test]
  public void ResolvesReferencedBaseTypesAndInterfaces()
  {
    var reference = _reader.GetAssemblyReferences(_assembly).Cast<object>()
      .Select(r => _reader.LoadAssemblyFromReference(r))
      .First(a => a != null && _reader.GetAssemblyName(a) == "Lite.Addins");
    var parent = _reader.GetType(reference, typeof(ExtensionNode).FullName);
    Assert.That(_reader.TypeIsAssignableFrom(parent, Definition<ItemNode>()), Is.True);
    Assert.That(_reader.GetBaseTypeFullNameList(Definition<Derived>()), Does.Contain(typeof(IMarker).FullName));
    Assert.That(_reader.GetTypeAssemblyQualifiedName(Definition<Derived>()),
      Is.EqualTo(typeof(Derived).AssemblyQualifiedName));
  }

  [Test]
  public void DecodesTypeArgumentsAndInheritedNamedValues()
  {
    var node = Definition<Derived>();
    Assert.That(_reader.GetCustomAttribute(node, typeof(NodeAttributeAttribute), false), Is.Null);
    var attr = (NodeAttributeAttribute)_reader.GetCustomAttribute(node, typeof(NodeAttributeAttribute), true);
    Assert.That(attr.TypeName, Is.EqualTo(typeof(IMarker).AssemblyQualifiedName));
    Assert.That(attr.ContentType, Is.EqualTo(ContentType.Resource));
    var ext = (ExtensionAttribute)_reader.GetCustomAttribute(node, typeof(ExtensionAttribute), false);
    Assert.That(ext.TypeFullName, Is.EqualTo(typeof(IMarker).FullName));
    Assert.That(ext.Id, Is.EqualTo("extension"));
  }

  [Test]
  public void ReadsRawArgumentsWithoutExecutingCustomAttributeCode()
  {
    var raw = _reader.GetRawCustomAttributes(Definition<Derived>(), typeof(CustomExtensionAttribute), false).Single();
    Assert.That(raw.TypeName, Is.EqualTo(typeof(ProbeAttribute).FullName));
    Assert.That(raw["title"], Is.EqualTo("probe"));
    Assert.That(raw["count"], Is.EqualTo("3"));
    Assert.That(raw["id"], Is.EqualTo("inherited"));
    Assert.That(raw["code"], Is.EqualTo("42"));
  }

  [Test]
  public void ReadsFieldTypesAndNodeMappings()
  {
    var field = _reader.GetFields(Definition<ItemSetNode>()).Cast<object>()
      .Single(f => _reader.GetFieldName(f) == "Label");
    Assert.That(_reader.GetFieldTypeFullName(field), Is.EqualTo(typeof(string).AssemblyQualifiedName));

    var attr = (NodeAttributeAttribute)_reader.GetCustomAttribute(field, typeof(NodeAttributeAttribute), false);
    Assert.That(attr.Name, Is.EqualTo("label"));
    Assert.That(attr.Required, Is.True);
  }

  [Test]
  public void PreservesClosedGenericNamesAndArrayFields()
  {
    var node = Definition<GenericNode>();
    var attr = (NodeAttributeAttribute)_reader.GetCustomAttribute(node, typeof(NodeAttributeAttribute), false);
    Assert.That(Type.GetType(attr.TypeName, throwOnError: true), Is.EqualTo(typeof(List<IMarker>)));

    var field = _reader.GetFields(node).Cast<object>().Single();
    Assert.That(_reader.GetFieldTypeFullName(field), Is.EqualTo(typeof(IMarker[]).AssemblyQualifiedName));
    Assert.That(_reader.GetBaseTypeFullNameList(node), Does.Contain(typeof(IMarker).FullName));
  }

  [Test]
  public void NewScanGetsFreshMetadataAndLocator()
  {
    _files.CleanupReflector();
    var next = _files.GetReflectorForFile(new AssemblyIndex(), Location);
    Assert.That(next, Is.Not.SameAs(_reader));
    Assert.That(next.LoadAssembly(Location), Is.Not.SameAs(_assembly));
  }

  [Test]
  public void InvalidImageDoesNotPoisonCacheOrLockFile()
  {
    string file = Path.GetTempFileName();
    try
    {
      File.WriteAllText(file, "not a PE image");
      Assert.Throws<BadImageFormatException>(() => _reader.LoadAssembly(file));
      File.Copy(Location, file, true);
      var copy = _reader.LoadAssembly(file);
      using var exclusive = File.Open(file, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
      Assert.That(_reader.GetAssemblyName(copy), Is.EqualTo("UnitTests"));
    }
    finally
    {
      File.Delete(file);
    }
  }

  private interface IMarker
  { }

  private class GenericBase<T> : IMarker
  { }

  [NodeAttribute("items", typeof(List<IMarker>))]
  private class GenericNode : GenericBase<string>
  {
    public IMarker[] Items = Array.Empty<IMarker>();
  }

  [NodeAttribute("example", typeof(IMarker), ContentType = ContentType.Resource)]
  private class Parent : IMarker
  { }

  [Extension(Type = typeof(IMarker), Id = "extension")]
  [Probe("probe", Count = 3, Code = Code.Answer, Id = "inherited")]
  private class Derived : Parent
  { }

  private enum Code : byte
  { Answer = 42 }

  private sealed class ProbeAttribute : CustomExtensionAttribute
  {
    public ProbeAttribute([NodeAttribute("title")] string name) => throw new InvalidOperationException();

    public ProbeAttribute(int number) => throw new InvalidOperationException();

    [NodeAttribute("count")]
    public int Count;

    [NodeAttribute("code")]
    public Code Code { get; set; }
  }
}

internal sealed class UnannotatedHelper { }
