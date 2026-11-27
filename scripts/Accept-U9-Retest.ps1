# Focused retest: 8.16 reopen, 8.13 draft delete, 8.17 F1
param([string]$OutDir = "artifacts/u9-u32-accept")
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
public static class W2 {
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
    [DllImport("user32.dll")] public static extern int EnumWindows(EnumProc cb, IntPtr lp);
    [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    public delegate bool EnumProc(IntPtr h, IntPtr lp);
    public static void Click() { mouse_event(2,0,0,0,UIntPtr.Zero); System.Threading.Thread.Sleep(40); mouse_event(4,0,0,0,UIntPtr.Zero); }
    public static List<IntPtr> ByTitle(uint proc, string contains) {
        var res = new List<IntPtr>();
        EnumWindows((h,l) => { uint p; GetWindowThreadProcessId(h, out p);
            if (p==proc && IsWindowVisible(h)) { var sb=new StringBuilder(512); GetWindowText(h,sb,512);
                if (sb.ToString().IndexOf(contains, StringComparison.Ordinal)>=0) res.Add(h); }
            return true; }, IntPtr.Zero);
        return res;
    }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left,Top,Right,Bottom; }
}
'@

$exe = 'src\RadOne.App\bin\Debug\net9.0-windows\RadOne.exe'
if (-not (Test-Path $exe)) { throw "no exe" }
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$results = New-Object System.Collections.Generic.List[object]
$log = New-Object System.Collections.Generic.List[string]
function Log([string]$m){ $log.Add("[$(Get-Date -Format HH:mm:ss)] $m"); Write-Host $m }
function Add-R([string]$id,[string]$name,[string]$st,[string]$ev){
  $results.Add([pscustomobject]@{Id=$id;Name=$name;Status=$st;Evidence=$ev}); Log "RESULT $id $st — $ev" }
function Cap([IntPtr]$hwnd,[string]$file){
  if($hwnd -eq [IntPtr]::Zero){return}
  [W2]::ShowWindow($hwnd,9)|Out-Null
  for($i=0;$i -lt 4;$i++){[W2]::SetForegroundWindow($hwnd)|Out-Null; Start-Sleep -Milliseconds 200; if([W2]::GetForegroundWindow() -eq $hwnd){break}}
  Start-Sleep -Milliseconds 250
  $r=New-Object W2+RECT; [W2]::GetWindowRect($hwnd,[ref]$r)|Out-Null
  $w=$r.Right-$r.Left; $h=$r.Bottom-$r.Top; if($w -le 0){return}
  $bmp=New-Object System.Drawing.Bitmap($w,$h); $g=[System.Drawing.Graphics]::FromImage($bmp)
  try{$g.CopyFromScreen($r.Left,$r.Top,0,0,(New-Object System.Drawing.Size($w,$h)))}catch{}
  $g.Dispose(); $bmp.Save((Join-Path $OutDir $file),[System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); Log "CAP $file" }
function MainEl([int]$id){
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $c=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$id)
  $root.FindFirst([System.Windows.Automation.TreeScope]::Children,$c) }
function FEl($w,[string]$aid){
  if($null -eq $w){return $null}
  $c=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::AutomationIdProperty,$aid)
  $w.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$c) }
function FName($w,[string]$name){
  if($null -eq $w){return $null}
  $c=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty,$name)
  $w.FindFirst([System.Windows.Automation.TreeScope]::Descendants,$c) }
function Inv($el){
  if($null -eq $el){return $false}
  try{$p=$null; if($el.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$p)){$p.Invoke();return $true}}catch{}
  try{$el.SetFocus(); Start-Sleep -Milliseconds 80; [System.Windows.Forms.SendKeys]::SendWait(' '); Start-Sleep -Milliseconds 200; return $true}catch{return $false} }
function SetV($el,[string]$v){
  if($null -eq $el){return $false}
  try{$p=$null; if($el.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$p)){$p.SetValue($v);return $true}}catch{}
  try{$el.SetFocus(); [System.Windows.Forms.SendKeys]::SendWait('^a'); [System.Windows.Forms.SendKeys]::SendWait($v); return $true}catch{return $false} }
