param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$output = Join-Path $root "artifacts/portable-$([guid]::NewGuid().ToString('N'))"
$dist = Join-Path $root 'artifacts/dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null
dotnet publish (Join-Path $root 'MFE.csproj') -c Release -r win-x64 --self-contained true -o $output `
    -p:Platform=x64 -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=true -p:Version=$Version
if ($LASTEXITCODE) { throw "Publish failed ($LASTEXITCODE)" }
foreach ($file in 'MFE.exe','MFE.dll','Microsoft.UI.Xaml.dll','coreclr.dll','MFE.pri','Assets/AppIcon.ico') {
    if (!(Test-Path -LiteralPath (Join-Path $output $file))) { throw "Missing $file" }
}
$name = "Msmapwr-File-Explorer-v$Version-win-x64.zip"
$zip = Join-Path $dist $name
if (Test-Path -LiteralPath $zip) { throw "$name already exists" }
[IO.Compression.ZipFile]::CreateFromDirectory($output, $zip)
$hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
Set-Content -LiteralPath "$zip.sha256" -Value "$hash  $name" -Encoding ascii
Write-Output $zip
