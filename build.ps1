[CmdletBinding()]
param(
  [ValidateSet('Release', 'Debug')]
  [string] $Configuration = 'Release',
  [string] $PackageVersion
)

$ErrorActionPreference = 'Stop'

function Invoke-DotNetBuildStep {
  Write-Host "dotnet $args"
  & dotnet @args
  if ($LASTEXITCODE -ne 0) {
    throw "dotnet $($args[0]) failed with exit code $LASTEXITCODE."
  }
}

Push-Location -LiteralPath $PSScriptRoot
try {
  $options = @('--configuration', $Configuration, '--verbosity', 'minimal', '-m:1')
  if ($PackageVersion) {
    $options += "-p:PackageVersion=$PackageVersion"
  }

  Invoke-DotNetBuildStep build Lite.Addins.sln @options
  foreach ($sample in Get-ChildItem -Path 'Samples/*/*.sln' -File) {
    Invoke-DotNetBuildStep build $sample.FullName @options
  }
  Invoke-DotNetBuildStep test Test/UnitTests/UnitTests.csproj --no-build @options

  $output = Join-Path $PSScriptRoot 'bin/packages'
  Invoke-DotNetBuildStep pack Lite.Addins.sln --no-build "-p:PackageOutputPath=$output" @options
  Write-Host "Local packages created in $output"
}
finally {
  Pop-Location
}
