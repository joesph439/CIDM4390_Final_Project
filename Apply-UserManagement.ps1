param(
    [Parameter(Mandatory = $false)]
    [string]$ProjectPath = "."
)

$ErrorActionPreference = "Stop"
$root = (Resolve-Path -LiteralPath $ProjectPath).Path
$sourceRoot = Join-Path $PSScriptRoot "files"
$manifestPath = Join-Path $PSScriptRoot "manifest.json"
$manifest = @(Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json)

if (-not (Test-Path -LiteralPath (Join-Path $root "HeavyEquipmentMonitoring.csproj") -PathType Leaf)) {
    throw "ProjectPath must be the folder containing HeavyEquipmentMonitoring.csproj."
}
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
    throw "The .NET SDK is required. Install or select your .NET 10 SDK before applying this update."
}
if (([IO.Path]::GetFullPath($PSScriptRoot)).StartsWith(
        $root.TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar,
        [StringComparison]::OrdinalIgnoreCase)) {
    throw "Extract the update outside the project folder. Otherwise the SDK may compile duplicate source files."
}

# Validate every source and destination before modifying anything.
$pending = @()
foreach ($item in $manifest) {
    $relative = $item.path -replace "/", [string][IO.Path]::DirectorySeparatorChar
    $source = Join-Path $sourceRoot $relative
    $target = Join-Path $root $relative
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
        throw "Missing update file: $relative"
    }
    if ((Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash -ne $item.updatedSha256) {
        throw "Update file failed integrity verification: $relative"
    }

    if (Test-Path -LiteralPath $target -PathType Leaf) {
        $actual = (Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash
        if ($actual -eq $item.updatedSha256) { continue } # Already applied.
        if (-not $item.originalSha256 -or $actual -ne $item.originalSha256) {
            throw "Your file differs from the uploaded copy: $relative. No files were changed. Send the current file for a merge rather than overwriting it."
        }
    }
    elseif ($item.originalSha256) {
        throw "Original project file is missing: $relative. No files were changed."
    }
    elseif (Test-Path -LiteralPath $target) {
        throw "A directory conflicts with an update file: $relative. No files were changed."
    }

    $pending += [pscustomobject]@{
        Relative = $relative
        Source = $source
        Target = $target
        HadOriginal = [bool]$item.originalSha256
    }
}

# Put the backup outside the .csproj folder so MSBuild cannot compile it.
$backup = Join-Path (Split-Path -Parent $root) ("HEM-UserManagementBackup-" + (Get-Date -Format "yyyyMMdd-HHmmss") + "-" + [guid]::NewGuid().ToString("N").Substring(0, 8))
$applied = @()
try {
    if ($pending.Count -gt 0) {
        New-Item -ItemType Directory -Path $backup -Force | Out-Null
        foreach ($item in $pending) {
            if ($item.HadOriginal) {
                $saved = Join-Path $backup $item.Relative
                New-Item -ItemType Directory -Path (Split-Path -Parent $saved) -Force | Out-Null
                Copy-Item -LiteralPath $item.Target -Destination $saved -Force
            }
            New-Item -ItemType Directory -Path (Split-Path -Parent $item.Target) -Force | Out-Null
            $applied += $item
            Copy-Item -LiteralPath $item.Source -Destination $item.Target -Force
        }
        Write-Host "Updated $($pending.Count) source files."
        Write-Host "Backup: $backup"
    }
    else {
        Write-Host "All update files are already installed."
    }

    Push-Location -LiteralPath $root
    try {
        & dotnet build HeavyEquipmentMonitoring.csproj
        if ($LASTEXITCODE -ne 0) { throw "dotnet build failed. The source update will be rolled back." }
    }
    finally {
        Pop-Location
    }
}
catch {
    $originalError = $_
    foreach ($item in $applied) {
        if ($item.HadOriginal) {
            Copy-Item -LiteralPath (Join-Path $backup $item.Relative) -Destination $item.Target -Force
        }
        elseif (Test-Path -LiteralPath $item.Target -PathType Leaf) {
            Remove-Item -LiteralPath $item.Target -Force
        }
    }
    Write-Warning "Update was not completed. Applied source changes have been rolled back."
    throw $originalError
}

Write-Host "User Management update applied and build completed."
Write-Host "The database and configuration files were not modified by this updater."
Write-Host "Run dotnet run from your project directory and test the User Management sidebar."
