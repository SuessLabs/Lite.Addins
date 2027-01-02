[CmdletBinding()]
param(
  [ValidateSet('Release', 'Debug')]
  [string] $Configuration = 'Release',
  [string] $PackageVersion,
  [switch] $SkipPack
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

  Invoke-DotNetBuildStep build Lite.Addins.slnx @options
  Invoke-DotNetBuildStep test tests/UnitTests/UnitTests.csproj --no-build @options

  if (!$SkipPack) {
    Invoke-DotNetBuildStep pack Lite.Addins.slnx --no-build @options
    Write-Host "Local packages created in $(Join-Path $PSScriptRoot 'publish')"
  }
}
finally {
  Pop-Location
}
