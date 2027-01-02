using System;
using System.IO;
using System.Linq;
using Lite.Addins;
using Lite.Addins.Setup;
using NUnit.Framework;

namespace UnitTests;

/// <summary>Exercises external package metadata and verification with a private repository.</summary>
[TestFixture]
public class TestPackageIntegrity
{
  /// <summary>Confirms external URL and digest round trips, including incremental rebuilds.</summary>
  [Test]
  public void ExternalRepository()
  {
    const string url = "https://example.org/releases/Sample.mpack";
    var root = Directory.CreateTempSubdirectory();
    try
    {
      using var registry = new AddinRegistry(root.FullName);
      var setup = new SetupService(registry);
      var monitor = new ConsoleProgressStatus(0);
      var folder = root.CreateSubdirectory("feed").FullName;
      var manifest = Path.Combine(root.FullName, "Sample.addin.xml");
      File.WriteAllText(manifest, """<Addin id="Sample" version="1.0" />""");
      var file = setup.BuildPackage(monitor, folder, manifest).Single();
      setup.BuildRepository(monitor, folder, _ => new Uri(url));
      setup.BuildRepository(monitor, folder, _ => new Uri(url));
      var feed = new Uri(Path.Combine(folder, "main.mrep")).AbsoluteUri;
      setup.Repositories.RegisterRepository(monitor, feed, true);
      var entry = setup.Repositories.GetAvailableAddins(feed).Single();
      Assert.That(entry.Url, Is.EqualTo(url));
      PackageIntegrity.Verify(file, entry.Addin, true);
      File.AppendAllText(file, "changed");
      Assert.Throws<InvalidDataException>(() => PackageIntegrity.Verify(file, entry.Addin));
      File.Delete(file);
      setup.BuildRepository(monitor, folder, _ => new Uri(url));
      Assert.That(File.ReadAllText(Path.Combine(folder, "root.mrep")), Does.Not.Contain(url));
    }
    finally
    {
      root.Delete(true);
    }
  }

  /// <summary>Only missing checksums in legacy feeds can skip verification.</summary>
  [Test]
  public void LegacyAndMalformedMetadata()
  {
    var header = new Lite.Addins.Setup.AddinInfo();
    PackageIntegrity.Verify("unused", header);
    Assert.Throws<InvalidDataException>(() => PackageIntegrity.Verify("unused", header, true));
    header.Properties.SetPropertyValue(PackageIntegrity.Sha256Property, "invalid");
    Assert.Throws<InvalidDataException>(() => PackageIntegrity.Verify("unused", header));
  }
}
