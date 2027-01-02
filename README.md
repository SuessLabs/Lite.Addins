# Lite.Addins

[Lite.Addins](https://github.com/SuessLabs/Lite.Addins) is a lightweight framework for creating extensible .NET applications and libraries through a flexible add-in architecture. _AKA: Plugins, Extensions, etc._

![Lite.Addins NuGet package icon](docs/Lite.Addins-logo.png)

Redesigned for modern cross-platform .NET, **Lite.Addins** supports a wide range of applications,
from simple extension requirements to complex add-in architectures. It is
integrated with the [Zero IDE](https://github.com/SuessLabs/Zero.Ide)
for the _Zero programming language_.

## Packages

List of NuGet package releases

| Package | Latest | Pre-Releases |
| -- | -- | -- |
| Lite.Addins | ![NuGet Version](https://img.shields.io/nuget/v/Lite.Addins?label=latest) | ![NuGet Version](https://img.shields.io/nuget/vpre/Lite.Addins?label=-pre&color=orange) |
| Lite.Addins.UtilTool | ![NuGet Version](https://img.shields.io/nuget/v/Lite.Addins.UtilTool?label=latest) | ![NuGet Version](https://img.shields.io/nuget/vpre/Lite.Addins.UtilTool?label=-pre&color=orange) |
| Lite.Addins.Setup | ![NuGet Version](https://img.shields.io/nuget/v/Lite.Addins.Setup?label=latest) | ![NuGet Version](https://img.shields.io/nuget/vpre/Lite.Addins.Setup?label=-pre&color=orange) |
| Lite.Addins.Gui | ![NuGet Version](https://img.shields.io/nuget/v/Lite.Addins.Gui?label=latest) | ![NuGet Version](https://img.shields.io/nuget/vpre/Lite.Addins.Gui?label=-pre&color=orange) |
| Lite.Addins.GuiGtk3 | ![NuGet Version](https://img.shields.io/nuget/v/Lite.Addins.GuiGtk3?label=latest) | ![NuGet Version](https://img.shields.io/nuget/vpre/Lite.Addins.GuiGtk3?label=-pre&color=orange) |

_As of v1.5.1.x, the [Lite.Addins.CecilReflector](https://www.nuget.org/packages/Lite.Addins.CecilReflector) package has been deprecated. Lite.Addins no longer requires 3rd-party Mono.Cecil. Fully independenty now!_

## Features

The main features of [Lite.Addins](https://github.com/SuessLabs/Lite.Addins) are:

* Support for add-in hierarchies, where add-ins may depend on other add-ins.
* Lazy loading of add-ins.
* Dynamic activation / deactivation of add-ins at run time.
* Provides an API for accessing to add-in descriptions, which will allow building development and documentation tools for handling add-ins.
* Supports descriptions of add-ins using custom attributes (_for simple and common extensions_) or using an xml manifest (for more complex extensibility needs).
* Allows sharing add-in registries between applications, and defining arbitrary add-in locations.
* Allows implementing extensible libraries.
* Supports add-in localization.
* In addition to the basic add-in engine, it provides a Setup library to be used by applications which want to offer basic add-in management features to users, such as enabling/disabling add-ins, or installing add-ins from on-line repositories.

## NuGet Packages

Install the core package in the host project. It includes add-in discovery
for .NET 8, 10 and 11.

```powershell
dotnet add package Lite.Addins
```

* `Lite.Addins.Setup` manages add-in packages and repositories.
* `Lite.Addins.Gui` and `Lite.Addins.GuiGtk3` provide GTK interfaces.

### Upgrading an existing host

Lite.Addins reads attributes and embedded manifests with `System.Reflection.Metadata`
before loading add-ins for activation, unlike its predicessor which used Mono.Cecil.
Existing add-in declarations and `IAssemblyReflector` implementations can stay in place.
_If your own code uses Mono.Cecil directly, declare that dependency separately._

Only scan and run add-ins you trust. `Metadata` inspection does not sandbox add-ins.

## Manage add-ins with `addin-util`

`addin-util` is a .NET command-line tool for packaging, installing and listing
add-ins. After running `build.ps1`, try it on the HelloWorld example from the repository root.

```powershell
dotnet tool install --global Lite.Addins.UtilTool --source ./publish
addin-util --help
addin-util pack ./examples/HelloWorld/bin/HelloWorldAddin.dll
```

See the [wiki guide to packaging, installing and listing add-ins](https://github.com/SuessLabs/Lite.Addins/wiki/Creating-and-Managing-Add-in-Packages).

## Publish packages from a separate release host

The two-argument `BuildRepository` keeps relative package links. To point at public release assets, supply a callback that maps each local archive to its HTTPS URL. Return `null` for any archive that should keep its relative link.

```csharp
var release = new Uri("https://github.com/owner/project/releases/download/v1.0.0/");
setup.BuildRepository(monitor, stagingDirectory,
  file => new Uri(release, Uri.EscapeDataString(Path.GetFileName(file))));
```

Build from the exact release files. The builder records their SHA-256 digests in the `PackageSha256` header property. For externally hosted archives, publish the generated indexes and support files and omit the corresponding `.mpack` files.

The installer verifies supplied checksums before extraction. Legacy repositories without checksums still work. Clients that download packages themselves can call `PackageIntegrity.Verify(path, entry.Addin, requireChecksum: true)` before opening an archive to require a digest from a trusted feed.

## Create an extension point and an add-in

In a console host, mark an interface with `[TypeExtensionPoint]` to define
an endpoint for commands. The host discovers and runs each implementation.

```csharp
using Lite.Addins;

[assembly: AddinRoot("HelloWorld", "1.0")]

AddinManager.Initialize();
AddinManager.Registry.Update(null);
foreach (ICommand command in AddinManager.GetExtensionObjects(typeof(ICommand)))
  command.Run();

[TypeExtensionPoint]
public interface ICommand
{
  void Run();
}
```

In a separate class library, reference the host project and `Lite.Addins`.
Match the host ID and version in `[AddinDependency]`, then mark the
implementation with `[Extension]`.

```csharp
using System;
using Lite.Addins;

[assembly: Addin]
[assembly: AddinDependency("HelloWorld", "1.0")]

[Extension]
public class HelloCommand : ICommand
{
  public void Run() => Console.WriteLine("Hello World!");
}
```

Copy the add-in DLL beside the host executable and run the host. It prints
`Hello World!`. See [examples/HelloWorld](examples/HelloWorld) for both projects.

## Building

With the .NET 11 SDK installed, run `./build.ps1` from PowerShell or
`build.bat` on Windows. These will build the `Lite.Addins.slnx` in Release mode, run
the unit tests, and create local NuGet packages in `publish/`.

Read [building](Building.md) documentation for more information

## Documentation

Extensive documentation is available in this project's [wiki](https://github.com/SuessLabs/Lite.Addins/wiki).

## License and Attribution

New Lite.Addins contributions are licensed under the [Apache License 2.0](LICENSE).

### Original Framework Attribution

Lite.Addins is a hard-fork deriving from [Mono.Addins](https://github.com/mono/mono-addins),
enhancing its core to evolve it for speed and next-generation software extensibility.

Inherited code and documentation remain subject to their original
[license](THIRD-PARTY-NOTICES.txt), except where individual source files specify
other terms.
