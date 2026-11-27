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
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class CapWin {
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
    [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lp);
    public delegate bool EnumWindowsProc(IntPtr h, IntPtr lp);
    [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    public static void MouseClick() {
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero);
        System.Threading.Thread.Sleep(50);
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero);
    }
    // ویزارد به UIA نمی‌آید؛ با Win32 عنوان پیدا می‌شود
    public static List<IntPtr> FindByTitle(uint processId, string contains) {
        var res = new List<IntPtr>();
        EnumWindows((h, l) => {
            uint p; GetWindowThreadProcessId(h, out p);
            if (p == processId && IsWindowVisible(h)) {
                var sb = new StringBuilder(512); GetWindowText(h, sb, 512);
                if (sb.ToString().IndexOf(contains, StringComparison.Ordinal) >= 0) res.Add(h);
            }
            return true;
        }, IntPtr.Zero);
        return res;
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
    # چند تلاش برای آوردن پنجره به جلو (قفل foreground ویندوز)
    $fgOk = $false
    for ($i = 0; $i -lt 4; $i++) {
        [CapWin]::SetForegroundWindow($hwnd) | Out-Null
        Start-Sleep -Milliseconds 250
        if ([CapWin]::GetForegroundWindow() -eq $hwnd) { $fgOk = $true; break }
    }
    if (-not $fgOk) { Log "WARN foreground failed for $(Split-Path $path -Leaf)" }
    Start-Sleep -Milliseconds 250
    $r = New-Object CapWin+RECT
    [CapWin]::GetWindowRect($hwnd, [ref]$r) | Out-Null
    $w = $r.Right - $r.Left; $h = $r.Bottom - $r.Top
    if ($w -le 0 -or $h -le 0) { Log "SKIP (bad rect $w x $h): $path"; return }

    # CopyFromScreen (درست) اول؛ PrintWindow فقط فالبک (در WPF افقی برمی‌گرداند → flip می‌شود)
    $bmp = New-Object System.Drawing.Bitmap($w, $h)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $copied = $false
    if ($r.Top -ge 0) {
        [CapWin]::SetForegroundWindow($hwnd) | Out-Null
        Start-Sleep -Milliseconds 250
        try { $g.CopyFromScreen($r.Left, $r.Top, 0, 0, (New-Object System.Drawing.Size($w, $h))); $copied = $true } catch { Log "copyfromscreen failed: $($_.Exception.Message)" }
    }
    $g.Dispose()
    $blank = $true
    if ($copied) { try { $blank = Test-Blank $bmp } catch { $blank = $true } }
    if (-not $copied -or $blank) {
        $bmp.Dispose()
        $bmp = New-Object System.Drawing.Bitmap($w, $h)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $hdc = $g.GetHdc()
        [CapWin]::PrintWindow($hwnd, $hdc, 2) | Out-Null
        $g.ReleaseHdc($hdc)
        $g.Dispose()
        # PrintWindow در این محیط محتوای WPF را افقی برمی‌گرداند
        $bmp.RotateFlip([System.Drawing.RotateFlipType]::RotateNoneFlipX)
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
    # ۱) پنجره ورود — از MainWindowHandle پروسه (پایدارتر از UIA در این محیط)
    $loginHwnd = [IntPtr]::Zero
    $dl = (Get-Date).AddSeconds(30)
    while ((Get-Date) -lt $dl -and $loginHwnd -eq [IntPtr]::Zero) {
        try {
            $pr = Get-Process -Id $pid2 -ErrorAction Stop
            Log "wait: title='$($pr.MainWindowTitle)' handle=$($pr.MainWindowHandle)"
            $hit = $pr.MainWindowTitle.Contains([char]0x0648 + [string][char]0x0631 + [string][char]0x0648 + [string][char]0x062F)
            Log "  hit=$hit"
            if ($hit) { $loginHwnd = [IntPtr]$pr.MainWindowHandle; Log "  assigned=$loginHwnd" }
        } catch { Log "wait err: $($_.Exception.Message)" }
        if ($loginHwnd -eq [IntPtr]::Zero) { Start-Sleep -Milliseconds 400 }
    }
    if ($loginHwnd -eq [IntPtr]::Zero) { throw 'login window not found' }
    Log "login hwnd=$loginHwnd"
    Start-Sleep -Milliseconds 800
    Capture-Window $loginHwnd (Join-Path $OutDir '01-login.png')

    # U14: ورود با UIA — یافتن فیلدها با AutomationId و Invoke
    try {
        $root = [System.Windows.Automation.AutomationElement]::RootElement
        $pcond = New-Object System.Windows.Automation.PropertyCondition(
            [System.Windows.Automation.AutomationElement]::ProcessIdProperty, $pid2)
        $winEl = $root.FindFirst([System.Windows.Automation.TreeScope]::Children, $pcond)
        if (-not $winEl) { throw 'login AutomationElement not found' }

        $userEl = Find-Element $winEl 'UsernameBox'
        $passEl = Find-Element $winEl 'PasswordBox'
        $btnEl  = Find-Element $winEl 'LoginButton'
        Log "uia: user=$([bool]$userEl) pass=$([bool]$passEl) btn=$([bool]$btnEl)"

        if ($userEl -and $passEl -and $btnEl) {
            $vp = $null
            if ($userEl.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp)) {
                $vp.SetValue('admin'); Log 'username set'
            }
            if ($passEl.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern, [ref]$vp)) {
                $vp.SetValue('RadOne@1405'); Log 'password set'
            }
            Start-Sleep -Milliseconds 300
            if ($btnEl.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$vp)) {
                $vp.Invoke(); Log 'login invoked'
            } else {
                throw 'LoginButton not invokable'
            }
        } else {
            throw 'login elements not found'
        }
    } catch { Log "UIA login failed: $($_.Exception.Message)"; throw }

    # ۲) ابتدا پنجره اصلی، سپس ویزارد اولین اجرا (کمی بعد از نمایش main می‌آید)
    # U14: تشخیص main با کد کاراکتر (و + ر + ا + د + و + ا + ن) و بدون ورود
    $okMain = $false
    $dl2 = (Get-Date).AddSeconds(25)
    while ((Get-Date) -lt $dl2 -and -not $okMain) {
        try {
            $pr = Get-Process -Id $pid2 -ErrorAction Stop
            $t = $pr.MainWindowTitle
            $hasRadOne = $t.Contains([string][char]0x0631 + [char]0x0627 + [char]0x062F + [char]0x0648 + [char]0x0627 + [char]0x0646)
            $hasLogin = $t.Contains([string][char]0x0648 + [char]0x0631 + [char]0x0648 + [char]0x062F)
            Log "main-wait: title='$t' rad=$hasRadOne login=$hasLogin"
            if ($hasRadOne -and -not $hasLogin) { $okMain = $true }
        } catch { Log "main-wait err: $($_.Exception.Message)" }
        if (-not $okMain) { Start-Sleep -Milliseconds 500 }
    }
    if (-not $okMain) { throw 'main window not found' }
    Log 'main window ready (char-code match)'
    # hwnd اصلی از پروسه (fallback ممکن است $main UIA نداشته باشد)
    $mainHwnd = [IntPtr]::Zero
    try {
        $prM = Get-Process -Id $pid2 -ErrorAction Stop
        $mainHwnd = [IntPtr]$prM.MainWindowHandle
    } catch {}
    # بازسازی UIA element برای main (چون $main در مسیر fallback null است)
    if ($null -eq $main) {
        try {
            $root2 = [System.Windows.Automation.AutomationElement]::RootElement
            $hc = New-Object System.Windows.Automation.PropertyCondition(
                [System.Windows.Automation.AutomationElement]::NativeWindowHandleProperty, [int]$mainHwnd)
            $main = $root2.FindFirst([System.Windows.Automation.TreeScope]::Children, $hc)
            Log "main UIA rebuilt=$([bool]$main)"
        } catch { Log "rebuild main failed: $($_.Exception.Message)" }
    }
    Start-Sleep -Milliseconds 1000

    # ویزارد اولین اجرا — UIA پنجره‌اش را نمی‌بیند؛ با Win32 عنوان «شروع رادوان»
    $wzHwnd = [IntPtr]::Zero
    $dlW = (Get-Date).AddSeconds(15)
    while ((Get-Date) -lt $dlW -and $wzHwnd -eq [IntPtr]::Zero) {
        $found = [CapWin]::FindByTitle([uint32]$pid2, 'شروع رادوان')
        if ($found.Count -gt 0) { $wzHwnd = $found[0] }
        else { Start-Sleep -Milliseconds 400 }
    }
    if ($wzHwnd -ne [IntPtr]::Zero) {
        Start-Sleep -Milliseconds 700
        Capture-Window $wzHwnd (Join-Path $OutDir '02-first-run-wizard.png')
        # بستن با WM_CLOSE (مثل انصراف — بدون نیاز به focus)
        [CapWin]::PostMessage($wzHwnd, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
        $dlC = (Get-Date).AddSeconds(6)
        while ((Get-Date) -lt $dlC) {
            if ([CapWin]::FindByTitle([uint32]$pid2, 'شروع رادوان').Count -eq 0) { break }
            Start-Sleep -Milliseconds 300
        }
        $left = [CapWin]::FindByTitle([uint32]$pid2, 'شروع رادوان')
        if ($left.Count -gt 0) {
            # فالبک: کلیک روی «بعداً» (≈۸۷.۵٪ عرض و ۹۱٪ ارتفاع پنجره ویزارد)
            $r = New-Object CapWin+RECT
            [CapWin]::GetWindowRect($left[0], [ref]$r) | Out-Null
            $cx = [int]($r.Left + ($r.Right - $r.Left) * 0.875)
            $cy = [int]($r.Top + ($r.Bottom - $r.Top) * 0.91)
            [System.Windows.Forms.Cursor]::Position = New-Object System.Drawing.Point($cx, $cy)
            [CapWin]::MouseClick()
            Start-Sleep -Milliseconds 900
        }
        if ([CapWin]::FindByTitle([uint32]$pid2, 'شروع رادوان').Count -eq 0) { Log 'wizard closed' }
        else { Log 'WARN wizard still open' }
        Start-Sleep -Milliseconds 600
    } else { Log 'wizard not shown (win32)' }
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
$mh = if ($main -ne $null) { [IntPtr]$main.Current.NativeWindowHandle } elseif ($mainHwnd -ne [IntPtr]::Zero) { $mainHwnd } else { [IntPtr]::Zero }
    if ($mh -eq [IntPtr]::Zero) { throw 'main hwnd unavailable' }
    foreach ($pg in $pages) {
        $id = $pg[0]; $file = $pg[1]
        try {
            Close-StrayDialogs $pid2 $file
            # «تنظیمات» در اندازه پیش‌فرض زیر پنجره بریده شده و UIA خراب است؛
            # موقتاً پنجره را بلند می‌کنیم تا آیتم روی صفحه بیاید و کلیک بخورد
            if ($id -eq 'NavSettings') {
                [CapWin]::SetWindowPos($mh, [IntPtr]::Zero, 160, -300, 1600, 1300, 0x0004) | Out-Null
                Start-Sleep -Milliseconds 800
            }
            $el = Find-Element $main $id
            if (-not $el) { Log "MISSING nav element: $id"; continue }
            if (-not (Invoke-Element $el)) { Log "NOT invokable: $id"; continue }
            # بسته به پیچیدگی صفحه صبر کن
            $settle = 1200
            if ($id -in @('NavReports','NavFinancial','NavAudit','NavBackup')) { $settle = 2000 }
            Start-Sleep -Milliseconds $settle
            Close-StrayDialogs $pid2 $file
            Capture-Window $mh (Join-Path $OutDir "$file.png")
            if ($id -eq 'NavSettings') {
                [CapWin]::SetWindowPos($mh, [IntPtr]::Zero, 160, 40, 1600, 1000, 0x0004) | Out-Null
                Start-Sleep -Milliseconds 600
            }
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
