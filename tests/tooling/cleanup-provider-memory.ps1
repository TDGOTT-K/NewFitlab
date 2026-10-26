# Actual parent admission loop with only its external helper replaced. No lock/files/child/provider IO.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-budget.ps1')
function Assert([bool]$Value, [string]$Message) { if (!$Value) { throw $Message } }
function Invoke-CleanupReadProcess {
  param($File, $Arguments, [string]$InputText, $PipeLedger)
  $request = $InputText | ConvertFrom-Json
  $script:requests.Add($request)
  Assert ($script:CleanupBudget831.Entries -eq 10000 -and $script:CleanupBudget831.ReadBytes -eq 8GB) `
    'Parent did not precharge supplied allowance before helper start'
  if ($script:mode -eq 'lost') { return '' }
  if ($script:mode -eq 'timeout') { throw 'Unknown helper timeout receipt' }
  $done = $script:mode -eq 'match' -or ($script:mode -eq 'normal' -and $request.Step -eq 2)
  $cursor = if (!$done) {
    @{PassId=$request.PassId; Candidate=$request.Candidate; Work=@(@{Page=($request.Step+2)})}
  } else {$null}
  $receipt = @{PassId=$request.PassId; Candidate=$request.Candidate; Step=$request.Step;
    State=$(if ($done) {if ($script:mode -eq 'match') {'protected'} else {'closed-owner'}} else {'pending'});
    Complete=$done; Cursor=$cursor; StopParent=$false; Usage=@{ApiCalls=1; Entries=2; ReadBytes=3}}
  if ($script:mode -eq 'invalid') {$receipt.Usage.Entries=$null}
  if ($script:mode -eq 'normal') {$script:elapsed += 4}
  $json = $receipt | ConvertTo-Json -Depth 10 -Compress
  $PipeLedger.Used += [Text.Encoding]::UTF8.GetByteCount($json) + 2
  $script:protocolUsage += $PipeLedger.Used
  return $json
}
function Reset-Case([string]$Mode) {
  $script:mode=$Mode; $script:elapsed=0; $script:protocolUsage=0
  $script:requests=[Collections.Generic.List[object]]::new()
  $script:CleanupBudget831=New-CleanupBudget
  $clock=[pscustomobject]@{}
  $clock | Add-Member ScriptProperty Elapsed {return [timespan]::FromSeconds($script:elapsed)}
  $script:CleanupBudget831.Clock=$clock
}
$checks=0
Reset-Case normal
$result=Invoke-CleanupProviderAdmission 'D:/candidate' @{} 'unused'
Assert ($result.State -eq 'closed-owner' -and $script:requests.Count -eq 3) 'Pending did not resume'
Assert ($script:requests[1].Cursor.Work[0].Page -eq 2) 'Restarted page1 instead of cursor'
Assert (($script:requests.MaxCalls -join ',') -eq '64,63,62') 'Per-helper API allowance reset'
Assert (($script:requests.MaxEntries -join ',') -eq '10000,9998,9996') 'Scan allowance reset'
Assert ($script:CleanupBudget831.ProviderCalls -eq 3 -and
  $script:CleanupBudget831.ReadBytes -eq 9+$script:protocolUsage) 'Lost network/protocol ledger'
$checks++
Reset-Case normal
$script:elapsed=82
$caught=$false
try {$null=Invoke-CleanupProviderAdmission 'D:/candidate' @{} 'unused'} catch {$caught=$true}
Assert ($caught -and $script:requests.Count -eq 2 -and $script:CleanupBudget831.Reason) 'Parent90s was reset'
$checks++
Reset-Case endless
$caught=$false
try {$null=Invoke-CleanupProviderAdmission 'D:/candidate' @{} 'unused'} catch {$caught=$true}
Assert ($caught -and $script:requests.Count -eq 64 -and $script:CleanupBudget831.ProviderCalls -eq 64) `
  '64call cap reset across helper invocations'
$checks++
foreach ($mode in @('lost','timeout','invalid')) {
  Reset-Case $mode
  $caught=$false
  try {$null=Invoke-CleanupProviderAdmission 'D:/candidate' @{} 'unused'} catch {$caught=$true}
  Assert ($caught -and $script:CleanupBudget831.Reason -and $script:requests.Count -eq 1) 'Unknown usage continued'
  Assert ($script:CleanupBudget831.Entries -eq 10000 -and $script:CleanupBudget831.ReadBytes -eq 8GB) `
    'Unknown receipt was refunded/reused as zero'
  $checks++
}
Reset-Case match
$result=Invoke-CleanupProviderAdmission 'D:/candidate' @{} 'unused'
Assert ($result.State -eq 'protected' -and $script:requests.Count -eq 1) 'Match did not retain immediately'
$checks++
Reset-Case endless
$script:elapsed=90
$caught=$false
try {$null=Invoke-CleanupProviderAdmission 'D:/candidate' @{} 'unused'} catch {$caught=$true}
Assert ($caught -and $script:requests.Count -eq 0) 'Expired parent launched helper'
$checks++
$script:CleanupBudget831=$null
"$checks no-write production parent admission scenarios passed."
