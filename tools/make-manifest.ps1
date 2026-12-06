# Writes manifest.json (version + SHA-256 of every file) into the publish folder and
# prepares the release assets: the full package (zip) and every file as a separate asset.
param(
    [Parameter(Mandatory)] [string]$Dir,
    [Parameter(Mandatory)] [string]$Version,
    [string]$Assets = "",
    [string]$Arch = "x64"   # x64 keeps the original asset names; x86 gets an "x86__" prefix and manifest-x86.json
)
$ErrorActionPreference = "Stop"
$Dir = (Resolve-Path $Dir).Path
$prefix = if ($Arch -eq "x64") { "" } else { "${Arch}__" }
$manifestAsset = if ($Arch -eq "x64") { "manifest.json" } else { "manifest-$Arch.json" }
$files = Get-ChildItem -Path $Dir -Recurse -File | Where-Object { $_.Name -ne "manifest.json" -and $_.Extension -ne ".pdb" }
$list = foreach ($f in $files) {
    $rel = $f.FullName.Substring($Dir.Length).TrimStart('\', '/').Replace('\', '/')
    [pscustomobject]@{
        path   = $rel
        sha256 = (Get-FileHash $f.FullName -Algorithm SHA256).Hash.ToLower()
        size   = $f.Length
        asset  = $prefix + ($rel -replace '/', '__')
    }
}
$zip = "Clawd-win-$Arch-$Version.zip"
[pscustomobject]@{ version = $Version; zip = $zip; files = @($list) } |
    ConvertTo-Json -Depth 4 | Set-Content (Join-Path $Dir "manifest.json") -Encoding UTF8

if ($Assets -ne "") {
    New-Item -ItemType Directory -Force -Path $Assets | Out-Null
    foreach ($e in $list) { Copy-Item (Join-Path $Dir $e.path) (Join-Path $Assets $e.asset) -Force }
    Copy-Item (Join-Path $Dir "manifest.json") (Join-Path $Assets $manifestAsset) -Force
    Compress-Archive -Path (Join-Path $Dir "*") -DestinationPath (Join-Path $Assets $zip) -Force
}
Write-Host "manifest.json: $($list.Count) files, version $Version"
