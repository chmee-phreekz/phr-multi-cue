# Starts the built app on Windows and operates it: TCP commands, mouse and keyboard, with real playback through libmpv.
# Outputs run as test windows. Writes screenshots and the app's data folder to -Out.
# It replaces the settings and lists of the current user, so it only runs on a build server unless -Force is given.
param([Parameter(Mandatory)][string]$App, [Parameter(Mandatory)][string]$Out, [switch]$Force)
$ErrorActionPreference = 'Stop'
if (-not $env:CI -and -not $Force) { throw 'This test overwrites your settings and lists. Use -Force to run it anyway.' }

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Windows.Forms, System.Drawing
Add-Type @'
using System; using System.Runtime.InteropServices; using System.Text;
public static class W {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int x, int y, int d, IntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte k, byte s, uint f, IntPtr e);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string c, string t);
  [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr a, int x, int y, int w, int t, uint f);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  public delegate bool P(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr p, P f, IntPtr l);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
  public static string Children(IntPtr p) {
    var b = new StringBuilder();
    EnumChildWindows(p, (h, l) => { var c = new StringBuilder(64); GetClassName(h, c, 64); RECT r; GetWindowRect(h, out r);
      b.AppendLine(c + "|" + IsWindowVisible(h) + "|" + r.L + "," + r.T + "|" + (r.R - r.L) + "x" + (r.B - r.T)); return true; }, IntPtr.Zero);
    return b.ToString(); }
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)] public struct DM {
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string n; public short a, b, size, c; public int fields, x, y, o, fo; public short d1, d2, d3, d4, d5;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string fn; public short lp; public int bpp, w, h, fl, hz, i1, i2, i3, i4, i5, i6, i7, i8; }
  [DllImport("user32.dll", CharSet = CharSet.Ansi)] public static extern int ChangeDisplaySettingsA(ref DM d, int f);
  public static int Resize(int w, int h) { var d = new DM(); d.size = (short)Marshal.SizeOf(typeof(DM)); d.fields = 0x180000; d.w = w; d.h = h; return ChangeDisplaySettingsA(ref d, 0); }
}
'@
[W]::SetProcessDPIAware() | Out-Null
"Display change: $([W]::Resize(1920, 1080)), now $([Windows.Forms.SystemInformation]::PrimaryMonitorSize)"

New-Item -ItemType Directory $Out -Force | Out-Null
$Out = (Resolve-Path $Out).Path
$App = (Resolve-Path $App).Path
$data = Join-Path $env:APPDATA 'phr-multi-cue'
$old = Join-Path $env:APPDATA 'av-multi-cue'
$script:failed = @()

