# Real production readprocess + provider loop; only owned process/byte streams are memory doubles.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-budget.ps1')
function Assert([bool]$Value, [string]$Message) { if (!$Value) { throw $Message } }
function New-TextPipe([string]$Text) {
  return [pscustomobject]@{BaseStream=[IO.MemoryStream]::new([Text.Encoding]::UTF8.GetBytes($Text))}
}
function Start-CleanupReadProcess($Start) {
  $script:starts++
  $json = @{PassId=$script:CleanupBudget831.PassId; Candidate='D:/candidate'; Step=0; State='closed-owner';
    Complete=$true; Cursor=$null; StopParent=$false; Usage=@{ApiCalls=1; Entries=2; ReadBytes=3}} |
    ConvertTo-Json -Compress
  if ($script:mode -eq 'chunked') { $json=$json.TrimEnd('}')+',"Detail":"'+('界'*2000)+'"}' }
  $out = switch ($script:mode) {
    overflow {'o' * 1000}; stdout {'o' * 5000}; truncated {$json.Substring(0,20)}; missing {''}
    exact {'abcde'}; sentinel {'abcde'}; default {$json}
  }
  $err = switch ($script:mode) {overflow {'e' * 1000}; exact {'xyz'}; sentinel {'xyz'}; default {'诊断'}}
  $script:outputBytes=[Text.Encoding]::UTF8.GetByteCount($out)+[Text.Encoding]::UTF8.GetByteCount($err)
  $inputPipe=[pscustomobject]@{BaseStream=[IO.MemoryStream]::new()}
  $inputPipe | Add-Member ScriptMethod DisposeAsync { return [Threading.Tasks.ValueTask]::CompletedTask }
  $process=[pscustomobject]@{StandardOutput=(New-TextPipe $out); StandardError=(New-TextPipe $err);
    StandardInput=$inputPipe; HasExited=$false; ExitCode=0}
  $process | Add-Member ScriptMethod WaitForExit {
    param($Milliseconds)
    Assert ($Milliseconds -ge 0 -and $Milliseconds -le 15000) 'Exit wait gained grace'
    if ($script:mode -eq 'unconfirmed') { return $false }
    $this.HasExited=$true; return $true
  }
  $process | Add-Member ScriptMethod Kill { param($Tree); Assert $Tree 'Not owned tree'; $script:kills++ }
  $process | Add-Member ScriptMethod Dispose {
    $script:disposed++
    $script:readBytes=$this.StandardOutput.BaseStream.Position+$this.StandardError.BaseStream.Position
    $inputBytes=$this.StandardInput.BaseStream.ToArray()
    $script:inputCount=$inputBytes.Length
    if ($inputBytes.Length) { $script:request=[Text.Encoding]::UTF8.GetString($inputBytes) | ConvertFrom-Json }
    foreach ($pipe in @($this.StandardOutput,$this.StandardError,$this.StandardInput)) { $pipe.BaseStream.Dispose() }
  }
  return $process
}
$checks=0
foreach ($mode in @('small','valid','large','request','chunked','overflow','stdout','truncated','missing','unconfirmed',
  'exact','sentinel')) {
  $script:mode=$mode; $script:starts=0; $script:disposed=0; $script:kills=0; $script:request=$null
  $script:CleanupBudget831=New-CleanupBudget
  $script:CleanupBudget831.MaxReadBytes=switch ($mode) {
    small {32}; large {8GB}; request {2MB}; chunked {32KB}; default {4096}
  }
  $failed=$false; $result=$null
  $ledger=@{Limit=$(if ($mode -eq 'sentinel') {9} else {10}); Used=[long]0}
  try {
    $result=if ($mode -in @('exact','sentinel')) {
      Invoke-CleanupReadProcess python @('unused') -PipeLedger $ledger
    } else {
      $snapshot=if ($mode -eq 'request') {@{Payload=('s'*300000)}} else {@{}}
      Invoke-CleanupProviderAdmission 'D:/candidate' $snapshot 'unused'
    }
  } catch { $failed=$true }
  Assert ($failed -eq ($mode -notin @('valid','large','request','chunked','exact'))) "Unexpected bridge outcome: $mode"
  Assert ([bool]$script:CleanupBudget831.Reason -eq $failed) "Uncertain bridge did not stop parent: $mode"
  Assert ($script:disposed -eq $script:starts) 'Owned process handle was not disposed'
  if ($mode -eq 'small') {
    Assert ($script:starts -eq 0 -and $script:CleanupBudget831.ReadBytes -eq 0) 'Short allowance launched/read'
  } elseif ($mode -in @('exact','sentinel')) {
    Assert ($ledger.Used -eq $ledger.Limit) 'EOF sentinel was free, counted twice, or over budget'
    if ($mode -eq 'exact') { Assert ($result -eq 'abcde') 'Bounded output changed' }
  } else {
    $cap=$script:CleanupBudget831.MaxReadBytes-$script:request.MaxReadBytes
    Assert ($cap -ge $script:inputCount+3 -and $cap -le $script:inputCount+1+256KB+19) 'Free protocol allowance'
    Assert ($script:readBytes+$script:inputCount -le $cap) 'Two protocol pipes exceeded their shared cap'
    $expected=if (!$failed) {$script:inputCount+$script:outputBytes+3+3} else {4096}
    Assert ($script:CleanupBudget831.ReadBytes -eq $expected) 'Protocol/unknown usage refunded or double charged'
    if (!$failed) { Assert ($result.State -eq 'closed-owner') 'Complete receipt did not pass' }
    if ($mode -in @('overflow','stdout','unconfirmed')) { Assert ($script:kills -eq 1) 'Owned live helper not stopped' }
  }
  $checks++
}
$script:CleanupBudget831=$null
"$checks no-write actual protocol bridge scenarios passed; no child/provider/filesystem IO."
