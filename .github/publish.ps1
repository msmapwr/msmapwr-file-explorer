param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+$')]
    [string]$Version
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$dist = Join-Path $root 'artifacts/dist'
New-Item -ItemType Directory -Force -Path $dist | Out-Null

function Publish-DesktopApp([string]$Project, [string]$App, [string]$Product) {
    $output = Join-Path $root "artifacts/framework-$([guid]::NewGuid().ToString('N'))"
    dotnet publish (Join-Path $root $Project) -c Release -r win-x64 --self-contained false -o $output `
        -p:Platform=x64 -p:BaseOutputPath=bin/PublishBuild/ -p:WindowsPackageType=None -p:WindowsAppSDKSelfContained=false -p:Version=$Version
    if ($LASTEXITCODE) { throw "Publish failed ($LASTEXITCODE)" }
    $required = @("$App.exe","$App.dll","$App.runtimeconfig.json","$App.pri")
    if ($App -eq 'MFE') { $required += 'Assets/AppIcon.ico' }
    foreach ($file in $required) {
        if (!(Test-Path -LiteralPath (Join-Path $output $file))) { throw "Missing $file" }
    }
    $config = Get-Content (Join-Path $output "$App.runtimeconfig.json") -Raw | ConvertFrom-Json
    if (!($config.runtimeOptions.framework -or $config.runtimeOptions.frameworks)) {
        throw 'Expected a framework-dependent application'
    }
    $forbidden = 'coreclr.dll','hostfxr.dll','hostpolicy.dll','System.Private.CoreLib.dll','Microsoft.UI.Xaml.dll'
    foreach ($file in Get-ChildItem -LiteralPath $output -File -Recurse) {
        if ($file.Name -in $forbidden) { throw "Unexpected bundled runtime: $($file.Name)" }
    }
    $name = "$Product-v$Version-win-x64.zip"
    $zip = Join-Path $dist $name
    if (Test-Path -LiteralPath $zip) { throw "$name already exists" }
    [IO.Compression.ZipFile]::CreateFromDirectory($output, $zip, [IO.Compression.CompressionLevel]::SmallestSize, $false)
    $hash = (Get-FileHash -Algorithm SHA256 -LiteralPath $zip).Hash.ToLowerInvariant()
    Set-Content -LiteralPath "$zip.sha256" -Value "$hash  $name" -Encoding ascii
    Write-Output $zip
}

Publish-DesktopApp 'MFE.csproj' 'MFE' 'Msmapwr-File-Explorer'
Publish-DesktopApp 'GitApp/MsmapwrGit.csproj' 'MsmapwrGit' 'Msmapwr-Git'