function Check([string]$what, $ok, $detail = '') {
    if ($ok) { Write-Host "ok    $what" }
    else { Write-Host "FAIL  $what  $detail"; $script:failed += $what }
}
function Shot([string]$name) {
    $b = [Windows.Forms.SystemInformation]::VirtualScreen
    $bmp = New-Object Drawing.Bitmap $b.Width, $b.Height
    $g = [Drawing.Graphics]::FromImage($bmp)
    try { $g.CopyFromScreen($b.Location, [Drawing.Point]::Empty, $b.Size) } catch { Write-Host "Screenshot: $_" }
    $bmp.Save((Join-Path $Out "$name.png")); $tmpj = Join-Path $env:TEMP 'x.jpg'; $bmp.Save($tmpj, [Drawing.Imaging.ImageFormat]::Jpeg); if ($name -match '^(02|04|12|14)') { Write-Host "SHOT $name $([Convert]::ToBase64String([IO.File]::ReadAllBytes($tmpj)))" }; $g.Dispose(); $bmp.Dispose()
}
function Api([string]$command) {
    $c = New-Object Net.Sockets.TcpClient
    $c.Connect('127.0.0.1', 9300)
    try {
        $s = $c.GetStream(); $s.ReadTimeout = 20000
        $b = [Text.Encoding]::UTF8.GetBytes("$command`n"); $s.Write($b, 0, $b.Length)
        return (New-Object IO.StreamReader $s, ([Text.Encoding]::UTF8)).ReadLine()
    } finally { $c.Close() }
}
function Until([scriptblock]$test, [double]$seconds = 8) {
    $end = (Get-Date).AddSeconds($seconds)
    do { try { if (& $test) { return $true } } catch { }; Start-Sleep -Milliseconds 150 } while ((Get-Date) -lt $end)
    return $false
}
function Saved([int]$output = 1) {
    $file = if ($output -eq 1) { 'playlist.json' } else { "playlist$output.json" }
    # Assign first: Windows PowerShell otherwise returns a JSON array as one single element
    $list = [IO.File]::ReadAllText((Join-Path $data $file)) | ConvertFrom-Json
    return $list
}
function Names { (Saved | ForEach-Object { [IO.Path]::GetFileName($_.Path) }) -join ',' }
function Start-App([string]$arguments = '') {
    if ($arguments) { $script:p = Start-Process $App $arguments -PassThru } else { $script:p = Start-Process $App -PassThru }
    $up = Until { (Api 'OUTPUTS') -like 'OK*' } 60
    $script:p.Refresh()
    $script:win = [Windows.Automation.AutomationElement]::FromHandle($script:p.MainWindowHandle)
    return $up
}
function Stop-App {
    $script:p.CloseMainWindow() | Out-Null
    $closed = $script:p.WaitForExit(15000)
    if (-not $closed) { $script:p.Kill() }
    return $closed
}
function Find([string]$name, [string]$type = '', $root = $script:win) {
    $A = [Windows.Automation.AutomationElement]
    $cond = New-Object Windows.Automation.PropertyCondition $A::NameProperty, $name
    foreach ($e in $root.FindAll('Descendants', $cond)) {
        if ($type -and $e.Current.ControlType.ProgrammaticName -ne "ControlType.$type") { continue }
        if (-not $e.Current.IsOffscreen -and $e.Current.BoundingRectangle.Width -gt 0) { return $e }
    }
}
function ById([string]$id) {
    return $script:win.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::AutomationIdProperty), $id))
}
# Text of an open tooltip; it is a window of its own
function FindLike([string]$pattern) {
    $cond = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ProcessIdProperty), $script:p.Id
    foreach ($w in [Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $cond)) {
        foreach ($e in @($w) + @($w.FindAll('Descendants', [Windows.Automation.Condition]::TrueCondition))) { if ($e.Current.Name -like $pattern) { return $e } }
    }
}
function MoveTo([double]$x, [double]$y) { [W]::SetCursorPos([int]$x, [int]$y) | Out-Null; Start-Sleep -Milliseconds 40 }
function Down { [W]::mouse_event(2, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 40 }
function Up { [W]::mouse_event(4, 0, 0, 0, [IntPtr]::Zero); Start-Sleep -Milliseconds 150 }
function ClickAt([double]$x, [double]$y) { MoveTo $x $y; Down; Up }
function Click([string]$name, [string]$type = 'Button') {
    $e = $null
    if (-not (Until { $script:hit = Find $name $type; $script:hit } 5)) { Check "find $type '$name'" $false; return }
    $r = $script:hit.Current.BoundingRectangle
    ClickAt ($r.X + $r.Width / 2) ($r.Y + $r.Height / 2)
}
function Row([int]$number) {
    $cond = New-Object Windows.Automation.PropertyCondition ([Windows.Automation.AutomationElement]::ControlTypeProperty), ([Windows.Automation.ControlType]::ListItem)
    return $script:win.FindAll('Descendants', $cond)[$number - 1].Current.BoundingRectangle
}
function ClickRow([int]$number) { $r = Row $number; ClickAt ($r.X + 180) ($r.Y + $r.Height / 2) }
function Keys([string]$keys) { [Windows.Forms.SendKeys]::SendWait($keys); Start-Sleep -Milliseconds 250 }
function Monitors {
    $all = [W]::Children($script:p.MainWindowHandle) -split "`r?`n"
    $size = { param($class) ($all | Where-Object { $_ -like "$class|True*" } | ForEach-Object { ($_ -split '\|')[3] }) -join ' ' }
    $hosts = & $size 'Static'
    Write-Host "      monitors: $hosts"
    return $hosts -match '^(\d+x\d+) \1$' -and $hosts -eq (& $size 'mpv')
}
function State([int]$output = 1) { ((Api "OUT$output POLL") -replace '^OK POLL ', '').Split(';') }

# ---------------------------------------------------------------- Data as version 0.9.5 stored it, in the folder of the older name
$media = Join-Path $env:TEMP 'phr-media'
foreach ($d in $data, $old, $media) { if (Test-Path $d) { Remove-Item $d -Recurse -Force } }
New-Item -ItemType Directory $old, $media | Out-Null
$repo = Split-Path $PSScriptRoot
foreach ($n in 'a', 'b', 'c') { Copy-Item (Join-Path $repo 'TestMedia\Sync-Test_1080p50_20s.mp4') "$media\$n.mp4" }
Copy-Item (Join-Path $repo 'Assets\File-removed.png') "$media\still.png"
function Item([string]$name, [string]$mode, [string]$end, [double]$start = 0, [double]$stop = 0) {
    $video = $name -like '*.mp4'
    return [ordered]@{ Path = "$media\$name"; Duration = $(if ($video) { 20.0 } else { 10.0 }); Fps = $(if ($video) { 50.0 } else { 25.0 }); VideoCodec = 'H264'; AudioCodec = 'AAC'
        Width = 1920; Height = 1080; HasVideo = $true; HasAudio = $video; IsImage = -not $video; FileStart = $null; VideoEnd = $null; Stamp = $null
        Mode = $mode; EndAction = $end; StartSec = $start; EndSec = $stop; Muted = $false; VolumeDb = 0.0 }
}
$fields = (Item 'a.mp4' 'Once' 'Stop').Keys | Sort-Object
$list1 = @((Item 'a.mp4' 'Loop' 'Stop'), (Item 'b.mp4' 'Once' 'Next' 2 5), (Item 'still.png' 'Once' 'Pause'), (Item 'c.mp4' 'Once' 'Stop'), (Item 'gone.mp4' 'Once' 'Stop'))
$long = "2026-12-30_Conference_Opening-Trailer_Main-Stage_$('very-long-' * 9)name_1080p50_v12_final.mp4"
Copy-Item "$media\b.mp4" "$media\$long"
$list2 = @((Item 'c.mp4' 'Loop' 'Stop'), (Item 'a.mp4' 'Once' 'Stop'), (Item $long 'Once' 'Stop'))
$utf8 = New-Object Text.UTF8Encoding $false
[IO.File]::WriteAllText("$old\playlist.json", (ConvertTo-Json $list1), $utf8)
[IO.File]::WriteAllText("$old\playlist2.json", (ConvertTo-Json $list2), $utf8)
$settings = @{ Outputs = @(@{ Screen = 'WINDOW'; AudioDevice = '' }, @{ Screen = 'WINDOW'; AudioDevice = '' }); HwDec = 'auto-safe'; ApiEnabled = $true; ApiPort = 9300; Language = 'en'; WatchFolder = ''; LastWatchedFolder = '' }
[IO.File]::WriteAllText("$old\settings.json", (ConvertTo-Json $settings -Depth 4), $utf8)

try {
    # ---------------------------------------------------------------- Start, lists, API
    Check 'app starts and answers on port 9300' (Start-App)
    Start-Sleep 2
    Check 'settings and lists taken over from av-multi-cue' ((Api 'LIST') -like 'OK LIST 1;5|a.mp4;*||2;3|c.mp4;*') (Api 'LIST')
    [W]::SetForegroundWindow($p.MainWindowHandle) | Out-Null; Start-Sleep 1
    Api 'PLAY 4' | Out-Null; Start-Sleep 3; Api 'PLAY 1' | Out-Null; Until { (State)[1] -eq '1' } | Out-Null; Start-Sleep 1
    Click 'T-10'
    foreach ($i in 1..32) { $w = [Diagnostics.Stopwatch]::StartNew(); $s = Api 'POLL'; Write-Host "DIAG $($w.ElapsedMilliseconds) ms $s"; Start-Sleep -Milliseconds 500 }
    $d = @(Get-Content "$env:TEMP\diag.txt"); $at = [Array]::IndexOf($d, ($d | Where-Object { $_ -like '*seek*' } | Select-Object -First 1))
    $d[($at - 10)..($at + 90)] | ForEach-Object { "DG $_" }
    Get-ChildItem "$env:TEMP\mpv1-*.txt" | ForEach-Object { "ML ===== $($_.Name)"; Get-Content $_ -Encoding UTF8 | Where-Object { $_ -notmatch 'edl://' } | Select-Object -Last 90 | ForEach-Object { "ML " + $_.Substring(0, [Math]::Min(170, $_.Length)) } }
    exit 1
    Check 'active outputs' ((Api 'OUTPUTS') -eq 'OK OUTPUTS 1,2') (Api 'OUTPUTS')
    [W]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
    Start-Sleep 1
    Shot '01-start'
    "Child windows:`n$([W]::Children($p.MainWindowHandle))"
    Check 'both monitors are filled by mpv' (Monitors)
    Check 'the other output has its own, hidden monitors' (([W]::Children($p.MainWindowHandle) -split "`r?`n" | Where-Object { $_ -like 'Static|False*' }).Count -eq 2)

    Check 'PLAY 1' ((Api 'PLAY 1') -eq 'OK PLAY 1')
    Check 'output 1 is playing' (Until { (State)[0] -eq 'PLAYING' })
    $t1 = (State)[3]; Start-Sleep 2; $t2 = (State)[3]
    Check 'time advances' ($t1 -match '^\d\d:\d\d:\d\d:\d\d$' -and $t2 -gt $t1) "$t1 $t2"
    Shot '02-playing'
    # Every digit takes the same space, otherwise the times would jitter while they run
    $widths = @{}
    foreach ($i in 1..15) {
        foreach ($id in 'ElapsedText', 'RemText') { $r = (ById $id).Current; $widths["$id $($r.BoundingRectangle.X) $($r.BoundingRectangle.Width)"] = $r.Name }
        Start-Sleep -Milliseconds 130
    }
    Check 'running times keep their place and width' ($widths.Count -eq 2) ($widths.Keys -join ', ')
    Check 'output 2 is independent' ((State 2)[0] -eq 'NONE')
    Check 'PAUSE ON' ((Api 'PAUSE ON') -eq 'OK PAUSE' -and (State)[0] -eq 'PAUSED')
    Check 'PLAY resumes' ((Api 'PLAY') -eq 'OK PLAY' -and (State)[0] -eq 'PLAYING')
    Api 'PLAY 2' | Out-Null
    Check 'PLAY 2 with start and end' (Until { $s = State; $s[1] -eq '2' -and $s[4] -eq '00:00:03:00' }) (Api 'POLL')
    Check 'At end: Next starts item 3' (Until { (State)[1] -eq '3' } 20) (Api 'POLL')
    Api 'PLAY 5' | Out-Null
    Check 'missing file shows the replacement image for 5 seconds' (Until { $s = State; $s[0] -eq 'PLAYING' -and $s[1] -eq '5' -and $s[4] -like '00:00:05:*' }) (Api 'POLL')
    Check 'OUT0 PLAY 1' ((Api 'OUT0 PLAY 1') -eq 'OK PLAY 1')
    Check 'both outputs play' (Until { (State 1)[0] -eq 'PLAYING' -and (State 2)[0] -eq 'PLAYING' -and (State 1)[1] -eq '1' }) (Api 'OUT0 POLL')
    Start-Sleep 1
    # Test windows to the front for a look at the clean output
    $o1 = [W]::FindWindow('Static', 'Output 1 (test window)'); $o2 = [W]::FindWindow('Static', 'Output 2 (test window)')
    [W]::SetWindowPos($o1, [IntPtr](-1), 0, 40, 0, 0, 0x11) | Out-Null; [W]::SetWindowPos($o2, [IntPtr](-1), 960, 500, 0, 0, 0x11) | Out-Null
    Start-Sleep 1; Shot '03-outputs'
    "Output 1:`n$([W]::Children($o1))"
    [W]::SetWindowPos($o1, [IntPtr]1, 0, 0, 0, 0, 0x13) | Out-Null; [W]::SetWindowPos($o2, [IntPtr]1, 0, 0, 0, 0, 0x13) | Out-Null
    foreach ($o in $o1, $o2) { [W]::SetWindowPos($o, [IntPtr](-2), 0, 0, 0, 0, 0x13) | Out-Null; [W]::SetWindowPos($o, [IntPtr]1, 0, 0, 0, 0, 0x13) | Out-Null }
    Check 'OUT0 STOP' ((Api 'OUT0 STOP') -eq 'OK STOP' -and (State 1)[0] -eq 'NONE' -and (State 2)[0] -eq 'NONE') (Api 'OUT0 POLL')

    # ---------------------------------------------------------------- Mouse and keyboard
    [W]::SetForegroundWindow($p.MainWindowHandle) | Out-Null
    Click 'Output 1'
    ClickRow 2; Start-Sleep -Milliseconds 800
    Shot '04-selected'
    Keys '{PGDN}'
    Check 'presenter key Page Down starts the selected item' (Until { (State)[1] -eq '2' }) (Api 'POLL')
    Keys '{PGUP}'
    Check 'presenter key Page Up goes back' (Until { (State)[1] -eq '1' }) (Api 'POLL')
    Keys '{RIGHT}'
    Check 'right arrow goes on' (Until { (State)[1] -eq '2' }) (Api 'POLL')

    Api 'PLAY 4' | Out-Null; Until { $s = State; $s[1] -eq '4' -and $s[3] -gt '00:00:00:20' } | Out-Null
    Click 'T-10'
    Check 'T-10 jumps to 10 seconds before the end' (Until { $s = State; $s[0] -eq 'PLAYING' -and $s[5] -ge '00:00:08:00' -and $s[5] -le '00:00:10:00' } 2) (Api 'POLL')
    Api 'PAUSE ON' | Out-Null; Click 'T-10'; Start-Sleep -Milliseconds 500
    Check 'T-10 while paused' ((State)[0] -eq 'PAUSED' -and (State)[5] -eq '00:00:10:00') (Api 'POLL')
    Api 'PLAY 1' | Out-Null; Until { (State)[1] -eq '1' } | Out-Null; Start-Sleep 1
    Click 'T-10'
    Check 'T-10 in a loop, which then goes on' ((Until { (State)[5] -ge '00:00:08:00' -and (State)[5] -le '00:00:10:00' } 2) -and (Until { (State)[5] -ge '00:00:15:00' } 14)) (Api 'POLL')

    # Next out of a running loop, with another item in the preview: the switch must be immediate and leave the preview alone
    ClickRow 1; Start-Sleep 1; Click 'Play'; Until { (State)[1] -eq '1' } | Out-Null; Start-Sleep 5
    $w = [Diagnostics.Stopwatch]::StartNew(); [Windows.Forms.SendKeys]::SendWait('{RIGHT}')
    $switched = Until { (State)[1] -eq '2' }; $ms = $w.ElapsedMilliseconds
    Write-Host "      next out of a loop: $ms ms"
    Check 'next out of a loop is immediate' ($switched -and $ms -lt 1000) "$ms ms"
    Check 'the preview keeps the selected item' ((ById 'CueName').Current.Name -eq 'a.mp4') (ById 'CueName').Current.Name

    # After using the preview, keys must still act on the output and not on the preview
    Api 'PLAY 1' | Out-Null; Until { (State)[1] -eq '1' } | Out-Null
    Click 'Play the preview'; Start-Sleep -Milliseconds 700; Click 'Pause the preview'; Start-Sleep -Milliseconds 300
    Keys ' '; Start-Sleep -Milliseconds 500
    Check 'space does not start the preview after a click on its button' ($null -eq (Find 'Pause the preview' 'Button'))
    Click 'Position in the preview' 'Slider'
    Keys '{RIGHT}'
    Check 'right arrow goes on after using the preview slider' (Until { (State)[1] -eq '2' }) (Api 'POLL')
    Api 'STOP' | Out-Null

    ClickRow 2
    Click 'Start time hh:mm:ss:ff' 'Edit'
    Keys '00:00:01:00{ENTER}'
    Check 'typing a start time' (Until { (Saved)[1].StartSec -eq 1 }) (Saved)[1].StartSec
    Check 'the preview shows start, end and full length' ((ById 'CueStartText').Current.Name -eq '00:00:01:00' -and (ById 'CueEndText').Current.Name -eq '00:00:05:00' -and (ById 'CueTotalText').Current.Name -eq '/ 00:00:20:00') "$((ById 'CueStartText').Current.Name) $((ById 'CueEndText').Current.Name) $((ById 'CueTotalText').Current.Name)"
    Shot '04-times'
    Click 'Start time hh:mm:ss:ff' 'Edit'
    Keys '^aabc{ENTER}'
    $box = Find 'Start time hh:mm:ss:ff' 'Edit'
    $text = $box.GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value
    Check 'invalid time is reset' ($text -eq '00:00:01:00' -and (Saved)[1].StartSec -eq 1) $text
    Keys '{RIGHT}'
    Check 'arrow keys stay in the text field' ((State)[0] -eq 'NONE') (Api 'POLL')

    $A = [Windows.Automation.AutomationElement]
    $level = $win.FindAll('Descendants', (New-Object Windows.Automation.PropertyCondition $A::ControlTypeProperty, ([Windows.Automation.ControlType]::Slider))) | Where-Object { $_.Current.Name -like 'Level*' } | Select-Object -First 1
    $r = $level.Current.BoundingRectangle
    MoveTo ($r.X + $r.Width / 2) ($r.Y + $r.Height / 2); Down; MoveTo ($r.X + $r.Width / 2 - 10) ($r.Y + $r.Height / 2); MoveTo ($r.X + 9) ($r.Y + $r.Height / 2); Up
    Check 'dragging the level slider' (Until { (Saved)[1].VolumeDb -eq -12 }) (Saved)[1].VolumeDb
    [W]::mouse_event(0x800, 0, 0, 120, [IntPtr]::Zero); Start-Sleep -Milliseconds 300
    Check 'mouse wheel on the level' ((Saved)[1].VolumeDb -eq -11.5) (Saved)[1].VolumeDb
    Check 'other items keep their level' (@(Saved | Where-Object { $_.VolumeDb -ne 0 }).Count -eq 1)
    Click "Mute this item's audio"
    Check 'mute' (Saved)[1].Muted

    Click 'What happens after this item'; Start-Sleep -Milliseconds 400
    Shot '05-at-end-menu'
    Keys '{DOWN}{ENTER}'
    Check 'At end menu: Loop' (Until { (Saved)[1].Mode -eq 'Loop' }) (Saved)[1].Mode

    # Released right after the last step: the row must still land under the mouse pointer
    $a = Row 1; $b = Row 3
    foreach ($step in @(@($a, $b, 'b.mp4,still.png,a.mp4,c.mp4,gone.mp4', 'down'), @($b, $a, 'a.mp4,b.mp4,still.png,c.mp4,gone.mp4', 'up'))) {
        MoveTo ($step[0].X + 180) ($step[0].Y + 22); Down
        MoveTo ($step[0].X + 180) ($step[0].Y + 34); Start-Sleep -Milliseconds 300
        [W]::SetCursorPos([int]($step[1].X + 180), [int]($step[1].Y + 22)) | Out-Null; Up
        Check "quick drag $($step[3])" (Until { (Names) -eq $step[2] }) (Names)
    }
    $before = Names
    $a = Row 1; $b = Row 3
    MoveTo ($a.X + 180) ($a.Y + 22); Down
    foreach ($i in 1..8) { MoveTo ($a.X + 180) ($a.Y + 22 + ($b.Y - $a.Y) * $i / 8) }
    Up
    Check 'dragging a row from 1 to 3' (Until { (Names) -eq 'b.mp4,still.png,a.mp4,c.mp4,gone.mp4' }) "$before -> $(Names)"
    Keys '%{UP}'
    Check 'Alt+Up moves the selected row' (Until { (Names) -eq 'b.mp4,a.mp4,still.png,c.mp4,gone.mp4' }) (Names)
    Keys '{DEL}'
    Check 'Delete removes the selected row' (Until { (Names) -eq 'b.mp4,still.png,c.mp4,gone.mp4' }) (Names)
    Keys '{DEL}'
    Check 'the next row is selected for a second Delete' (Until { (Names) -eq 'b.mp4,c.mp4,gone.mp4' }) (Names)
    Shot '06-removed'
    Keys '^z^z'
    Check 'Ctrl+Z twice brings both back' (Until { (Names) -eq 'b.mp4,a.mp4,still.png,c.mp4,gone.mp4' }) (Names)

    $width = (Row 1).Width
    Click 'Output 2'; Start-Sleep -Milliseconds 700
    Shot '07-output-2'
    $r = Row 3
    Check 'a long file name does not widen the list' ($r.Width -eq $width -and $r.Right -lt $win.Current.BoundingRectangle.Right) "$($r.Width) instead of $width"
    MoveTo ($r.X + 180) ($r.Y + 22); Start-Sleep -Milliseconds 1500
    Check 'the tooltip shows the whole name and the file details' ($null -ne (FindLike "$long*1920*MB*"))
    Shot '07b-tooltip'
    Check 'monitors of output 2 have the right size' (Monitors)
    Click 'Output 1'

    # ---------------------------------------------------------------- Settings
    Click 'Settings'; Start-Sleep 1
    Shot '08-settings'
    Check 'monitors are hidden behind the settings' (@([W]::Children($p.MainWindowHandle) -split "`r?`n" | Where-Object { $_ -like 'Static|True*' }).Count -eq 0)
    Keys '{PGDN}'
    Check 'presenter keys do nothing while the settings are open' ((State)[0] -eq 'NONE') (Api 'POLL')
    Click 'Start sync test'
    $slowest = 0
    foreach ($i in 1..12) {
        $w = [Diagnostics.Stopwatch]::StartNew(); Api 'OUT0 POLL' | Out-Null
        $slowest = [Math]::Max($slowest, $w.ElapsedMilliseconds); Start-Sleep -Milliseconds 300
    }
    Write-Host "      slowest API reply during the common start: $slowest ms"
    Check 'API keeps answering during the common start' ($slowest -lt 4000) "$slowest ms"
    Shot '08b-sync-test'
    Check 'sync test runs on both outputs' (Until { (State 1)[0] -eq 'PLAYING' -and (State 2)[0] -eq 'PLAYING' -and (State 1)[1] -eq '0' } 15) (Api 'OUT0 POLL')
    Click 'Stop sync test'
    Click 'Watch folder'; Start-Sleep -Milliseconds 400; Shot '09-watch-folder'
    Click 'Companion'; Start-Sleep -Milliseconds 400; Shot '10-companion'
    Click 'General'; Start-Sleep -Milliseconds 400
    Click 'Language / Sprache' 'ComboBox'; Start-Sleep -Milliseconds 500; Shot '11-language'
    Keys '{DOWN}{ENTER}'
    Click 'Save'; Start-Sleep 1
    Check 'language is saved' (Until { ([IO.File]::ReadAllText("$data\settings.json") | ConvertFrom-Json).Language -eq 'de' })
    Check 'labels change at once' ($null -ne (Find 'Einstellungen' 'Button'))
    Shot '12-german'
    Click 'Einstellungen'; Start-Sleep -Milliseconds 500
    Keys '{ESC}'; Start-Sleep -Milliseconds 500
    Check 'Esc closes the settings' ($null -eq (Find 'Abbrechen' 'Button'))

    # ---------------------------------------------------------------- Window sizes
    Click 'Maximieren oder verkleinern'; Start-Sleep 1; Shot '13-maximized'
    Click 'Maximieren oder verkleinern'; Start-Sleep 1
    [W]::SetWindowPos($p.MainWindowHandle, [IntPtr]::Zero, 60, 60, 1160, 760, 0x14) | Out-Null; Start-Sleep 1
    Shot '14-small'
    Check 'monitors follow the window size' (Monitors)

    Check 'app closes' (Stop-App)
    $saved = Saved
    Check 'list file keeps its format' ((($saved[0].PSObject.Properties.Name | Sort-Object) -join ',') -eq ($fields -join ',')) (($saved[0].PSObject.Properties.Name | Sort-Object) -join ',')

    # ---------------------------------------------------------------- Watch folder from the command line
    $watch = Join-Path $media 'watch folder'
    New-Item -ItemType Directory "$watch\Display2" | Out-Null
    Copy-Item "$media\b.mp4" "$watch\Display2\10.mp4"; Copy-Item "$media\b.mp4" "$watch\Display2\2.mp4"
    Check 'app starts again' (Start-App "--watchfolder `"$watch`" enable")
    Check 'watch folder fills output 2 in numeric order' (Until { (Api 'LIST 2') -match '2\.mp4;.*\|10\.mp4;' } 20) (Api 'LIST 2')
    Start-Sleep 1; [W]::SetForegroundWindow($p.MainWindowHandle) | Out-Null; Click 'Output 2'; Start-Sleep 1
    Shot '15-watchfolder'
    Check 'app closes again' (Stop-App)
}
catch { Check "test script: $_ $($_.ScriptStackTrace)" $false; Shot '99-error' }
finally {
    if (-not $p.HasExited) { $p.Kill() }
    if (Test-Path $data) { Copy-Item $data (Join-Path $Out 'data') -Recurse -Force }
}

$log = Join-Path $data 'error.log'
if (Test-Path $log) { "error.log:"; Get-Content $log -Encoding UTF8 }
Check 'no unhandled exception' (-not (Test-Path $log) -or -not (Select-String $log -Pattern 'Unbehandelte Ausnahme' -Quiet))
if ($failed) { Write-Host "$($failed.Count) checks failed."; exit 1 }
Write-Host 'All checks passed.'
