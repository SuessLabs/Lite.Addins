# Building

With the .NET 11 SDK installed, run `./build.ps1` from PowerShell or
`build.bat` on Windows. These will build the `Lite.Addins.slnx` in Release mode, run
the unit tests, and create local NuGet packages in `publish/`.

## Build Parameters

* Use `-PackageVersion 1.5.0.2` to override the version for one run
* Use `-Configuration Debug` for a debug build.

To build and test without creating packages, run these commands.

* Run `dotnet build Lite.Addins.slnx`.
* Run the tests with `dotnet test tests/UnitTests/UnitTests.csproj --no-build` after building the solution
  * Also builds the add-ins used by the tests.

Both GUI projects use [GtkSharp 3](https://github.com/gtksharp/gtksharp) and require the native GTK 3 runtime when launched; (_not, [GLibSharp's](https://github.com/glibsharp/gtksharp)_).
See the [GTK installation documentation](https://www.gtk.org/docs/installations/).
The Windows Forms sample targets `net10.0-windows` and runs on Windows.

## Publishing NuGet packages

GitHub Actions builds, tests, and publishes all packable projects to NuGet.org
when a pull request is merged into `develop`.
The `develop` branch rules must allow the workflow's `GITHUB_TOKEN` to push the
version commit to `Directory.Packages.props`.

Every merge increments `Revision` in `Major.Minor.Build.Revision`. Add one of
the release labels to the pull request before merging to publish a stable version.
From `1.5.1.13`, the next package version would be:

| Pull request label | Package version | Version change |
| --- | --- | --- |
| No release label   | `1.5.1.14-pre` | Increment revision |
| `release:revision` | `1.5.1.14`     | Increment revision and publish a stable version |
| `release:minor`    | `1.6.0.14`     | Increment minor and reset build |
| `release:major`    | `2.0.0.14`     | Increment major and reset minor and build |

When multiple release labels are present, `release:major` takes precedence over
`release:minor`, which takes precedence over `release:revision`. The committed
version has four numeric components. The workflow adds `-pre` when packing a
prerelease. Rerun a failed workflow to retry publishing the same version.
