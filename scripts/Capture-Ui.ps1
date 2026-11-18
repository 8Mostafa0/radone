# اسکریپت ممیزی بصری: اجرای RadOne و اسکرین‌شات تک‌تک صفحات
# استفاده: powershell -File scripts/Capture-Ui.ps1 -OutDir artifacts/ui-audit
param(
    [string]$ExePath = "",
    [Parameter(Mandatory = $true)][string]$OutDir,
    [switch]$KeepOpen
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes

Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class CapWin {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    public static void MouseClick() {
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        System.Threading.Thread.Sleep(50);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
    }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
}
'@

if (-not $ExePath) {
    $root = Split-Path $PSScriptRoot -Parent
    $ExePath = Join-Path $root 'src\RadOne.App\bin\Release\net9.0-windows\RadOne.exe'
}
if (-not (Test-Path $ExePath)) { throw "exe not found: $ExePath" }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$logPath = Join-Path $OutDir 'capture-log.txt'
$log = New-Object System.Collections.Generic.List[string]

function Log([string]$m) {
    $t = Get-Date -Format 'HH:mm:ss'
    $log.Add("[$t] $m")
    Write-Host "[$t] $m"
}

function Get-AppWindows([int]$procId) {
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $procId)
    $root.FindAll([System.Windows.Automation.TreeScope]::Children, $cond)
}

function Find-Element($win, [string]$automationId) {
    $cond = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::AutomationIdProperty, $automationId)
    $win.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
}

function Invoke-Element($el) {
    if ($null -eq $el) { return $false }
    try {
        $pat = $null
        if ($el.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pat)) {
            $pat.Invoke(); return $true
        }
    } catch { Log "invoke pattern failed: $($_.Exception.Message)" }
    try {
        $pat = $null
        if ($el.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$pat)) {
            $pat.Select(); return $true
        }
    } catch { Log "select pattern failed: $($_.Exception.Message)" }
    # فالبک: کلیک ماوس روی مرکز BoundingRectangle
    try {
        $r = $el.Current.BoundingRectangle
        if ($r.Width -gt 0 -and $r.Height -gt 0) {
            $cx = [int]($r.X + $r.Width / 2); $cy = [int]($r.Y + $r.Height / 2)
            [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point($cx, $cy)
            [CapWin]::MouseClick()
            Start-Sleep -Milliseconds 250
            return $true
        }
    } catch { Log "rect click failed: $($_.Exception.Message)" }
    # فالبک نهایی: فوکوس + کلید فاصله
    try {
        $el.SetFocus()
        Start-Sleep -Milliseconds 100
        [System.Windows.Forms.SendKeys]::SendWait(' ')
        Start-Sleep -Milliseconds 250
        return $true
    } catch { Log "key fallback failed: $($_.Exception.Message)" }
    return $false
}

function Test-Blank([System.Drawing.Bitmap]$bmp) {
    # اگر بیش از ۹۸٪ پیکسل‌ها تقریباً یکسان باشند → اسکریپت خراب است
    $w = $bmp.Width; $h = $bmp.Height
    $first = $bmp.GetPixel([int]($w / 2), [int]($h / 2))
    $same = 0; $total = 0
    for ($x = 10; $x -lt $w; $x += [Math]::Max(1, [int]($w / 40))) {
        for ($y = 10; $y -lt $h; $y += [Math]::Max(1, [int]($h / 40))) {
            $p = $bmp.GetPixel($x, $y); $total++
            if ([Math]::Abs($p.R - $first.R) -lt 8 -and [Math]::Abs($p.G - $first.G) -lt 8 -and [Math]::Abs($p.B - $first.B) -lt 8) { $same++ }
        }
    }
    return ($total -gt 0 -and ($same / $total) -gt 0.98)
}

