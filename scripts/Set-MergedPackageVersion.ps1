$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true

$mergeCommit = $env:GITHUB_SHA
$branch = 'refs/heads/develop'
$remoteBranch = 'refs/remotes/origin/develop'
$propsPath = 'Directory.Packages.props'
$versionElement = [regex] '<LiteAddinsPackageVersion>([0-9]+(?:\.[0-9]+){3})</LiteAddinsPackageVersion>'
$mergeTrailer = "Lite-Addins-Merge: $mergeCommit"

function Write-PackageVersion([string] $PackageVersion) {
  Write-Host "Package version $PackageVersion for $mergeCommit"
  Add-Content -LiteralPath $env:GITHUB_OUTPUT -Value "package-version=$PackageVersion"
}

# A branch push has write permissions even when the merged PR came from a fork.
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

$labels = $pullRequest.labels.name
for ($attempt = 1; $attempt -le 5; $attempt++) {
  git fetch --no-tags origin "${branch}:${remoteBranch}"

  # A rerun reuses the recorded version, including its original release suffix.
  $record = git log -1 --format='%h%n%(trailers:key=Lite-Addins-Package-Version,valueonly,separator=)' --grep="^$mergeTrailer$" $remoteBranch -- $propsPath
  if ($record) {
    $recordedVersion = $record[1]
    if ($recordedVersion -notmatch '^[0-9]+(?:\.[0-9]+){3}(?:-pre)?$') {
      throw "Invalid package version recorded in commit $($record[0])."
    }
    Write-PackageVersion $recordedVersion
    return
  }

  git merge-base --is-ancestor $mergeCommit $remoteBranch
  git checkout --detach $remoteBranch
  $props = Get-Content -Raw -LiteralPath $propsPath
  $match = $versionElement.Matches($props)
  if ($match.Count -ne 1) {
    throw "Expected one four-part LiteAddinsPackageVersion in $propsPath."
  }

  $current = [version] $match[0].Groups[1].Value
  $revision = $current.Revision + 1
  $suffix = ''

  # Auto-versioning based on GitHub label
  if ($labels -contains 'release:major')
  {
    $next = "$($current.Major + 1).0.0.$revision"
  }
  elseif ($labels -contains 'release:minor')
  {
    $next = "$($current.Major).$($current.Minor + 1).0.$revision"
  }
  else
  {
    $next = "$($current.Major).$($current.Minor).$($current.Build).$revision"
    if ($labels -notcontains 'release:revision')
    {
      $suffix = '-pre'
    }
  }

  $packageVersion = "$next$suffix"

  $newProps = $versionElement.Replace($props, "<LiteAddinsPackageVersion>$next</LiteAddinsPackageVersion>")
  Set-Content -LiteralPath $propsPath -Value $newProps -NoNewline
  git add -- $propsPath
  git -c 'user.name=github-actions[bot]' -c 'user.email=41898282+github-actions[bot]@users.noreply.github.com' commit `
    -m "Bump package version to $next for PR #$($pullRequest.number)" `
    -m "$mergeTrailer`nLite-Addins-Package-Version: $packageVersion"

  # A PR may land between fetch and push. Retry against the new branch tip.
  $base = git rev-parse $remoteBranch
  $PSNativeCommandUseErrorActionPreference = $false
  git push origin "HEAD:$branch"
  $pushed = $LASTEXITCODE -eq 0
  $PSNativeCommandUseErrorActionPreference = $true

  if ($pushed) {
    Write-PackageVersion $packageVersion
    return
  }

  git fetch --no-tags origin "${branch}:${remoteBranch}"
  if ((git rev-parse $remoteBranch) -eq $base) {
    throw 'Could not push the version commit. Check the develop branch rules and workflow token permissions.'
  }
}

throw 'Could not record a version after five attempts because develop kept advancing.'
