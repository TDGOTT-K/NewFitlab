# No-write helper lifetime checks: synthetic tasks/process only, no child launch, pipes, lock or cleanup.
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot '../../tools/cleanup-paths.ps1')
function Assert([bool]$Value, [string]$Message) { if (!$Value) { throw $Message } }
Assert ((Get-CleanupReadMilliseconds 0) -eq 0) 'Expired deadline was expanded'
$deadline = [Diagnostics.Stopwatch]::GetTimestamp() / [Diagnostics.Stopwatch]::Frequency + 0.01
Assert ((Get-CleanupReadMilliseconds $deadline) -le 10) 'Deadline rounding added time'
function Get-CleanupReadMilliseconds([double]$Deadline) {
  $script:deadlines831.Add($Deadline)
  return $script:remaining831
}
function New-MemoryTask([string]$Name) {
  $task = [pscustomobject]@{Name=$Name;Ready=($script:mode831 -ne $Name);Result=$Name}
  $task | Add-Member ScriptMethod Wait {
    param([int]$Milliseconds)
    Assert ($Milliseconds -gt 0 -and $Milliseconds -le $script:remaining831) 'Task wait refreshed allowance'
    $script:waits831.Add($Milliseconds)
    $script:remaining831 = if ($this.Ready) { [Math]::Max(0, $Milliseconds-3) } else { 0 }
    return $this.Ready
  }
  $task | Add-Member ScriptMethod GetAwaiter { return $this }
  $task | Add-Member ScriptMethod GetResult {
    Assert $this.Ready 'Unbounded GetResult entered an incomplete pipe'
    $script:results831.Add($this.Name)
    if ($this.Name -ne 'input') { return $this.Result }
  }
  return $task
}
function New-MemoryReader([string]$Name) {
  $reader = [pscustomobject]@{Task=(New-MemoryTask $Name)}
  $reader | Add-Member ScriptMethod ReadToEndAsync { param($Token); return $this.Task }
  return $reader
}
function Start-CleanupReadProcess($Start) {
  $script:starts831++
  $pipe = [pscustomobject]@{Task=(New-MemoryTask 'input')}
  $pipe | Add-Member ScriptMethod WriteAsync { param($Bytes,$Offset,$Count,$Token); return $this.Task }
  $close = [pscustomobject]@{Task=(New-MemoryTask 'close')}
  $close | Add-Member ScriptMethod AsTask { return $this.Task }
  $inputStream = [pscustomobject]@{BaseStream=$pipe;Close=$close}
  $inputStream | Add-Member ScriptMethod DisposeAsync { return $this.Close }
  $process = [pscustomobject]@{StandardOutput=(New-MemoryReader 'output');StandardError=(New-MemoryReader 'error');
    StandardInput=$inputStream;HasExited=$false;ExitCode=0}
  $process | Add-Member ScriptMethod WaitForExit {
    param([int]$Milliseconds)
    Assert ($Milliseconds -ge 0 -and $Milliseconds -le $script:remaining831) 'Exit wait added grace'
    $script:waits831.Add($Milliseconds)
    if ($script:mode831 -eq 'exit-throws') { throw 'Synthetic exit observation failed' }
    if ($script:mode831 -eq 'exit-false') { $script:remaining831=0; return $false }
    $script:remaining831=[Math]::Max(0, $Milliseconds-3)
    $this.HasExited=$true
    return $true
  }
  $process | Add-Member ScriptMethod Kill { param($Tree); Assert $Tree 'Owned tree stop lost'; $script:kills831++ }
  $process | Add-Member ScriptMethod Dispose { $script:disposed831++ }
  return $process
}
function Reset-MemoryCase([string]$Mode) {
  $script:mode831=$Mode; $script:remaining831=60
  $script:starts831=0; $script:kills831=0; $script:disposed831=0
  $script:waits831=[Collections.Generic.List[int]]::new()
  $script:deadlines831=[Collections.Generic.List[double]]::new()
  $script:results831=[Collections.Generic.List[string]]::new()
  $script:CleanupBudget831=New-CleanupBudget
}
foreach ($mode in @('normal','input','close','exit-false','exit-throws','output','error','expired')) {
  Reset-MemoryCase $mode
  if ($mode -eq 'expired') { $script:remaining831=0 }
  $failed=$false; $result=$null
  try { $result=Invoke-CleanupReadProcess pwsh @('unused') -InputText 'synthetic stdin' } catch { $failed=$true }
  Assert ($failed -eq ($mode -ne 'normal')) "Unexpected outcome: $mode"
  Assert ([bool]$script:CleanupBudget831.Reason -eq $failed) "Incomplete helper did not stop parent: $mode"
  Assert (@($script:deadlines831 | Sort-Object -Unique).Count -eq 1) 'Waits received fresh deadlines'
  Assert ($script:disposed831 -eq $script:starts831) 'Owned handle not disposed'
  if ($mode -eq 'normal') {
    Assert ($result -eq 'output' -and $script:results831.Count -eq 4) 'Successful pipe result changed'
  }
  if ($mode -eq 'expired') { Assert ($script:starts831 -eq 0) 'Expired zero-ms caller launched a helper' }
  if ($mode -like 'exit-*' -or $mode -in @('input','close')) {
    Assert ($script:kills831 -eq 1) 'Owned live helper was not stopped'
  }
  if ($mode -eq 'exit-false') {
    Assert ($script:waits831[-1] -eq 0) 'Unconfirmed termination gained a grace wait'
  }
  if ($mode -in @('output','error')) { Assert ($mode -notin $script:results831) 'Incomplete pipe result read' }
}
# Exercise the actual parent root loop after a snapshot helper loses stream completion.
function Join-Path([string]$Path, [string]$ChildPath) { return [IO.Path]::Combine($Path,$ChildPath) }
$script:roots831=[Collections.Generic.List[string]]::new()
function Assert-CleanupPath([string]$Root,[string]$Path) { $script:roots831.Add($Root); return $Path }
function Get-CleanupCandidatePage([string]$Root) {
  return [pscustomobject]@{Name='synthetic-owner';FullName=(Join-Path $Root 'synthetic-owner')}
}
function Remove-CleanupTree { throw 'No destructive operation admitted by memory test' }
Reset-MemoryCase 'output'
$rows=@(Invoke-CleanupRetention @('Z:\one','Z:\two') { Invoke-CleanupReadProcess pwsh @('unused') } -Apply)
Assert ($script:starts831 -eq 1 -and $script:CleanupBudget831.Reason) 'Parent continued after incomplete read'
Assert ('Z:\two' -notin $script:roots831) 'Parent entered another root with uncertain helper accounting'
Assert (@($rows | Where-Object State -eq 'removed').Count -eq 0) 'Failed admission deleted a candidate'
$script:CleanupBudget831=$null
Write-Output '9 no-write helper/parent scenarios passed; no physical or hosted validation performed.'
