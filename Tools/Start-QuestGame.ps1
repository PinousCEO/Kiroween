# Yonder's USB startup order: identify one authorized headset, reverse the host
# port, sync the APK, then launch the activity when the headset is being worn.
param([switch]$Preview, [ValidateRange(0, 99)][int]$DisplayNumber = 0)
$ErrorActionPreference = 'Stop'

function Get-AndroidBridge {
    $candidates = @(
        "$env:LOCALAPPDATA\Android\Sdk\platform-tools\adb.exe"
        "$env:ANDROID_HOME\platform-tools\adb.exe"
        "$env:ProgramFiles\Unity\Hub\Editor\6000.3.13f1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\platform-tools\adb.exe"
    )
    foreach ($candidate in $candidates) {
        if (Test-Path -LiteralPath $candidate -PathType Leaf) { return $candidate }
    }
    (Get-Command adb.exe -ErrorAction SilentlyContinue | Select-Object -First 1).Source
}

function Get-QuestTransport($adb) {
    $devices = @(& $adb devices -l 2>$null)
    $quests = @($devices | Where-Object { $_ -match '^\S+\s+device\s+.*\bmodel:(?:(?:Oculus|Meta)_)?Quest\w*\b' })
    if ($quests.Count -ne 1) { return }
    $serial = ($quests[0] -split '\s+')[0]
    # adb -d excludes wireless debugging, emulators and ambiguous USB devices.
    $usbSerial = (& $adb -d get-serialno 2>$null | Out-String).Trim()
    if ($serial -ne $usbSerial) { return }
    [PSCustomObject]@{ Serial = $serial; Route = $quests[0].Trim() }
}

function Sync-QuestApp($adb, $serial, $apk, $port) {
    $pkg = 'com.pinous.blackgate.quest'
    & $adb -s $serial reverse "tcp:$port" "tcp:$port" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'USB port forwarding failed' }
    $path = (& $adb -s $serial shell pm path $pkg 2>$null | Select-Object -First 1)
    $matchesInstalled = $false
    if ($path -match '^package:(/data/app/[^\s]+/base\.apk)\s*$') {
        $remoteHash = ((& $adb -s $serial shell sha256sum $Matches[1] | Out-String).Trim() -split '\s+')[0]
        $matchesInstalled = $remoteHash -eq (Get-FileHash -LiteralPath $apk -Algorithm SHA256).Hash
    }
    if (!$matchesInstalled) {
        $result = @(& $adb -s $serial install -r $apk)
        if ($LASTEXITCODE -ne 0 -or $result -notcontains 'Success') { throw "Quest install failed: $($result -join ' ')" }
    }
}

function Test-HeadsetWorn($adb, $serial) {
    $power = & $adb -s $serial shell dumpsys power | Select-String 'mWakefulness=Awake'
    if (!$power) { return $false }
    $focus = (& $adb -s $serial shell dumpsys window | Select-String 'mCurrentFocus=Window' | Select-Object -Last 1 | Out-String)
    return $focus.Length -gt 0 -and $focus -notmatch '(?i)vrlockscreen|voidactivity'
}

function Get-GameScreen([int]$number) {
    Add-Type -AssemblyName System.Windows.Forms
    if (!('Kiroween.DisplayWindow' -as [type])) {
        Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
namespace Kiroween {
    public static class DisplayWindow {
        [DllImport("user32.dll")]
        public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll", SetLastError=true)]
        public static extern bool SetWindowPos(IntPtr hwnd, IntPtr order, int x, int y, int w, int h, uint flags);
        [StructLayout(LayoutKind.Sequential)]
        public struct Rect { public int left, top, right, bottom; }
        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hwnd, out Rect bounds);
    }
}
'@
    }
    [void][Kiroween.DisplayWindow]::SetThreadDpiAwarenessContext([IntPtr](-4))
    if ($number -eq 0) { return [System.Windows.Forms.Screen]::PrimaryScreen }
    $screen = [System.Windows.Forms.Screen]::AllScreens | Where-Object { $_.DeviceName -eq "\\.\DISPLAY$number" }
    if (!$screen) { throw "Windows display $number is disconnected or unavailable." }
    return $screen
}