function Capture-Window([IntPtr]$hwnd, [string]$path) {
    if ($hwnd -eq [IntPtr]::Zero) { Log "SKIP (no hwnd): $path"; return }
    [CapWin]::ShowWindow($hwnd, 9) | Out-Null
    [CapWin]::SetForegroundWindow($hwnd) | Out-Null
    Start-Sleep -Milliseconds 350
    $r = New-Object CapWin+RECT
    [CapWin]::GetWindowRect($hwnd, [ref]$r) | Out-Null
    $w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
    if ($w -le 0 -or $h -le 0) { Log "SKIP (bad rect $w x $h): $path"; return }

    # CopyFromScreen (درست) اول؛ PrintWindow فقط به‌عنوان فالبک (در WPF افقی برمی‌گرداند)
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    [CapWin]::SetForegroundWindow($hwnd) | Out-Null
    Start-Sleep -Milliseconds 250
    try { $g.CopyFromScreen($r.Left, $r.Top, 0, 0, (New-Object System.Drawing.Size($w, $h))) } catch { Log "copyfromscreen failed: $($_.Exception.Message)" }
    $g.Dispose()
    $blank = $true
    try { $blank = Test-Blank $bmp } catch { $blank = $true }
    if ($blank) {
        $bmp.Dispose()
        $bmp = New-Object System.Drawing.Bitmap($w, $h)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $hdc = $g.GetHdc()
        [CapWin]::PrintWindow($hwnd, $hdc, 2) | Out-Null
        $g.ReleaseHdc($hdc)
        $g.Dispose()
    }
    $bmp.Save($path, [System.Drawing.Imaging.ImageFormat]::Png)
    $bmp.Dispose()
    Log ("CAPTURE {0}  ({1}x{2})" -f (Split-Path $path -Leaf), $w, $h)
}

function Close-StrayDialogs([int]$procId, [string]$tag) {
    # دیالوگ‌های #32770 (MessageBox) باز مانده را ببند؛ اول عکس بگیر
    $root = [System.Windows.Automation.AutomationElement]::RootElement
    $pc = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $procId)
    $cc = New-Object System.Windows.Automation.PropertyCondition(
        [System.Windows.Automation.AutomationElement]::ClassNameProperty, '#32770')
    $and = New-Object System.Windows.Automation.AndCondition($pc, $cc)
    $dialogs = $root.FindAll([System.Windows.Automation.TreeScope]::Children, $and)
    foreach ($d in $dialogs) {
        $hp = [IntPtr]$d.Current.NativeWindowHandle
        $safe = ($tag -replace '[^\w\-]', '_')
        Capture-Window $hp (Join-Path $OutDir ("99-dialog-{0}.png" -f $safe))
        try { $d.SetFocus() } catch {}
        Start-Sleep -Milliseconds 150
        [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
        Start-Sleep -Milliseconds 400
        Log "closed stray dialog: $($d.Current.Name)"
    }
}

function Wait-Window([int]$procId, [string]$nameLike, [int]$timeoutSec) {
    $deadline = (Get-Date).AddSeconds($timeoutSec)
    while ((Get-Date) -lt $deadline) {
        foreach ($w in (Get-AppWindows $procId)) {
            if ($w.Current.Name -like $nameLike) { return $w }
        }
        Start-Sleep -Milliseconds 400
    }
    return $null
}

# ── اجرا ──
Log "launch: $ExePath"
$proc = Start-Process -FilePath $ExePath -PassThru
$pid2 = $proc.Id
Log "pid: $pid2"

