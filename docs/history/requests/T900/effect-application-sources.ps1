param()
$ErrorActionPreference = 'Stop'
$taskRoot = (Resolve-Path (Join-Path $PSScriptRoot '../../..')).Path
$sourcePath = 'src/NEngine.Core/Dogma/EveFitting.cs'
$source = Join-Path $taskRoot "oracle/raw/src/$sourcePath"
$sourceSha = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()
if ($sourceSha -cne 'e2e514aa649c1547957e8ea673a9acf9b27713d79ac77245732bae566a06ed16') {
    throw 'Frozen source identity differs.'
}
$sourceCommit = 'd45e7547f6daba2a9d94707ac30d85b2e60b59c8'
$sourceBlob = '26e934078ff1b80c2de4f77cb3894f00c920b731'
$destination = Join-Path $PSScriptRoot 'native-application-sources'
if (Test-Path -LiteralPath $destination) { throw 'Do not overwrite sealed reading material.' }
$utf8 = [Text.UTF8Encoding]::new($false)
$lines = [IO.File]::ReadAllLines($source, $utf8)
$segments = @(@(447, 692), @(1033, 1033))
$ranges = @()
$body = "# $sourcePath @ $sourceCommit`n"
foreach ($segment in $segments) {
    $first = $segment[0]; $last = $segment[1]
    $text = ($lines[($first - 1)..($last - 1)] -join "`n") + "`n"
    $bytes = $utf8.GetBytes($text)
    $hash = [Security.Cryptography.SHA256]::HashData($bytes)
    $ranges += [ordered]@{ First = $first; Last = $last; Bytes = $bytes.Length
        Sha256 = [Convert]::ToHexString($hash).ToLowerInvariant() }
    $body += "# lines $first-$last`n$text"
}
New-Item -ItemType Directory -Path $destination | Out-Null
$excerpt = Join-Path $destination 'eve-fitting.txt'
[IO.File]::WriteAllText($excerpt, $body, $utf8)
$entry = [ordered]@{
    Path = 'docs/requests/T900/native-application-sources/eve-fitting.txt'
    Source = $sourcePath; SourceSha256 = $sourceSha; GitBlob = $sourceBlob
    Ranges = $ranges; Bytes = (Get-Item -LiteralPath $excerpt).Length
    Sha256 = (Get-FileHash -LiteralPath $excerpt -Algorithm SHA256).Hash.ToLowerInvariant()
}
$manifest = [ordered]@{ schema = 'frozen-reading-windows-v1'; sourceCommit = $sourceCommit; files = @($entry) }
[IO.File]::WriteAllText((Join-Path $destination 'manifest.json'),
    ($manifest | ConvertTo-Json -Depth 8) + "`n", $utf8)
"Sealed reading excerpt: $($entry.Bytes) bytes, $($entry.Sha256)"
