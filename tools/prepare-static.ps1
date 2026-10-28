# Shared admission for worktree preparation and local commands. The engine reader owns format versions.
function Import-PinnedStaticData {
  param([string]$RepositoryRoot, [string]$Dotnet)
  $lock = Get-Content (Join-Path $RepositoryRoot 'data/source-lock.json') -Raw | ConvertFrom-Json
  $zip = $env:NENGINE_SDE_ZIP
  if (!$zip) { $zip = Join-Path $RepositoryRoot ".cache/sde/$(Split-Path $lock.sourceUrl -Leaf)" }
  if (!(Test-Path -LiteralPath $zip)) {
    New-Item -ItemType Directory -Force (Split-Path $zip) | Out-Null
    Invoke-WebRequest $lock.sourceUrl -OutFile "$zip.part"
    Move-Item -LiteralPath "$zip.part" $zip -Force
  }
  if ((Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLower() -ne $lock.sha256) {
    throw "SDE zip sha256 does not match data/source-lock.json: $zip"
  }
  $out = Join-Path $RepositoryRoot ".cache/static/$($lock.buildNumber).bin"
  $compilerOptions = @('-p:UseSharedCompilation=false')
  if ($env:GITHUB_ACTIONS -eq 'true' -and $env:NENGINE_CI_SCRATCH_ROOT) {
    . (Join-Path $PSScriptRoot 'ci-compiler.ps1')
    $compiler = Get-CiRunCompiler ([IO.Path]::GetTempPath())
    if ([IO.Path]::GetFullPath($Dotnet) -ne $compiler.Dotnet) { throw 'CI compiler SDK mismatch.' }
    $compilerOptions = @('-p:UseSharedCompilation=true', "-p:SharedCompilationId=$($compiler.Pipe)")
  }
  # CI's implicit build uses a private pipe that success cleanup can close without touching other sessions.
  & $Dotnet run --project tools/NEngine.DataTool -c Release @compilerOptions `
    -- import $zip $lock.buildNumber $out
  if ($LASTEXITCODE -ne 0) { throw "Static import failed (exit $LASTEXITCODE)." }
  Copy-Item -LiteralPath $out (Join-Path $RepositoryRoot '.cache/static/current.bin') -Force
  # A manual re-import also makes the new library the selected one for subsequent commands.
  Remove-Item Env:NENGINE_STATIC -ErrorAction SilentlyContinue
}

function Initialize-StaticData {
  param([string]$RepositoryRoot, [string]$Dotnet, [switch]$RequireBuildCache)
  & $Dotnet build tools/NEngine.DataTool -c Release -m:1 --nologo -v:q `
    -p:RestoreLockedMode=true -p:UseSharedCompilation=false
  if ($LASTEXITCODE -ne 0) { throw "Static validator build failed (exit $LASTEXITCODE)." }
  $validator = Join-Path $RepositoryRoot 'tools/NEngine.DataTool/bin/Release/net10.0/NEngine.DataTool.dll'
  $lock = Get-Content (Join-Path $RepositoryRoot 'data/source-lock.json') -Raw | ConvertFrom-Json
  $configured = $env:NENGINE_STATIC
  $keepOverride = $false
  if ($configured) {
    & $Dotnet $validator validate $lock.buildNumber $lock.sha256
    $keepOverride = $LASTEXITCODE -eq 0
    if ($keepOverride -and !$RequireBuildCache) { return }
    if (!$keepOverride) {
      Write-Output 'Ignoring incompatible NENGINE_STATIC; selecting worktree-local static data.'
    }
  }
  Remove-Item Env:NENGINE_STATIC -ErrorAction SilentlyContinue
  try {
    & $Dotnet $validator validate $lock.buildNumber $lock.sha256
    $currentValid = $LASTEXITCODE -eq 0
    $buildValid = $true
    if ($RequireBuildCache) {
      # The CI load benchmark reads the build-number file directly, even with an override selected.
      $env:NENGINE_STATIC = Join-Path $RepositoryRoot ".cache/static/$($lock.buildNumber).bin"
      & $Dotnet $validator validate $lock.buildNumber $lock.sha256
      $buildValid = $LASTEXITCODE -eq 0
      Remove-Item Env:NENGINE_STATIC
    }
    if (!$currentValid -or !$buildValid) {
      Write-Output 'Re-importing static data from the pinned SDE zip.'
      Import-PinnedStaticData $RepositoryRoot $Dotnet
      & $Dotnet $validator validate $lock.buildNumber $lock.sha256
      if ($LASTEXITCODE -ne 0) { throw "Re-imported static data validation failed (exit $LASTEXITCODE)." }
    }
  } finally {
    $env:NENGINE_STATIC = if ($keepOverride) { $configured } else { $null }
  }
}
