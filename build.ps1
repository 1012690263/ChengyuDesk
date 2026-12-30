[CmdletBinding()]
param([switch]$Verify)

$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:SystemRoot 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler -PathType Leaf)) {
    throw 'The x64 .NET Framework C# compiler was not found.'
}

$src = Join-Path $PSScriptRoot 'src'
$web = Join-Path $PSScriptRoot 'web'
$sdk = Join-Path $PSScriptRoot 'vendor\WebView2'
$dist = Join-Path $PSScriptRoot 'dist'
if ($Verify) { $dist = Join-Path $PSScriptRoot 'tests\out' }
$exe = Join-Path $dist '澄屿桌面.exe'
$managed = @('Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll')
$runtime = $managed + @('WebView2Loader.dll', 'WebView2.LICENSE.txt', 'WebView2.NOTICE.txt')
foreach ($file in $runtime) {
    if (-not (Test-Path -LiteralPath (Join-Path $sdk $file) -PathType Leaf)) {
        throw "Missing WebView2 dependency in vendor\WebView2\$file"
    }
}

$sources = @(Get-ChildItem -LiteralPath $src -Filter '*.cs' -File | Sort-Object Name)
$assets = @(Get-ChildItem -LiteralPath $web -File | Sort-Object Name)
if (-not $sources.Count -or -not $assets.Count) {
    throw 'At least one src/*.cs source file and one web/* asset are required.'
}

$options = @(
    '/nologo', '/noconfig', '/target:winexe', '/platform:x64', '/optimize+',
    '/langversion:5', '/codepage:65001', "/out:$exe",
    '/reference:System.dll', '/reference:System.Core.dll', '/reference:System.Drawing.dll',
    '/reference:System.Windows.Forms.dll', '/reference:System.Web.Extensions.dll',
    '/reference:System.Management.dll', '/reference:System.Net.Http.dll',
    '/reference:Microsoft.CSharp.dll', '/reference:System.Xml.dll',
    '/reference:System.Runtime.dll', '/reference:System.Runtime.WindowsRuntime.dll'
)
$winMeta = Join-Path $env:SystemRoot 'System32\WinMetadata'
foreach ($wm in @('Windows.Foundation.winmd', 'Windows.Media.winmd', 'Windows.Storage.winmd', 'Windows.Devices.winmd')) {
    $wmPath = Join-Path $winMeta $wm
    if (Test-Path -LiteralPath $wmPath -PathType Leaf) {
        $options += "/reference:$wmPath"
    }
}
foreach ($file in $managed) {
    $options += '/reference:' + (Join-Path $sdk $file)
}
foreach ($file in $assets) {
    $options += "/resource:$($file.FullName),web.$($file.Name)"
}
$manifest = Join-Path $src 'app.manifest'
$icon = Join-Path $src 'app.ico'
if (Test-Path -LiteralPath $manifest -PathType Leaf) { $options += "/win32manifest:$manifest" }
if (Test-Path -LiteralPath $icon -PathType Leaf) { $options += "/win32icon:$icon" }
$options += $sources.FullName
if ($Verify) { $options += Join-Path $PSScriptRoot 'tests\Verify.cs' }

New-Item -ItemType Directory -Path $dist -Force | Out-Null
& $compiler @options
if ($LASTEXITCODE -ne 0) { throw "Compilation failed (csc exit $LASTEXITCODE)." }
foreach ($file in $runtime) {
    $from = Join-Path $sdk $file
    $to = Join-Path $dist $file
    if ((Test-Path -LiteralPath $to) -and
        ((Get-FileHash -LiteralPath $to).Hash -eq (Get-FileHash -LiteralPath $from).Hash)) {
        continue
    }
    Copy-Item -LiteralPath $from -Destination $to -Force
}
if ($Verify) {
    & $compiler /nologo /target:winexe /platform:x64 "/out:$dist\LaunchProbe.exe" "$PSScriptRoot\tests\LaunchProbe.cs"
    if ($LASTEXITCODE -ne 0) { throw "LaunchProbe compilation failed" }
}
if (Test-Path -LiteralPath "$PSScriptRoot\使用说明.txt") {
    Copy-Item -LiteralPath "$PSScriptRoot\使用说明.txt" -Destination $dist -Force
}
Write-Host "Built $exe with $($assets.Count) embedded assets."
