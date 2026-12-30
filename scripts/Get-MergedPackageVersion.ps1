$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$mergeCommit = $env:GITHUB_SHA

# Match the merge SHA so an ordinary push of commits from an older PR is skipped.
for ($attempt = 1; $attempt -le 3; $attempt++) {
  $pullRequests = gh api --paginate --jq '.[]' "repos/$env:GITHUB_REPOSITORY/commits/$mergeCommit/pulls"
  $pullRequest = $pullRequests | ForEach-Object { ConvertFrom-Json -InputObject $_ } | Where-Object {
    $_.merged_at -and $_.base.ref -eq 'develop' -and $_.merge_commit_sha -eq $mergeCommit
  } | Select-Object -First 1

  if ($pullRequest) {
    break
  }

  if ($attempt -lt 3) {
    Start-Sleep -Seconds 5
  }
}

if (!$pullRequest) {
  Write-Host "No merged pull request into develop matches $mergeCommit."
  return
}

[xml] $props = Get-Content -Raw -LiteralPath Directory.Build.props
$baseVersion = $props.SelectSingleNode('/Project/PropertyGroup/LiteAddinsPackageVersion').InnerText
if ($baseVersion -notmatch '^[0-9]+(?:\.[0-9]+){3}$') {
  throw 'Expected a four-part LiteAddinsPackageVersion in Directory.Build.props.'
}

$current = [version] $baseVersion
$runNumber = [int] $env:GITHUB_RUN_NUMBER
if ($runNumber -lt 1) {
  throw 'Expected a positive GITHUB_RUN_NUMBER.'
}

# The run number increases for each new run and stays the same on reruns.
$revision = $current.Revision + $runNumber
$labels = $pullRequest.labels.name

if ($labels -contains 'release:major')
{
  $packageVersion = "$($current.Major + 1).0.0.$revision"
}
elseif ($labels -contains 'release:minor')
{
  $packageVersion = "$($current.Major).$($current.Minor + 1).0.$revision"
}
else
{
  $packageVersion = "$($current.Major).$($current.Minor).$($current.Build).$revision"
  if ($labels -notcontains 'release:revision') {
    $packageVersion += '-pre'
  }
}

Write-Host "Package version $packageVersion for PR #$($pullRequest.number) at $mergeCommit"
Add-Content -LiteralPath $env:GITHUB_OUTPUT -Value "package-version=$packageVersion"
