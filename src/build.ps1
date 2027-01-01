$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$out = Join-Path $root 'bin'
New-Item -ItemType Directory -Force -Path $out | Out-Null

$refs = @(
  (Join-Path $fw 'WPF\PresentationFramework.dll'),
  (Join-Path $fw 'WPF\PresentationCore.dll'),
  (Join-Path $fw 'WPF\WindowsBase.dll'),
  (Join-Path $fw 'System.Xaml.dll'),
  (Join-Path $fw 'System.dll'),
  (Join-Path $fw 'System.Core.dll'),
  (Join-Path $fw 'System.Drawing.dll'),
  (Join-Path $fw 'System.IO.Compression.dll'),
  (Join-Path $fw 'System.IO.Compression.FileSystem.dll'),
  (Join-Path $fw 'System.Windows.Forms.dll')
)

$args = @('/nologo', '/target:winexe', '/platform:anycpu', '/optimize+', '/warn:4', '/codepage:65001')
if ($env:DESKDRAWER_PUBLIC -eq '1') { $args += '/define:DESKDRAWER_PUBLIC' }
$args += '/win32manifest:' + (Join-Path $root 'app.manifest')
    $icon = Join-Path $root 'assets\icon\DeskDrawer.ico'
    if (Test-Path $icon) {
      $args += '/win32icon:' + $icon
      $args += '/resource:' + $icon + ',DeskDrawer.ico'
    }
    $sponsorAssets = @(
      @('assets\sponsor\alipay.png', 'DeskDrawer.sponsor.alipay.png'),
      @('assets\sponsor\wechat.png', 'DeskDrawer.sponsor.wechat.png')
    )
    foreach ($sa in $sponsorAssets) {
      $sp = Join-Path $root $sa[0]
      if (-not (Test-Path $sp)) { throw "sponsor asset missing: $sp" }
      $args += '/resource:' + $sp + ',' + $sa[1]
    }
$args += '/out:' + (Join-Path $out 'DeskDrawer.exe')
foreach ($r in $refs) { $args += '/r:' + $r }
$srcFiles = Get-ChildItem -Path $root -Filter 'DeskDrawer*.cs' | Sort-Object Name
foreach ($f in $srcFiles) { $args += $f.FullName }

# v105g: compile the true-glass pixel shader offline (no SDK needed; uses d3dcompiler_47 via helper).
$shaderc = Join-Path $root '_dev\glass_routes\bin\shaderc.exe'
$hlsl = Join-Path $root 'glass_live.hlsl'
$psRoot = Join-Path $root 'glass.ps'
$psBin = Join-Path $out 'glass.ps'
if ((Test-Path $shaderc) -and (Test-Path $hlsl)) {
  & $shaderc $hlsl $psBin ps_3_0 main
  if ($LASTEXITCODE -ne 0 -or -not (Test-Path $psBin)) { throw "shader compile failed: $LASTEXITCODE" }
  Copy-Item $psBin $psRoot -Force
  Write-Host ("OK -> " + $psBin + " (" + (Get-Item $psBin).Length + " B)")
} elseif (Test-Path $psRoot) {
  Copy-Item $psRoot $psBin -Force
  Write-Host ("OK -> " + $psBin + " (cached)")
} else {
  throw "glass.ps missing and shaderc/hlsl not found"
}

& (Join-Path $fw 'csc.exe') $args
if ($LASTEXITCODE -ne 0) { throw "csc failed: $LASTEXITCODE" }
Write-Host "OK -> $(Join-Path $out 'DeskDrawer.exe')"
