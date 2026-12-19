param(
    [Parameter(Mandatory = $true)]
    [string]$PackagePath,

    [Parameter(Mandatory = $true)]
    [string]$ExpectedVersion
)

$ErrorActionPreference = 'Stop'

if (-not (Test-Path -LiteralPath $PackagePath -PathType Leaf)) {
    throw "Package not found: $PackagePath"
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [System.IO.Compression.ZipFile]::OpenRead((Resolve-Path -LiteralPath $PackagePath))
try {
    # ZipArchive preserves the separator used by the platform that produced the
    # package. Normalize before validating so Windows-built packages and locally
    # built packages are checked identically.
    $names = @($archive.Entries | ForEach-Object { $_.FullName.Replace('\', '/') })
    $required = @(
        'SentinelProfiles.dll',
        'SentinelCore.dll',
        'SentinelCore.UI.dll',
        'SentinelProfiles.json',
        'SentinelProfiles.deps.json',
        'assets/icon.png'
    )

    foreach ($name in $required) {
        if ($names -notcontains $name) {
            throw "Package is missing required entry '$name'."
        }
    }

    if ($names | Where-Object { $_ -match '(^|/)(obj|bin)/' }) {
        throw 'Package contains build-directory content.'
    }

    $manifestEntry = $archive.Entries | Where-Object FullName -eq 'SentinelProfiles.json' | Select-Object -First 1
    $reader = [System.IO.StreamReader]::new($manifestEntry.Open())
    try {
        $manifest = $reader.ReadToEnd() | ConvertFrom-Json
    }
    finally {
        $reader.Dispose()
    }

    if ($manifest.InternalName -ne 'SentinelProfiles') {
        throw "Unexpected InternalName '$($manifest.InternalName)'."
    }
    if ($manifest.AssemblyVersion -ne $ExpectedVersion) {
        throw "Manifest version '$($manifest.AssemblyVersion)' does not match '$ExpectedVersion'."
    }
    if ([int]$manifest.DalamudApiLevel -ne 15) {
        throw "Unexpected Dalamud API level '$($manifest.DalamudApiLevel)'."
    }

    # Core keeps stable assembly versions. Verify every DLL against the actual pinned release bytes.
    function Get-EntryHash([System.IO.Compression.ZipArchiveEntry]$Entry) {
        $stream = $Entry.Open()
        try { return (Get-FileHash -InputStream $stream -Algorithm SHA256).Hash }
        finally { $stream.Dispose() }
    }
    $root = Split-Path (Split-Path $PSScriptRoot -Parent) -Parent
    $pin = Get-Content -LiteralPath (Join-Path $root 'sentinelcore-packages.json') -Raw | ConvertFrom-Json
    $bundled = @($archive.Entries | Where-Object { $_.Name -like 'SentinelCore*.dll' })
    if ($bundled.Count -ne $pin.packages.Count) { throw 'Unexpected number of SentinelCore libraries.' }
    foreach ($package in $pin.packages) {
        $path = Join-Path $root ".packages/SentinelCore/$($pin.release)/$($package.file)"
        if ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $package.sha256) {
            throw "Unexpected package hash for $($package.file)"
        }
        $source = [System.IO.Compression.ZipFile]::OpenRead($path)
        try {
            $original = @($source.Entries | Where-Object { $_.FullName -like 'lib/*' -and $_.Name -ceq $package.assembly })
            $copy = @($bundled | Where-Object FullName -CEQ $package.assembly)
            if ($original.Count -ne 1 -or $copy.Count -ne 1 -or
                (Get-EntryHash $original[0]) -ne (Get-EntryHash $copy[0])) {
                throw "Bundled $($package.assembly) does not match $($package.file)"
            }
        }
        finally { $source.Dispose() }
    }

    $icons = @($archive.Entries | Where-Object { $_.FullName.Replace('\', '/') -ceq 'assets/icon.png' })
    $iconHash = (Get-FileHash -LiteralPath (Join-Path $root 'assets/icon.png') -Algorithm SHA256).Hash
    if ($icons.Count -ne 1 -or (Get-EntryHash $icons[0]) -ne $iconHash -or $manifest.Author -cne 'MTitan' -or
        $manifest.IconUrl -cne "https://raw.githubusercontent.com/MarshalTitan/$($manifest.InternalName)/main/assets/icon.png") {
        throw 'The packaged shield, installer icon URL or public author changed.'
    }
}
finally {
    $archive.Dispose()
}

Write-Host "Validated SentinelProfiles package $ExpectedVersion at $PackagePath"
