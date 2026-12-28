param(
    [string]$OutputIco = (Join-Path $PSScriptRoot '..\Assets\SnapAnchor.ico'),
    [string]$PreviewPng = (Join-Path $PSScriptRoot '..\Assets\SnapAnchor-tray-icon-preview.png'),
    [string]$DashboardPng = (Join-Path $PSScriptRoot '..\Assets\SnapAnchor-icon-512.png')
)

# Backward-compatible entry point; the editable SVG is the sole logo source.
$ErrorActionPreference = 'Stop'
& (Join-Path $PSScriptRoot 'generate-icon-assets.ps1')
$assets = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\Assets'))
foreach ($pair in @(
    @('SnapAnchor.ico', $OutputIco),
    @('SnapAnchor-tray-icon-preview.png', $PreviewPng),
    @('SnapAnchor-icon-512.png', $DashboardPng))) {
    $source = Join-Path $assets $pair[0]
    $destination = [IO.Path]::GetFullPath($pair[1])
    if ($source -ne $destination) { Copy-Item -LiteralPath $source -Destination $destination -Force }
}
