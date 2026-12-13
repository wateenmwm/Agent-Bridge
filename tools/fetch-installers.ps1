# Downloads the official installers into dist\installers and checks each SHA-256.
# The names, addresses and hashes must match the Installers class in src\Common.cs.
$ErrorActionPreference = 'Stop'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
$dir = Join-Path $PSScriptRoot '..\dist\installers'
New-Item -ItemType Directory -Force $dir | Out-Null
$files = @(
  @('tailscale-setup-1.106.5-amd64.msi', 'https://pkgs.tailscale.com/stable/tailscale-setup-1.106.5-amd64.msi', 'd1ac89d55bbc069f17edc3b8f6cb5f22c279b91b39bec9b6c3bda0de9e9aeb9d'),
  @('rustdesk-1.5.5-x86_64.msi', 'https://github.com/rustdesk/rustdesk/releases/download/1.5.5/rustdesk-1.5.5-x86_64.msi', 'ce62a2b8a9071c295eb7a8661854005caeca502a27d99fee377ebc5e775efa8b'),
  @('tailscale-setup-1.44.3-amd64.msi', 'https://pkgs.tailscale.com/stable/tailscale-setup-1.44.3-amd64.msi', 'd119ec69c3f4a38872a43345c95f87effff0d2285ae4a1fef37ff8adf5d50e58'),
  @('tailscale-setup-1.44.3-x86.msi', 'https://pkgs.tailscale.com/stable/tailscale-setup-1.44.3-x86.msi', '6d718e2979846b3452992a565babdbd0736aa45fd073c68dfb932631402e8a5d'),
  @('Windows6.1-KB2921916-x64.msu', 'https://pkgs.tailscale.com/mirror/Windows6.1-KB2921916-x64.msu', '39d978285d01ee4c0dfe9e2462bc4c948260aaf041aaa04faef3275f6d46a773'),
  @('Windows6.1-KB2921916-x86.msu', 'https://pkgs.tailscale.com/mirror/Windows6.1-KB2921916-x86.msu', '25bf6432519dd67c8c055cbecaa1139359024ec5dfac7c1ef6cec0ed06b327ea'),
  @('rustdesk-1.5.5-x86-sciter.exe', 'https://github.com/rustdesk/rustdesk/releases/download/1.5.5/rustdesk-1.5.5-x86-sciter.exe', 'dca7952826f226cded9840240f47064acfa851dcfaadfb7d34db6cc46617b1d2')
)
foreach ($f in $files) {
  $path = Join-Path $dir $f[0]
  if (-not (Test-Path $path)) { Write-Host "Downloading $($f[0])"; Invoke-WebRequest $f[1] -OutFile $path -UseBasicParsing }
  $got = (Get-FileHash $path -Algorithm SHA256).Hash.ToLower()
  if ($got -ne $f[2]) { Remove-Item $path; throw "$($f[0]) does not match the expected SHA-256." }
  Write-Host "$($f[0]) OK"
}
