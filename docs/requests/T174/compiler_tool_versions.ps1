param([Parameter(Mandatory)][string]$Inventory)
$ErrorActionPreference = 'Stop'
$inventoryValue = Get-Content -LiteralPath $Inventory -Raw | ConvertFrom-Json
$records = foreach ($file in $inventoryValue.files) {
    $path = $file.actual_path
    $hash = (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($hash -ne $file.sha256) { throw "Tool identity changed: $path" }
    $version = [System.Diagnostics.FileVersionInfo]::GetVersionInfo($path)
    $assemblyVersion = $null
    $hasMetadata = $null
    if ([System.IO.Path]::GetExtension($path) -in @('.dll', '.exe')) {
        $stream = [System.IO.File]::OpenRead($path)
        $pe = [System.Reflection.PortableExecutable.PEReader]::new($stream)
        try {
            $hasMetadata = $pe.HasMetadata
            if ($hasMetadata) {
                $metadata = [System.Reflection.Metadata.PEReaderExtensions]::GetMetadataReader($pe)
                $assemblyVersion = $metadata.GetAssemblyDefinition().Version.ToString()
            }
        } finally { $pe.Dispose(); $stream.Dispose() }
    }
    [pscustomobject]@{
        Path = $path; Sha256 = $hash; Bytes = (Get-Item -LiteralPath $path).Length
        FileVersion = $version.FileVersion; ProductVersion = $version.ProductVersion
        AssemblyVersion = $assemblyVersion; HasMetadata = $hasMetadata
        PdbPresent = Test-Path -LiteralPath ([System.IO.Path]::ChangeExtension($path, '.pdb'))
    }
}
$json = ConvertTo-Json -InputObject @($records) -Depth 5
# This collector's machine output has an explicit encoding, independent of the inherited console.
$bytes = [System.Text.UTF8Encoding]::new($false, $true).GetBytes($json + "`n")
$output = [System.Console]::OpenStandardOutput()
$output.Write($bytes, 0, $bytes.Length)
$output.Flush()
