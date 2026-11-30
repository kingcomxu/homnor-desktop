$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$src = Join-Path $root 'src'
$out = Join-Path $root 'HomnorDesktop.exe'
$fx = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fx 'csc.exe'

if (-not (Test-Path $csc)) {
    throw "找不到 .NET Framework 编译器：$csc"
}

$refs = @(
    'mscorlib.dll',
    'System.dll',
    'System.Core.dll',
    'System.Drawing.dll',
    'System.Windows.Forms.dll',
    'System.Web.Extensions.dll',
    'System.IO.Compression.dll',
    'System.IO.Compression.FileSystem.dll'
)
$refArgs = @()
foreach ($name in $refs) {
    $refArgs += ('/r:' + (Join-Path $fx $name))
}
$wvLib = Join-Path $root 'lib/webview2'
foreach ($dll in @('Microsoft.Web.WebView2.Core.dll', 'Microsoft.Web.WebView2.WinForms.dll')) {
    $refArgs += ('/r:' + (Join-Path $wvLib $dll))
}

$sources = Get-ChildItem -Path $src -Filter '*.cs' -File | ForEach-Object { $_.FullName }
$resourceArgs = @(
    ('/resource:' + (Join-Path $src 'standard.template.json') + ',Homnor.StandardTemplate.json'),
    ('/resource:' + (Join-Path $src 'sun_gold.png') + ',Homnor.SunGold.png'),
    ('/resource:' + (Join-Path $wvLib 'Microsoft.Web.WebView2.Core.dll') + ',Homnor.WebView2.Core.dll'),
    ('/resource:' + (Join-Path $wvLib 'Microsoft.Web.WebView2.WinForms.dll') + ',Homnor.WebView2.WinForms.dll'),
    ('/resource:' + (Join-Path $wvLib 'WebView2Loader.x86.dll') + ',Homnor.WebView2Loader.x86.dll'),
    ('/resource:' + (Join-Path $wvLib 'WebView2Loader.x64.dll') + ',Homnor.WebView2Loader.x64.dll'),
    ('/resource:' + (Join-Path $wvLib 'WebView2Loader.arm64.dll') + ',Homnor.WebView2Loader.arm64.dll'),
    ('/resource:' + (Join-Path $src 'web/index.html') + ',Homnor.Web.index.html'),
    ('/resource:' + (Join-Path $src 'icon.ico') + ',Homnor.AppIcon.ico')
)
$tabIcons = @(
    'home.png|Homnor.TabHome.png',
    'home-white.png|Homnor.TabHomeWhite.png',
    'list.png|Homnor.TabList.png',
    'list-white.png|Homnor.TabListWhite.png',
    'card.png|Homnor.TabCard.png',
    'card-white.png|Homnor.TabCardWhite.png',
    'doc.png|Homnor.TabDoc.png',
    'doc-white.png|Homnor.TabDocWhite.png'
)
foreach ($icon in $tabIcons) {
    $parts = $icon.Split('|')
    $resourceArgs += ('/resource:' + (Join-Path (Join-Path $src 'tabbar') $parts[0]) + ',' + $parts[1])
}

$args = @(
    '/nologo',
    '/target:winexe',
    '/platform:anycpu',
    '/optimize+',
    '/debug-',
    '/codepage:65001',
    ('/win32icon:' + (Join-Path $src 'icon.ico')),
    ('/out:' + $out)
) + $resourceArgs + $refArgs + $sources

& $csc @args
if ($LASTEXITCODE -ne 0) { throw "编译失败，退出码 $LASTEXITCODE" }
Get-Item $out | Select-Object FullName, Length