function Move-GameToScreen($player, $screen) {
    $bounds = $screen.Bounds
    $stable = 0
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while (!$player.HasExited -and $timer.Elapsed.TotalSeconds -lt 25) {
        $player.Refresh()
        if ($player.MainWindowHandle -ne [IntPtr]::Zero) {
            $rect = New-Object Kiroween.DisplayWindow+Rect
            [void][Kiroween.DisplayWindow]::GetWindowRect($player.MainWindowHandle, [ref]$rect)
            if ($rect.left -eq $bounds.Left -and $rect.top -eq $bounds.Top -and
                $rect.right -eq $bounds.Right -and $rect.bottom -eq $bounds.Bottom) {
                if (++$stable -ge 3) { return }
            } else {
                $stable = 0
                [void][Kiroween.DisplayWindow]::SetWindowPos($player.MainWindowHandle, [IntPtr]::Zero,
                    $bounds.X, $bounds.Y, $bounds.Width, $bounds.Height, 0x214)
            }
        }
        Start-Sleep -Milliseconds 250
    }
    if (!$player.HasExited) { throw "Could not place the game on $($screen.DeviceName)." }
}

function Start-Kiroween {
    $root = Split-Path -Parent $PSScriptRoot
    $exe = Join-Path $root 'Builds\Windows\BlackGate.exe'
    $apk = Join-Path $root 'Builds\Quest\BlackGate.apk'
    $log = Join-Path $env:TEMP 'Kiroween-QuestLink.log'
    if (!(Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing player: $exe" }
    $lock = New-Object System.Threading.Mutex($false, 'Local\Kiroween-QuestLauncher')
    $ownsLock = $false
    try {
        try { $ownsLock = $lock.WaitOne(0) }
        catch [System.Threading.AbandonedMutexException] { $ownsLock = $true }
        $screen = Get-GameScreen $DisplayNumber
        $player = Get-Process BlackGate -ErrorAction SilentlyContinue | Where-Object { $_.Path -eq $exe } | Select-Object -First 1
        if (!$ownsLock) {
            if ($player -and $DisplayNumber -gt 0) { Move-GameToScreen $player $screen }
            return
        }
        if (!$player) {
            $mode = if ($Preview) { '-gate-rogue-preview' } else { '-gate-rogue' }
            $playerArgs = @($mode, '-popupwindow', '-screen-fullscreen', '0', '-screen-width', $screen.Bounds.Width, '-screen-height', $screen.Bounds.Height)
            $player = Start-Process -FilePath $exe -WorkingDirectory $root -ArgumentList $playerArgs -WindowStyle Normal -PassThru
        }
        Move-GameToScreen $player $screen
        if ($Preview) { return }
        $adb = Get-AndroidBridge
        if (!$adb -or !(Test-Path -LiteralPath $apk -PathType Leaf)) { return } # Wi-Fi pairing is provided by the player.
        "Game on $($screen.DeviceName) $($screen.Bounds). Waiting for an authorized USB Quest; Wi-Fi pairing is available in the game." | Set-Content -LiteralPath $log
        $lastRoute = ''; $lastBuild = ''; $shouldLaunch = $false; $lastErrorText = ''
        while (!$player.HasExited) {
            try {
                $quest = Get-QuestTransport $adb
                if (!$quest) { $lastRoute = ''; $shouldLaunch = $false }
                else {
                    $build = (Get-Item -LiteralPath $apk).LastWriteTimeUtc.Ticks
                    $newRoute = $lastRoute -ne $quest.Route
                    if ($newRoute -or $lastBuild -ne $build) {
                        $running = (& $adb -s $quest.Serial shell pidof com.pinous.blackgate.quest 2>$null | Out-String).Trim()
                        if ($newRoute -or !$running) {
                            Sync-QuestApp $adb $quest.Serial $apk 47610
                            $lastRoute = $quest.Route; $lastBuild = $build; $shouldLaunch = $true
                            "USB connected; APK checked; waiting for headset." | Add-Content -LiteralPath $log
                        }
                    }
                    if ($shouldLaunch -and (Test-HeadsetWorn $adb $quest.Serial)) {
                        $activity = @(& $adb -s $quest.Serial shell am start -W -a android.intent.action.MAIN -c android.intent.category.LAUNCHER -f 0x10200000 -n 'com.pinous.blackgate.quest/com.unity3d.player.UnityPlayerGameActivity')
                        if ($LASTEXITCODE -eq 0 -and $activity -match '^Status: ok') {
                            $shouldLaunch = $false
                            'Quest game activity started.' | Add-Content -LiteralPath $log
                        }
                    }
                }
                $lastErrorText = ''
            } catch {
                if ($_.Exception.Message -ne $lastErrorText) { $lastErrorText = $_.Exception.Message; $lastErrorText | Add-Content -LiteralPath $log }
            }
            if ($player.WaitForExit(4000)) { break }
        }
    } finally {
        if ($ownsLock) { $lock.ReleaseMutex() }
        $lock.Dispose()
    }
}

if ($MyInvocation.InvocationName -ne '.') { Start-Kiroween }
