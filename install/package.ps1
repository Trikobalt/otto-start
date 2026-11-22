#Requires -Version 7
<#
.SYNOPSIS
Builds the Otto Start download packages (win-x64) into artifacts\.

.DESCRIPTION
Produces, for the version in Directory.Build.props:
  artifacts\OttoStart-<version>-win-x64.zip          self-contained (needs nothing installed)
  artifacts\OttoStart-<version>-win-x64-runtime.zip  framework-dependent (needs the .NET 10 Desktop Runtime)
  artifacts\SHA256SUMS.txt
Each zip holds one folder OttoStart-<version> with app\ (the published app + the Native AOT launcher), Install.cmd,
Uninstall.cmd, Install.ps1, Uninstall.ps1, common.ps1, README.txt (sources: install\package\, install\common.ps1).
No trimming (WPF does not support it) and no single-file: a plain folder keeps the tray icon, icons and WPF working.

.EXAMPLE
pwsh install\package.ps1
#>
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$artifacts = Join-Path $root 'artifacts'
$rid = 'win-x64'
$version = (Select-Xml -Path (Join-Path $root 'Directory.Build.props') -XPath '//Version').Node.InnerText
if (-not $version) { throw 'No <Version> in Directory.Build.props' }
$name = "OttoStart-$version"

function Invoke-Publish([string[]]$Arguments) {
    & dotnet publish @Arguments --nologo -v quiet
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed (exit code $LASTEXITCODE): $($Arguments -join ' ')" }
}

# Text files are written with CRLF (cmd.exe and Notepad), ASCII only.
function Write-Crlf([string]$Path, [string]$Text) {
    [IO.File]::WriteAllText($Path, (($Text -replace "`r?`n", "`r`n")), [Text.UTF8Encoding]::new($false))
}

$work = Join-Path ([IO.Path]::GetTempPath()) ('OttoStartPackage-' + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $work | Out-Null
if (Test-Path -LiteralPath $artifacts) { Remove-Item -LiteralPath $artifacts -Recurse -Force }
New-Item -ItemType Directory -Path $artifacts | Out-Null

try {
    # The Native AOT linker finds the C++ tools with vswhere.exe, which the Visual Studio installer doesn't put on PATH.
    Write-Host '==> Launcher (Native AOT)' -ForegroundColor Cyan
    $vsInstaller = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer'
    $savedPath = $env:PATH
    if (Test-Path -LiteralPath (Join-Path $vsInstaller 'vswhere.exe')) { $env:PATH = "$vsInstaller;$env:PATH" }
    try {
        Invoke-Publish @((Join-Path $root 'src\OttoStartLauncher\OttoStartLauncher.csproj'), '-c', 'Release', '-r', $rid, '-o', (Join-Path $work 'launcher'))
    }
    finally { $env:PATH = $savedPath }

    $variants = @(
        @{ Variant = 'self-contained'; Suffix = ''; Flag = 'true'
           Requirements = 'Nothing else needs to be installed.' },
        @{ Variant = 'runtime'; Suffix = '-runtime'; Flag = 'false'
           Requirements = "This download needs the free Microsoft .NET Desktop Runtime 10 (x64). If it is missing, Install.cmd says so`r`nand offers to open the download page: https://dotnet.microsoft.com/download/dotnet/10.0`r`n(get the `".NET Desktop Runtime 10`", x64). Or use the larger download that needs nothing installed." }
    )
    $sums = @()
    foreach ($v in $variants) {
        Write-Host "==> Otto Start ($($v.Variant))" -ForegroundColor Cyan
        $pkg = Join-Path $work "$($v.Variant)\$name"
        $app = Join-Path $pkg 'app'
        Invoke-Publish @((Join-Path $root 'src\OttoStart\OttoStart.csproj'), '-c', 'Release', '-r', $rid, '--self-contained', $v.Flag, '-o', $app)
        Get-ChildItem -LiteralPath (Join-Path $work 'launcher') -File | Where-Object { $_.Extension -ne '.pdb' } | Copy-Item -Destination $app
        Get-ChildItem -LiteralPath $app -Recurse -File -Filter '*.pdb' | Remove-Item -Force

        $src = Join-Path $PSScriptRoot 'package'
        foreach ($f in 'Install.cmd', 'Uninstall.cmd', 'Install.ps1', 'Uninstall.ps1') {
            Write-Crlf (Join-Path $pkg $f) (Get-Content -LiteralPath (Join-Path $src $f) -Raw)
        }
        Write-Crlf (Join-Path $pkg 'common.ps1') (Get-Content -LiteralPath (Join-Path $PSScriptRoot 'common.ps1') -Raw)
        $readme = (Get-Content -LiteralPath (Join-Path $src 'README.txt') -Raw).Replace('{{VERSION}}', $version).Replace('{{REQUIREMENTS}}', $v.Requirements)
        Write-Crlf (Join-Path $pkg 'README.txt') $readme
        Write-Crlf (Join-Path $pkg 'version.txt') $version
        Write-Crlf (Join-Path $pkg 'variant.txt') $v.Variant
        foreach ($f in Get-ChildItem -LiteralPath $pkg -File -Filter '*.ps1') {
            if ([IO.File]::ReadAllText($f.FullName) -match '[^\x00-\x7F]') { throw "$($f.Name) contains non-ASCII characters (Windows PowerShell 5.1 would misread them)." }
        }

        $zipName = "$name-$rid$($v.Suffix).zip"
        $zip = Join-Path $artifacts $zipName
        [IO.Compression.ZipFile]::CreateFromDirectory($pkg, $zip, [IO.Compression.CompressionLevel]::Optimal, $true)
        $hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
        $sums += "$hash  $zipName"
        Write-Host ("    {0}  {1:N1} MB" -f $zipName, ((Get-Item $zip).Length / 1MB))
    }
    [IO.File]::WriteAllText((Join-Path $artifacts 'SHA256SUMS.txt'), (($sums -join "`n") + "`n"), [Text.UTF8Encoding]::new($false))
}
finally {
    if (Test-Path -LiteralPath $work) { Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue }
}
Write-Host "Done: $artifacts" -ForegroundColor Green
