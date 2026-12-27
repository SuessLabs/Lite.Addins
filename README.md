[Lite.Addins](https://github.com/SuessLabs/Lite.Addins) is a lightweight
framework for creating extensible .NET applications and libraries through
a flexible add-in architecture.

Redesigned for modern .NET, Lite.Addins supports a wide range of applications,
from simple extension requirements to complex add-in architectures. It is
integrated with the [ZeroIDE](https://github.com/SuessLabs/Zero.Ide)
for the _Zero programming language_.

The main features of [Lite.Addins](https://github.com/SuessLabs/Lite.Addins) are:

* Supports descriptions of add-ins using custom attributes (for simple and common extensions) or using an xml manifest (for more complex extensibility needs).
* Support for add-in hierarchies, where add-ins may depend on other add-ins.
* Lazy loading of add-ins.
* Provides an API for accessing to add-in descriptions, which will allow building development and documentation tools for handling add-ins.
* Dynamic activation / deactivation of add-ins at run time.
* Allows sharing add-in registries between applications, and defining arbitrary add-in locations.
* Allows implementing extensible libraries.
* Supports add-in localization.
* In addition to the basic add-in engine, it provides a Setup library to be used by applications which want to offer basic add-in management features to users, such as enabling/disabling add-ins, or installing add-ins from on-line repositories.

## License and Attribution

New Lite.Addins contributions are licensed under the
[Apache License 2.0](LICENSE), including the replacement GTK GUI icons.

### Original Framework Attribution

Lite.Addins is a hard-fork deriving from [Mono.Addins](https://github.com/mono/mono-addins),
enhancing its core to evolve it for speed and next-generation software extensibility.

Inherited code and documentation remain subject to their original
[MIT license](COPYING), except where individual source files specify
other terms.

## Building

* Install the .NET 10 SDK
* Run `dotnet build Lite.Addins.sln`.
* Run the tests with `dotnet test Test/UnitTests/UnitTests.csproj --no-build` after building the solution
  * Also builds the add-ins used by the tests.

Both GUI projects use [GtkSharp 3](https://github.com/gtksharp/gtksharp) and require the native GTK 3 runtime when launched; (_not, [GLibSharp's](https://github.com/glibsharp/gtksharp)_).
See the [GTK installation documentation](https://www.gtk.org/docs/installations/).
The Windows Forms sample targets `net10.0-windows` and runs on Windows.

Applications that reference `Lite.Addins` directly also need
`Lite.Addins.CecilReflector` to scan add-ins.

## Documentation

Extensive documentation is available in this project's [wiki](https://github.com/SuessLabs/Lite.Addins/wiki).