try {
    # ۱) پنجره ورود
    $login = Wait-Window $pid2 '*ورود*' 40
    if (-not $login) { throw 'login window not found' }
    Start-Sleep -Milliseconds 800
    Capture-Window ([IntPtr]$login.Current.NativeWindowHandle) (Join-Path $OutDir '01-login.png')

    $lb = Find-Element $login 'LoginButton'
    if (-not (Invoke-Element $lb)) { throw 'LoginButton not invokable' }
    Log 'login clicked'

    # ۲) ابتدا پنجره اصلی، سپس ویزارد اولین اجرا (کمی بعد از نمایش main می‌آید)
    $main = Wait-Window $pid2 '*رادوان — نرم‌افزار حسابداری*' 30
    if (-not $main) { throw 'main window not found' }
    Log 'main window ready'
    Start-Sleep -Milliseconds 1000

    $wz = Wait-Window $pid2 '*شروع رادوان*' 8
    if ($wz) {
        Start-Sleep -Milliseconds 800
        Capture-Window ([IntPtr]$wz.Current.NativeWindowHandle) (Join-Path $OutDir '02-first-run-wizard.png')
        # «بعداً» فقط در قدم ۳؛ اگر دیده نشد چند بار «بعدی»
        $skip = Find-Element $wz 'SkipBtn'
        for ($i = 0; $i -lt 3 -and -not $skip; $i++) {
            $next = Find-Element $wz 'NextBtn'
            Invoke-Element $next | Out-Null
            Start-Sleep -Milliseconds 600
            $skip = Find-Element $wz 'SkipBtn'
        }
        if ($skip) { Invoke-Element $skip | Out-Null; Log 'wizard: بعداً clicked' }
        else { Log 'wizard: SkipBtn not found' }
        # تا بسته شدن صبر کن
        $dl2 = (Get-Date).AddSeconds(8)
        while ((Get-Date) -lt $dl2) {
            $still = $false
            foreach ($w in (Get-AppWindows $pid2)) { if ($w.Current.Name -like '*شروع رادوان*') { $still = $true } }
            if (-not $still) { break }
            Start-Sleep -Milliseconds 400
        }
        Log 'wizard closed'
        Start-Sleep -Milliseconds 800
    } else { Log 'wizard not shown' }
    # اگر بعد از ویزارد ناوبری به‌هم ریخته، دوباره پیشخوان
    Start-Sleep -Milliseconds 500

    # ۳) تک‌تک صفحات ناوبری
    $pages = @(
        @('NavDashboard',   '03-dashboard'),
        @('NavVouchers',    '04-vouchers'),
        @('NavNewVoucher',  '05-new-voucher'),
        @('NavAccounts',    '06-accounts'),
        @('NavParties',     '07-parties'),
        @('NavReports',     '08-reports'),
        @('NavFinancial',   '09-financial-statements'),
        @('NavApproval',    '10-approval'),
        @('NavInventory',   '11-inventory'),
        @('NavCompanies',   '12-companies'),
        @('NavFiscalYears', '13-fiscal-years'),
        @('NavNumbering',   '14-numbering'),
        @('NavAudit',       '15-audit'),
        @('NavBackup',      '16-backup'),
        @('NavImport',      '17-import'),
        @('NavSettings',    '18-settings'),
        @('NavHelp',        '19-help')
    )
    $mh = [IntPtr]$main.Current.NativeWindowHandle
    foreach ($pg in $pages) {
        $id = $pg[0]; $file = $pg[1]
        try {
            Close-StrayDialogs $pid2 $file
            $el = Find-Element $main $id
            if (-not $el) { Log "MISSING nav element: $id"; continue }
            if (-not (Invoke-Element $el)) { Log "NOT invokable: $id"; continue }
            # بسته به پیچیدگی صفحه صبر کن
            $settle = 1200
            if ($id -in @('NavReports','NavFinancial','NavAudit','NavBackup')) { $settle = 2000 }
            Start-Sleep -Milliseconds $settle
            Close-StrayDialogs $pid2 $file
            Capture-Window $mh (Join-Path $OutDir "$file.png")
        } catch { Log "ERROR on ${id}: $($_.Exception.Message)" }
    }

    # ۴) وضعیت نهایی + خلاصه
    Close-StrayDialogs $pid2 'final'
    Capture-Window $mh (Join-Path $OutDir '20-final-chrome.png')
    Log 'done'
}
finally {
    $log | Set-Content -Path $logPath -Encoding UTF8
    if (-not $KeepOpen) {
        try { Stop-Process -Id $pid2 -Force -ErrorAction SilentlyContinue; Log 'app closed' } catch {}
    } else { Log 'app left open' }
}
