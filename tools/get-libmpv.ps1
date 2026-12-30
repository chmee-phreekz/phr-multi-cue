# Downloads the current LGPL build of libmpv into the "libmpv" folder, together with its license texts.
# Source: https://github.com/zhongfly/mpv-winbuild (keeps builds for about 30 days, so there is no fixed version to pin).
# The file is checked against the SHA-256 value that GitHub publishes for it.
#
#   powershell -ExecutionPolicy Bypass -File tools\get-libmpv.ps1
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12

$target = Join-Path (Split-Path $PSScriptRoot) 'libmpv'
$headers = @{ 'User-Agent' = 'libmpv-download' }
if ($env:GH_TOKEN) { $headers.Authorization = "Bearer $env:GH_TOKEN" }

$releases = Invoke-RestMethod 'https://api.github.com/repos/zhongfly/mpv-winbuild/releases?per_page=10' -Headers $headers
$asset = $releases | ForEach-Object { $_.assets } | Where-Object { $_.name -match '^mpv-dev-lgpl-x86_64-\d{8}-git-[0-9a-f]+\.7z$' } | Select-Object -First 1
if (-not $asset) { throw 'No LGPL build of libmpv found.' }
if ($asset.digest -notmatch '^sha256:([0-9a-f]{64})$') { throw "No SHA-256 value published for $($asset.name)." }
$expected = $Matches[1]
$commit = [regex]::Match($asset.name, 'git-([0-9a-f]+)').Groups[1].Value

$work = Join-Path ([IO.Path]::GetTempPath()) ('libmpv-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory $work | Out-Null
try {
    $archive = Join-Path $work 'libmpv.7z'
    Invoke-WebRequest $asset.browser_download_url -OutFile $archive -Headers @{ 'User-Agent' = 'libmpv-download' } -UseBasicParsing
    $actual = (Get-FileHash $archive -Algorithm SHA256).Hash.ToLowerInvariant()
    if ($actual -ne $expected) { throw "Checksum of $($asset.name) does not match: $actual" }

    # Windows' own tar reads 7z archives as well
    if (Get-Command 7z -ErrorAction SilentlyContinue) { 7z e -y "-o$work" $archive libmpv-2.dll | Out-Null }
    else { tar -xf $archive -C $work libmpv-2.dll }
    if ($LASTEXITCODE -ne 0) { throw 'Unpacking failed.' }

    $licenses = Join-Path $target 'licenses'
    New-Item -ItemType Directory $licenses -Force | Out-Null
    $texts = @{
        'mpv-LGPL-2.1.txt'    = "https://raw.githubusercontent.com/mpv-player/mpv/$commit/LICENSE.LGPL"
        'FFmpeg-LGPL-3.0.txt' = 'https://raw.githubusercontent.com/FFmpeg/FFmpeg/master/COPYING.LGPLv3'
        'FFmpeg-GPL-3.0.txt'  = 'https://raw.githubusercontent.com/FFmpeg/FFmpeg/master/COPYING.GPLv3'
    }
    foreach ($name in $texts.Keys) { Invoke-WebRequest $texts[$name] -OutFile (Join-Path $licenses $name) -UseBasicParsing }
    @"
libmpv-2.dll is a separate program library and not part of phr-multi-cue. You can replace it with your own build.

File:     $($asset.name)
SHA-256:  $expected
Build:    https://github.com/zhongfly/mpv-winbuild
Source:   https://github.com/mpv-player/mpv/tree/$commit

According to its publisher, this build of mpv is licensed under LGPL 2.1 or later and contains FFmpeg
(https://ffmpeg.org) under LGPL 3. LGPL 3 builds on the GPL 3 text, which is why that is included, too.
"@ | Set-Content (Join-Path $licenses 'libmpv.txt') -Encoding ASCII

    Move-Item (Join-Path $work 'libmpv-2.dll') (Join-Path $target 'libmpv-2.dll') -Force
}
finally { Remove-Item $work -Recurse -Force }
Write-Host "libmpv: $($asset.name)"
