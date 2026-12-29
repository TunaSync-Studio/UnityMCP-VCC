# install-to-project.ps1 - add (or remove) the UnityMCP v2 package to a Unity
# project as a UPM file: reference. Single-source install: no folder copying,
# updates to the package master apply to every project on next editor focus.
# Pure ASCII. Usage:
#   powershell -File install-to-project.ps1 -ProjectPath "<unity project folder>"
#   powershell -File install-to-project.ps1 -ProjectPath "..." -Remove
#   powershell -File install-to-project.ps1 -ProjectPath "..." -PackagePath "<package folder>"
# PackagePath defaults to the package/ folder next to this script's repo.

param(
    [Parameter(Mandatory = $true)][string]$ProjectPath,
    [string]$PackagePath,
    [switch]$Remove
)

$ErrorActionPreference = "Stop"
$pkgName = "com.tunasync.unity-mcp"
$utf8 = [Text.UTF8Encoding]::new($false, $true)
if (-not $Remove) {
    if ([string]::IsNullOrWhiteSpace($PackagePath)) {
        $PackagePath = Join-Path (Split-Path -Parent $PSScriptRoot) "package\com.tunasync.unity-mcp"
    }
    $infoFile = Join-Path $PackagePath "package.json"
    if (-not (Test-Path -LiteralPath $infoFile -PathType Leaf)) {
        Write-Error "package not found at: $PackagePath (pass -PackagePath)"
    }
    $folder = (Resolve-Path -LiteralPath $PackagePath).ProviderPath
    try {
        $raw = [IO.File]::ReadAllText((Join-Path $folder "package.json"), $utf8)
        $info = $raw | ConvertFrom-Json
    } catch {
        throw "Cannot read $infoFile. Check -PackagePath."
    }
    if ($raw -notmatch '^\s*\{' -or $info.PSObject.Properties['name'].Name -cne 'name' -or
        $info.name -isnot [string] -or -not $info.name.Equals($pkgName) -or
        $info.PSObject.Properties['version'].Name -cne 'version' -or
        $info.version -isnot [string] -or [string]::IsNullOrWhiteSpace($info.version)) {
        throw "Expected $pkgName with a version in $infoFile. Check -PackagePath."
    }
    $pkgSource = "file:" + ($folder -replace '\\', '/')
}

$manifest = Join-Path $ProjectPath "Packages\manifest.json"
if (-not (Test-Path -LiteralPath $manifest -PathType Leaf)) {
    Write-Error "not a Unity project (no Packages\manifest.json): $ProjectPath"
}

# Unity writes UTF-8, often without a BOM. PowerShell 5.1 otherwise reads it
# in the local ANSI code page and can silently change other package paths.
$manifest = (Resolve-Path -LiteralPath $manifest).ProviderPath
$before = [IO.File]::ReadAllText($manifest, $utf8)
try {
    $json = $before | ConvertFrom-Json
} catch {
    throw "Cannot read JSON in $manifest. Check the file in a text editor. Nothing changed."
}
# ConvertFrom-Json may unwrap a one-element top-level array in PowerShell 5.1.
if ($before -notmatch '^\s*\{' -or $json.PSObject.Properties['dependencies'].Name -cne 'dependencies' -or
    $json.dependencies -isnot [PSCustomObject]) {
    throw "Expected a dependencies object in $manifest. Nothing changed."
}

function Test-PackageReference($Entry) {
    return $Entry.Name -ceq $pkgName -and $Entry.Value -is [string] -and $Entry.Value.Equals($pkgSource)
}

$entry = $json.dependencies.PSObject.Properties[$pkgName]
if ($null -ne $entry -and $entry.Name -cne $pkgName) {
    throw "Check the spelling of $pkgName in $manifest. Nothing changed."
}
if ($Remove) {
    if ($null -eq $entry) {
        Write-Output "No $pkgName reference in $manifest"
        return
    }
    $json.dependencies.PSObject.Properties.Remove($pkgName)
    $result = "Removed the $pkgName reference from $manifest"
} else {
    $next = "Reopen the project in Unity and check for Tools > TunaSync Unity MCP."
    if (Test-PackageReference $entry) {
        Write-Output "$manifest already references $pkgName. $next"
        return
    }
    $json.dependencies | Add-Member -NotePropertyName $pkgName -NotePropertyValue $pkgSource -Force
    $result = "Added the $pkgName reference to $manifest. $next"
}

$text = ($json | ConvertTo-Json -Depth 100) + [Environment]::NewLine
$check = $text | ConvertFrom-Json
$saved = $check.dependencies.PSObject.Properties[$pkgName]
if ($check.PSObject.Properties['dependencies'].Name -cne 'dependencies' -or
    $check.dependencies -isnot [PSCustomObject] -or ($Remove -and $null -ne $saved) -or
    (-not $Remove -and -not (Test-PackageReference $saved))) {
    throw "Cannot verify $pkgName in $manifest. Check the dependencies object. Nothing changed."
}

# Keep a separate backup for each change, even on a quick retry.
$backup = "$manifest.bak-$([IO.Path]::GetRandomFileName())"
[IO.File]::Copy($manifest, $backup, $false)
if (-not [string]::Equals([IO.File]::ReadAllText($manifest, $utf8), $before, [StringComparison]::Ordinal)) {
    throw "manifest.json changed. Close Unity and try again."
}
try {
    [IO.File]::WriteAllText($manifest, $text, $utf8)
} catch {
    throw "Cannot write $manifest. Close Unity and check write access. Backup: $backup"
}
Write-Output "$result (backup: $([IO.Path]::GetFileName($backup)))"