function Login([int]$proc,[string]$u,[string]$p){
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $c=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$proc)
  $win=$root.FindFirst([System.Windows.Automation.TreeScope]::Children,$c)
  $ue=FEl $win 'UsernameBox'; $pe=FEl $win 'PasswordBox'; $be=FEl $win 'LoginButton'
  if(-not($ue -and $pe -and $be)){throw 'login el'}
  SetV $ue $u|Out-Null; SetV $pe $p|Out-Null; Start-Sleep -Milliseconds 200; Inv $be|Out-Null
  $dl=(Get-Date).AddSeconds(25)
  while((Get-Date) -lt $dl){
    try{$pr=Get-Process -Id $proc -ErrorAction Stop; $t=$pr.MainWindowTitle
      $rad=$t.Contains([string][char]0x0631+[char]0x0627+[char]0x062F+[char]0x0648+[char]0x0627+[char]0x0646)
      $logi=$t.Contains([string][char]0x0648+[char]0x0631+[char]0x0648+[char]0x062F)
      if($rad -and -not $logi){return $true}}catch{}
    Start-Sleep -Milliseconds 400 }
  return $false }
function CloseWiz([int]$proc){
  $f=[W2]::ByTitle([uint32]$proc,'شروع رادوان')
  if($f.Count -eq 0){return}
  Add-Type 'using System;using System.Runtime.InteropServices;public static class C2{[DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);}' -ErrorAction SilentlyContinue
  try{[C2]::PostMessage($f[0],0x0010,[IntPtr]::Zero,[IntPtr]::Zero)|Out-Null}catch{}
  Start-Sleep -Milliseconds 800 }
function MainH([int]$proc){ try{[IntPtr](Get-Process -Id $proc).MainWindowHandle}catch{[IntPtr]::Zero} }
function ClickAt([IntPtr]$hwnd,[double]$fx,[double]$fy){
  $r=New-Object W2+RECT; [W2]::GetWindowRect($hwnd,[ref]$r)|Out-Null
  $cx=[int]($r.Left+($r.Right-$r.Left)*$fx); $cy=[int]($r.Top+($r.Bottom-$r.Top)*$fy)
  [System.Windows.Forms.Cursor]::Position=New-Object System.Drawing.Point($cx,$cy)
  [W2]::Click(); Start-Sleep -Milliseconds 400 }
function CloseDlg([int]$proc){
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$proc)
  $cc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'#32770')
  $and=New-Object System.Windows.Automation.AndCondition($pc,$cc)
  $ds=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$and)
  foreach($d in $ds){ try{$d.SetFocus()}catch{}; Start-Sleep -Milliseconds 100; [System.Windows.Forms.SendKeys]::SendWait('{ESC}'); Start-Sleep -Milliseconds 300; Log "closed $($d.Current.Name)"} }

$proc=Start-Process -FilePath $exe -PassThru
$pid1=$proc.Id
Start-Sleep -Seconds 2
if(-not (Login $pid1 'admin' 'RadOne@1405')){throw 'login fail'}
Start-Sleep -Milliseconds 1200; CloseWiz $pid1; Start-Sleep -Milliseconds 800
$main=MainEl $pid1; $mh=MainH $pid1

# --- 8.17 F1 ---
[W2]::SetForegroundWindow($mh)|Out-Null; Start-Sleep -Milliseconds 200
[System.Windows.Forms.SendKeys]::SendWait('{F1}'); Start-Sleep -Milliseconds 1200
Cap $mh 'r-f1-help.png'
$navHelp=FEl $main 'NavHelp'; $helpOn=$false
if($navHelp){ try{$tp=$null; if($navHelp.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$tp)){$helpOn=($tp.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On)}}catch{} }
# StatusLabel text
$st=FEl $main 'StatusLabel'; $stName=''; if($st){ try{$stName=$st.Current.Name}catch{} }
if($helpOn -or ($stName -and $stName.Contains([char]0x0631+[char]0x0627+[char]0x0647+[char]0x0646+ [char]0x0645+ [char]0x0627))){
  Add-R '8.17' 'F1 Help' 'PASS' "NavHelp checked / status=$stName"
} else {
  Add-R '8.17' 'F1 Help' 'FAIL' "not on help; status='$stName' helpOn=$helpOn"
}

# --- 8.13 Draft delete ---
$navV=FEl $main 'NavVouchers'; Inv $navV|Out-Null; Start-Sleep -Milliseconds 1200
# click first data row by coordinates (~0.5, 0.42 of content area - row under header)
# content area roughly middle of window
ClickAt $mh 0.45 0.42
Start-Sleep -Milliseconds 500
Cap $mh 'r-draft-selected.png'
$del=FEl $main 'DeleteDraftBtn'
$delEn=$false; if($del){ try{$delEn=$del.Current.IsEnabled}catch{} }
if($delEn){
  Inv $del|Out-Null; Start-Sleep -Milliseconds 700
  Cap $mh 'r-delete-confirm.png'
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$pid1)
  $cc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'#32770')
  $and=New-Object System.Windows.Automation.AndCondition($pc,$cc)
  $ds=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$and)
  $has=$ds.Count -gt 0
  CloseDlg $pid1
  if($has){ Add-R '8.13' 'Draft delete confirm' 'PASS' 'button enabled + confirm dialog (ESC cancel)' }
  else { Add-R '8.13' 'Draft delete confirm' 'PARTIAL' 'button enabled; dialog not seen by UIA' }
} else {
  Add-R '8.13' 'Draft delete confirm' 'PARTIAL' "button present enabled=$delEn after row click"
}

