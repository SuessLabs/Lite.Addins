# Building

With the .NET 11 SDK installed, run `./build.ps1` from PowerShell or
`build.bat` on Windows. These will build the `Lite.Addins.slnx` in Release mode, run
the unit tests, and create local NuGet packages in `publish/`.

## Build Parameters

* Use `-PackageVersion 1.5.0.2` to override the version for one run
* Use `-Configuration Debug` for a debug build.

## Pull request checks

The **Lite.Addins unit tests** check runs when a pull request opens, reopens or
receives new commits. It builds the full solution, including the fixture add-ins,
and runs the unit tests on Windows without creating or publishing packages.
Run `./build.ps1 -SkipPack` locally to repeat the check.

Both GUI projects use [GtkSharp 3](https://github.com/gtksharp/gtksharp) and require the native GTK 3 runtime when launched; (_not, [GLibSharp's](https://github.com/glibsharp/gtksharp)_).
See the [GTK installation documentation](https://www.gtk.org/docs/installations/).
The Windows Forms sample targets `net10.0-windows` and runs on Windows.

## Publishing NuGet packages

GitHub Actions builds, tests, and publishes all packable projects to NuGet.org
when a pull request is merged into `develop`.

`Directory.Build.props` defines the base package version for local builds and
publishing. The publishing workflow adds its GitHub Actions run number to the
base revision during the build. For example, run 1 with base `1.5.1.13` uses
revision 14. Skipped runs can leave gaps, and reruns keep the same run number.
The workflow reads the merged commit and uses the calculated version for all
packages. Add a release label to the pull request before merging to publish a
stable version.

| Pull request label | Package version | Version change |
| --- | --- | --- |
| No release label   | `1.5.1.14-pre` | Increment revision |
| `release:revision` | `1.5.1.14`     | Increment revision and publish a stable version |
| `release:minor`    | `1.6.0.14`     | Increment minor and reset build |
| `release:major`    | `2.0.0.14`     | Increment major and reset minor and build |

When multiple release labels are present, `release:major` takes precedence over
`release:minor`, which takes precedence over `release:revision`. These labels
apply to that publish run. To start a new version series for future merges,
update the base version in `Directory.Build.props` in a pull request. To retry
publishing with the version already calculated, rerun the failed publish job.