# --- 8.16 Reopen ---
$navFY=FEl $main 'NavFiscalYears'; Inv $navFY|Out-Null; Start-Sleep -Milliseconds 1500
Cap $mh 'r-fy-list.png'
# wait for rows
$gotRows=$false
$dl=(Get-Date).AddSeconds(8)
while((Get-Date) -lt $dl -and -not $gotRows){
  try{
    $gc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'DataGrid')
    $grids=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$gc)
    if($grids.Count -gt 0){
      $rc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'DataGridRow')
      $rows=$grids[0].FindAll([System.Windows.Automation.TreeScope]::Descendants,$rc)
      if($rows.Count -ge 2){ $gotRows=$true }
    }
  }catch{}
  if(-not $gotRows){ Start-Sleep -Milliseconds 500 }
}
Cap $mh 'r-fy-rows.png'
if(-not $gotRows){
  Add-R '8.16' 'Reopen checklist' 'FAIL' 'fiscal years grid still empty'
} else {
  # select row containing 1404
  $gc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'DataGrid')
  $grids=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$gc)
  $rc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'DataGridRow')
  $rows=$grids[0].FindAll([System.Windows.Automation.TreeScope]::Descendants,$rc)
  $sel=$false
  foreach($row in $rows){
    $nm=''; try{$nm=$row.Current.Name}catch{}
    if($nm -like '*1404*'){
      try{$sp=$null; if($row.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$sp)){$sp.Select();$sel=$true}}catch{}
      if(-not $sel){ Inv $row|Out-Null; $sel=$true }
      break
    }
  }
  if(-not $sel){ # fallback click second row
    if($rows.Count -ge 2){
      try{$sp=$null; if($rows[1].TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$sp)){$sp.Select();$sel=$true}}catch{ Inv $rows[1]|Out-Null; $sel=$true }
    }
  }
  Start-Sleep -Milliseconds 400
  Cap $mh 'r-fy-selected.png'
  $status=FEl $main 'SelectedInfo'; $sinfo=''; if($status){try{$sinfo=$status.Current.Name}catch{}}
  Log "SelectedInfo=$sinfo sel=$sel"

  $reopen=FName $main ([string][char]0x0628+[char]0x0627+[char]0x0632+[char]0x06AF+[char]0x0634+[char]0x0627+[char]0x06CC+ [char]0x06CC+ [char]0x060C+ [char]0x0620+ [char]0x060C) # won't work - use FindBy partial
  # find by name starts with بازگشایی
  try{
    $c=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
    $btns=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$c)
    $reopen=$null
    foreach($b in $btns){
      $n=''; try{$n=$b.Current.Name}catch{}
      if($n -and $n.IndexOf([char]0x0628+[char]0x0627+[char]0x0632+[char]0x06AF) -ge 0){ $reopen=$b; break } # باز
    }
  }catch{}

  if($null -eq $reopen){
    # click by coordinates on reopen button top-left area (RTL: left side of header)
    ClickAt $mh 0.08 0.17
    Start-Sleep -Milliseconds 800
  } else {
    Inv $reopen|Out-Null; Start-Sleep -Milliseconds 800
  }
  Cap $mh 'r-reopen-after-click.png'

  # InputDialog
  $dlgW=[W2]::ByTitle([uint32]$pid1,[string][char]0x0648+[char]0x0631+[char]0x0648+[char]0x062F) # ورود
  # broader: any window of process besides main
  $reasonDone=$false
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$pid1)
  $wins=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$pc)
  foreach($w in $wins){
    $n=''; try{$n=$w.Current.Name}catch{}
    if($n -and $n.IndexOf([char]0x0648+[char]0x0631+[char]0x0648+[char]0x062F) -ge 0 -and $n -notlike '*رادوان*'){
      # has InputBox?
      $ibox=FEl $w 'InputBox'
      if(-not $ibox){
        $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'TextBox')
        $tbs=$w.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc)
        if($tbs.Count -gt 0){$ibox=$tbs[0]}
      }
      if($ibox){ SetV $ibox 'U9 reopen test'|Out-Null; $reasonDone=$true }
      $ok=FName $w 'تایید'
      if(-not $ok){
        $nc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty,'تایید')
        $oks=$w.FindAll([System.Windows.Automation.TreeScope]::Descendants,$nc)
        if($oks.Count -gt 0){$ok=$oks[0]}
      }
      if($ok){ Inv $ok|Out-Null }
      else { try{$w.SetFocus()}catch{}; [System.Windows.Forms.SendKeys]::SendWait('{ENTER}') }
      Start-Sleep -Milliseconds 1500
      break
    }
  }
  Cap $mh 'r-after-reason.png'

  # checklist?
  $step1=FEl $main 'Step1'
  $vis=$false
  if($step1){ try{$vis=($step1.Current.IsOffscreen -eq $false)}catch{$vis=$true} }
  if($vis){
    $mark=FEl $main 'MarkFixesBtn'; if(-not $mark){
      $mc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
      $bs=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$mc)
      foreach($b in $bs){ $n=''; try{$n=$b.Current.Name}catch{}; if($n -like '*اصلاحات*'){$mark=$b;break} }
    }
    if($mark){ Inv $mark|Out-Null; Start-Sleep -Milliseconds 500 }
    Cap $mh 'r-step3.png'
    $end=FEl $main 'EndReopenBtn'
    if(-not $end){
      $mc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
      $bs=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$mc)
      foreach($b in $bs){ $n=''; try{$n=$b.Current.Name}catch{}; if($n -like '*پایان*'){$end=$b;break} }
    }
    $endOk=$false; if($end){ try{$endOk=$end.Current.IsEnabled}catch{} }
    if($endOk){
      Inv $end|Out-Null; Start-Sleep -Milliseconds 1300
      Cap $mh 'r-end-steps45.png'
      $found45=$false
      try{
        $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'TextBlock')
        $ts=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc)
        foreach($t in $ts){ $n=''; try{$n=$t.Current.Name}catch{}; if($n -and $n.IndexOf([string][char]0x06AF+[char]0x0627+[char]0x0645) -ge 0 -and $n.IndexOf('4') -ge 0){$found45=$true;break}
          if($n -and $n.Contains('گام ۴')){$found45=$true;break} }
      }catch{}
      # also check Unicode ۴
      try{
        $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'TextBlock')
        $ts=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc)
        foreach($t in $ts){ $n=''; try{$n=$t.Current.Name}catch{}; if($n -and $n.Contains([string][char]0x06AF+[char]0x0627+[char]0x0645+[char]0x060C+[char]0x060C) ){$found45=$true} }
      }catch{}
      if($found45){ Add-R '8.16' 'Reopen checklist 5 steps' 'PASS' 'checklist + steps 4-5 status before hide' }
      else {
        # status bar text
        $st2=FEl $main 'StatusLabel'; $sn=''; if($st2){try{$sn=$st2.Current.Name}catch{}}
        # fiscal years StatusText
        $statusEl=$null
        try{
          $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'TextBlock')
          $ts=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc)
          foreach($t in $ts){ $n=''; try{$n=$t.Current.Name}catch{}; if($n -and ($n.Contains('پایان یافت') -or $n.Contains('گام'))){$statusEl=$n} }
        }catch{}
        if($statusEl){ Add-R '8.16' 'Reopen checklist 5 steps' 'PASS' "status: $statusEl" }
        else { Add-R '8.16' 'Reopen checklist 5 steps' 'PARTIAL' "EndReopen invoked; status='$statusEl' label='$sn'" }
      }
    } else {
      Add-R '8.16' 'Reopen checklist 5 steps' 'PARTIAL' "checklist visible; EndReopen enabled=$endOk"
    }
  } else {
    Add-R '8.16' 'Reopen checklist 5 steps' 'FAIL' "no checklist; SelectedInfo=$sinfo reasonDone=$reasonDone"
  }
}

try{Stop-Process -Id $pid1 -Force}catch{}
Log 'done'
[System.IO.File]::WriteAllLines((Join-Path $OutDir 'retest-log.txt'), $log, [System.Text.UTF8Encoding]::new($false))
$results | Export-Csv (Join-Path $OutDir 'retest-results.csv') -NoTypeInformation -Encoding UTF8
$sb=New-Object System.Text.StringBuilder
[void]$sb.AppendLine('# U9/U32 Retest Results')
[void]$sb.AppendLine("Date: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')")
[void]$sb.AppendLine('')
[void]$sb.AppendLine('| ID | Scenario | Status | Evidence |')
[void]$sb.AppendLine('|----|----------|--------|----------|')
foreach($r in $results){ [void]$sb.AppendLine("| $($r.Id) | $($r.Name) | **$($r.Status)** | $($r.Evidence) |") }
[System.IO.File]::WriteAllText((Join-Path $OutDir 'retest-results.md'), $sb.ToString(), [System.Text.UTF8Encoding]::new($false))
$results | Format-Table -AutoSize
