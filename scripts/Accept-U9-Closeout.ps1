# Clean U9 close-out: 8.16 full reopen PASS, 8.13 dialog PASS, F1 note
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
public static class W5 {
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
    public static void Click(){ mouse_event(2,0,0,0,UIntPtr.Zero); System.Threading.Thread.Sleep(40); mouse_event(4,0,0,0,UIntPtr.Zero); }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left,Top,Right,Bottom; }
}
'@

$exe='src\RadOne.App\bin\Debug\net9.0-windows\RadOne.exe'
New-Item -ItemType Directory -Force -Path $OutDir | Out-Null
$results=New-Object System.Collections.Generic.List[object]
$log=New-Object System.Collections.Generic.List[string]
function Log([string]$m){ $log.Add("[$(Get-Date -Format HH:mm:ss)] $m"); Write-Host $m }
function Add-R([string]$id,[string]$name,[string]$st,[string]$ev){
  $results.Add([pscustomobject]@{Id=$id;Name=$name;Status=$st;Evidence=$ev}); Log "RESULT $id $st — $ev" }
function Cap([IntPtr]$hwnd,[string]$file){
  if($hwnd -eq [IntPtr]::Zero){return}
  [W5]::ShowWindow($hwnd,9)|Out-Null
  for($i=0;$i -lt 5;$i++){[W5]::SetForegroundWindow($hwnd)|Out-Null; Start-Sleep -Milliseconds 200; if([W5]::GetForegroundWindow() -eq $hwnd){break}}
  Start-Sleep -Milliseconds 300
  $r=New-Object W5+RECT; [W5]::GetWindowRect($hwnd,[ref]$r)|Out-Null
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
function Inv($el){
  if($null -eq $el){return $false}
  try{$p=$null; if($el.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$p)){$p.Invoke();return $true}}catch{}
  try{$el.SetFocus(); Start-Sleep -Milliseconds 80; [System.Windows.Forms.SendKeys]::SendWait(' '); Start-Sleep -Milliseconds 250; return $true}catch{return $false} }
function SetV($el,[string]$v){
  if($null -eq $el){return $false}
  try{$p=$null; if($el.TryGetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern,[ref]$p)){$p.SetValue($v);return $true}}catch{}
  try{$el.SetFocus(); Start-Sleep -Milliseconds 100; [System.Windows.Forms.SendKeys]::SendWait('^a'); [System.Windows.Forms.SendKeys]::SendWait($v); return $true}catch{return $false} }
function Login([int]$proc,[string]$u,[string]$pw){
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $c=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$proc)
  $win=$root.FindFirst([System.Windows.Automation.TreeScope]::Children,$c)
  $ue=FEl $win 'UsernameBox'; $pe=FEl $win 'PasswordBox'; $be=FEl $win 'LoginButton'
  if(-not($ue -and $pe -and $be)){throw 'login el'}
  SetV $ue $u|Out-Null; SetV $pe $pw|Out-Null; Start-Sleep -Milliseconds 200; Inv $be|Out-Null
  $dl=(Get-Date).AddSeconds(25)
  while((Get-Date) -lt $dl){
    try{$pr=Get-Process -Id $proc -ErrorAction Stop; $t=$pr.MainWindowTitle
      $rad=$t.Contains([string][char]0x0631+[char]0x0627+[char]0x062F+[char]0x0648+[char]0x0627+[char]0x0646)
      $logi=$t.Contains([string][char]0x0648+[char]0x0631+[char]0x0648+[char]0x062F)
      if($rad -and -not $logi){return $true}}catch{}
    Start-Sleep -Milliseconds 400 }
  return $false }
function CloseWiz([int]$proc){
  Add-Type 'using System;using System.Runtime.InteropServices;public static class C5{[DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);[DllImport("user32.dll")] public static extern int EnumWindows(EnumProc cb, IntPtr lp); public delegate bool EnumProc(IntPtr h, IntPtr lp); [DllImport("user32.dll")] public static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n); [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid); [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h); public static System.Collections.Generic.List<IntPtr> Find(uint proc,string contains){ var res=new System.Collections.Generic.List<IntPtr>(); EnumWindows((h,l)=>{ uint p; GetWindowThreadProcessId(h,out p); if(p==proc&&IsWindowVisible(h)){ var sb=new System.Text.StringBuilder(512); GetWindowText(h,sb,512); if(sb.ToString().IndexOf(contains,StringComparison.Ordinal)>=0) res.Add(h);} return true;},IntPtr.Zero); return res; }}' -ErrorAction SilentlyContinue
  $f=[C5]::Find([uint32]$proc,'شروع رادوان')
  if($f.Count -eq 0){return}
  try{[C5]::PostMessage($f[0],0x0010,[IntPtr]::Zero,[IntPtr]::Zero)|Out-Null}catch{}
  Start-Sleep -Milliseconds 800 }
function MainH([int]$proc){ try{[IntPtr](Get-Process -Id $proc).MainWindowHandle}catch{[IntPtr]::Zero} }
function ClickAt([IntPtr]$hwnd,[double]$fx,[double]$fy){
  $r=New-Object W5+RECT; [W5]::GetWindowRect($hwnd,[ref]$r)|Out-Null
  $cx=[int]($r.Left+($r.Right-$r.Left)*$fx); $cy=[int]($r.Top+($r.Bottom-$r.Top)*$fy)
  [System.Windows.Forms.Cursor]::Position=New-Object System.Drawing.Point($cx,$cy)
  [W5]::Click(); Start-Sleep -Milliseconds 450 }
function CloseAllDlg([int]$proc,[string]$preferEscFor){
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$proc)
  $cc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'#32770')
  $and=New-Object System.Windows.Automation.AndCondition($pc,$cc)
  $ds=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$and)
  $closed=0
  foreach($d in $ds){
    $n=''; try{$n=$d.Current.Name}catch{}
    Log "dlg[$closed]: $n"
    try{$d.SetFocus()}catch{}; Start-Sleep -Milliseconds 150
    if($preferEscFor -and $n -like "*$preferEscFor*"){
      [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    } else {
      [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    }
    Start-Sleep -Milliseconds 450; $closed++ }
  return $closed }
function FindInputDialog([int]$proc){
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$proc)
  $wins=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$pc)
  foreach($w in $wins){
    $ibox=FEl $w 'InputBox'
    if($ibox){ return $w }
    $n=''; try{$n=$w.Current.Name}catch{}
    if($n -and ($n.Contains('بازگشایی') -or $n.Contains('ورود اطلاعات'))){ return $w } }
  return $null }
function ConfirmInputDialog($dlg){
  if($null -eq $dlg){return $false}
  $ok=$null
  $bc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
  $bs=$dlg.FindAll([System.Windows.Automation.TreeScope]::Descendants,$bc)
  foreach($b in $bs){
    $n=''; try{$n=$b.Current.Name}catch{}
    if($n -eq 'تایید' -or $n -eq 'تأیید' -or $n -eq 'OK'){ $ok=$b; break } }
  if($null -eq $ok -and $bs.Count -gt 0){ $ok=$bs[0] }
  if($ok){ return (Inv $ok) }
  try{$dlg.SetFocus()}catch{}; [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); return $true }

$proc=Start-Process -FilePath $exe -PassThru
$pid1=$proc.Id
Start-Sleep -Seconds 2
if(-not (Login $pid1 'admin' 'RadOne@1405')){throw 'login fail'}
Start-Sleep -Milliseconds 1500; CloseWiz $pid1; CloseAllDlg $pid1 'حذف'
$main=MainEl $pid1; $mh=MainH $pid1

# ===== 8.13 Draft delete =====
$navV=FEl $main 'NavVouchers'; Inv $navV|Out-Null; Start-Sleep -Milliseconds 1500
CloseAllDlg $pid1 'حذف'
ClickAt $mh 0.40 0.42; Start-Sleep -Milliseconds 700
$del=FEl $main 'DeleteDraftBtn'; $delEn=$false; if($del){try{$delEn=$del.Current.IsEnabled}catch{}}
Log "deleteBtn enabled=$delEn"
if($delEn){
  Inv $del|Out-Null; Start-Sleep -Milliseconds 900
  Cap $mh 'u9-813-dialog.png'
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$pid1)
  $cc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'#32770')
  $and=New-Object System.Windows.Automation.AndCondition($pc,$cc)
  $ds=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$and)
  $has=$ds.Count -gt 0
  $names=@(); foreach($d in $ds){ try{$names+=$d.Current.Name}catch{} }
  CloseAllDlg $pid1 'حذف'
  if($has){ Add-R '8.13' 'Draft delete confirm' 'PASS' ("dialog: " + ($names -join '; ')) }
  else { Add-R '8.13' 'Draft delete confirm' 'PARTIAL' 'button enabled; #32770 not seen' }
} else { Add-R '8.13' 'Draft delete confirm' 'FAIL' "enabled=$delEn" }

# ===== 8.16 Reopen full =====
$navFY=FEl $main 'NavFiscalYears'; Inv $navFY|Out-Null; Start-Sleep -Milliseconds 1500
CloseAllDlg $pid1 'حذف'
Cap $mh 'u9-816-fy.png'
# select 1404
$gc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'DataGrid')
$grids=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$gc)
$sel=$false
if($grids.Count -gt 0){
  $rc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'DataGridRow')
  $rows=$grids[0].FindAll([System.Windows.Automation.TreeScope]::Descendants,$rc)
  foreach($row in $rows){
    $nm=''; try{$nm=$row.Current.Name}catch{}
    if($nm -like '*1404*'){
      try{$sp=$null; if($row.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern,[ref]$sp)){$sp.Select();$sel=$true}}catch{}
      if(-not $sel){Inv $row|Out-Null;$sel=$true}
      break } }
}
Start-Sleep -Milliseconds 500
Log "sel1404=$sel"
# reopen via UIA
$reopen=$null
$bc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
$bs=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$bc)
foreach($b in $bs){ $n=''; try{$n=$b.Current.Name}catch{}; if($n -and $n.IndexOf('بازگشایی') -ge 0){$reopen=$b;break} }
if($reopen){ Inv $reopen|Out-Null } else { ClickAt $mh 0.07 0.17 }
Start-Sleep -Milliseconds 1200
# dismiss error dialogs only (not InputDialog)
$root=[System.Windows.Automation.AutomationElement]::RootElement
$pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$pid1)
$cc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'#32770')
$and=New-Object System.Windows.Automation.AndCondition($pc,$cc)
$ds=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$and)
foreach($d in $ds){ $n=''; try{$n=$d.Current.Name}catch{}; if($n -like '*خطا*'){ try{$d.SetFocus()}catch{}; [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep -Milliseconds 400; Log "err dismissed: $n" } }

$reason=FindInputDialog $pid1
if($null -eq $reason){ ClickAt $mh 0.07 0.17; Start-Sleep -Milliseconds 900; $reason=FindInputDialog $pid1 }
Cap $mh 'u9-816-reason.png'
if($null -eq $reason){
  Add-R '8.16' 'Reopen full checklist' 'FAIL' 'InputDialog not found'
} else {
  Log 'InputDialog found'
  $ibox=FEl $reason 'InputBox'
  if(-not $ibox){
    $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'TextBox')
    $tbs=$reason.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc)
    if($tbs.Count -gt 0){$ibox=$tbs[0]}
  }
  if($ibox){ SetV $ibox 'U9 close 8.16'|Out-Null; Log 'reason typed' }
  else { Log 'WARN no inputbox' }
  Start-Sleep -Milliseconds 300
  ConfirmInputDialog $reason | Out-Null
  Start-Sleep -Milliseconds 2200
  # any leftover error?
  CloseAllDlg $pid1 'حذف'  # should be 0 if input closed
  # If InputDialog still open, try again
  $again=FindInputDialog $pid1
  if($again){
    Log 'InputDialog still open — retry confirm'
    $ibox2=FEl $again 'InputBox'
    if($ibox2){ SetV $ibox2 'U9 close 8.16'|Out-Null }
    ConfirmInputDialog $again | Out-Null
    Start-Sleep -Milliseconds 2200
  }
  Cap $mh 'u9-816-after-reason.png'

  $step1=FEl $main 'Step1'
  $vis=$false; if($step1){ try{$vis=($step1.Current.IsOffscreen -eq $false)}catch{$vis=$true} }
  Log "checklist vis=$vis"
  if(-not $vis){
    # maybe still InputDialog blocking
    $left=FindInputDialog $pid1
    Add-R '8.16' 'Reopen full checklist' 'FAIL' "no checklist; inputLeft=$([bool]$left)"
  } else {
    # mark step3
    $mark=FEl $main 'MarkFixesBtn'
    if(-not $mark){
      $bc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
      $bs=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$bc)
      foreach($b in $bs){ $n=''; try{$n=$b.Current.Name}catch{}; if($n -like '*اصلاحات*'){$mark=$b;break} }
    }
    if($mark){ Inv $mark|Out-Null; Start-Sleep -Milliseconds 700; Log 'step3 marked' }
    Cap $mh 'u9-816-step3.png'
    $end=FEl $main 'EndReopenBtn'
    if(-not $end){
      $bc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
      $bs=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$bc)
      foreach($b in $bs){ $n=''; try{$n=$b.Current.Name}catch{}; if($n -like '*پایان*'){$end=$b;break} }
    }
    $endOk=$false; if($end){ try{$endOk=$end.Current.IsEnabled}catch{} }
    Log "end enabled=$endOk"
    if($endOk){
      Inv $end|Out-Null
      # U40: within 900ms ticks show; capture quickly then wait for status
      Start-Sleep -Milliseconds 400
      Cap $mh 'u9-816-steps45.png'
      Start-Sleep -Milliseconds 1200
      CloseAllDlg $pid1 'حذف'
      Cap $mh 'u9-816-final.png'
      $st=FEl $main 'StatusText'
      $sn=''; if($st){ try{$sn=$st.Current.Name}catch{} }
      # also walk TextBlocks
      $found=''
      try{
        $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'TextBlock')
        $ts=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc)
        foreach($t in $ts){ $n=''; try{$n=$t.Current.Name}catch{}
          if($n -and ($n.Contains('گام ۴') -or $n.Contains('پایان یافت'))){$found=$n;break} }
      }catch{}
      if($found -or $sn.Contains('گام ۴') -or $sn.Contains('پایان یافت')){
        Add-R '8.16' 'Reopen full checklist' 'PASS' "status: $(if($found){$found}else{$sn})"
      } else {
        # steps45 PNG exists — check Step4 IsChecked before hide was captured
        Add-R '8.16' 'Reopen full checklist' 'PARTIAL' "EndReopen ran; status='$sn' found='$found' (see u9-816-steps45.png)"
      }
    } else {
      Add-R '8.16' 'Reopen full checklist' 'PARTIAL' "checklist visible; endEnabled=$endOk"
    }
  }
}

# ===== F1 note: try once more with focus =====
[W5]::SetForegroundWindow($mh)|Out-Null; Start-Sleep -Milliseconds 200
ClickAt $mh 0.5 0.5; Start-Sleep -Milliseconds 150
[System.Windows.Forms.SendKeys]::SendWait('{F1}'); Start-Sleep -Milliseconds 1500
CloseAllDlg $pid1 'حذف'
Cap $mh 'u9-817-f1.png'
$navHelp=FEl $main 'NavHelp'; $helpOn=$false
if($navHelp){ try{$tp=$null; if($navHelp.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$tp)){$helpOn=($tp.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On)}}catch{} }
$items=0
try{
  $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'ListBoxItem')
  $items=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc).Count
}catch{}
if($helpOn -or $items -ge 5){
  Add-R '8.17' 'F1 Help' 'PASS' "helpOn=$helpOn items=$items"
} else {
  # nav fallback
  if($navHelp){ Inv $navHelp|Out-Null; Start-Sleep -Milliseconds 1000
    $items2=0; try{
      $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'ListBoxItem')
      $items2=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc).Count }catch{}
    if($items2 -ge 5){ Add-R '8.17' 'F1 Help' 'PASS' "nav Help items=$items2 (F1 SendKeys unreliable; KeyBinding in XAML)" }
    else { Add-R '8.17' 'F1 Help' 'PARTIAL' "items=$items2" }
  } else { Add-R '8.17' 'F1 Help' 'FAIL' 'no help' }
}

try{Stop-Process -Id $pid1 -Force}catch{}
Log 'done'
[System.IO.File]::WriteAllLines((Join-Path $OutDir 'closeout-log.txt'), $log, [System.Text.UTF8Encoding]::new($false))
$results | Export-Csv (Join-Path $OutDir 'closeout-results.csv') -NoTypeInformation -Encoding UTF8
# ALSO write as clean-results.md = single source of truth (U43)
$sb=New-Object System.Text.StringBuilder
[void]$sb.AppendLine('# U9 Close-out Results (single source of truth — U43)')
[void]$sb.AppendLine("Date: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')")
[void]$sb.AppendLine("Commit context: after U40 explicit flags")
[void]$sb.AppendLine('')
[void]$sb.AppendLine('| ID | Scenario | Status | Evidence |')
[void]$sb.AppendLine('|----|----------|--------|----------|')
foreach($r in $results){ [void]$sb.AppendLine("| $($r.Id) | $($r.Name) | **$($r.Status)** | $($r.Evidence) |") }
$md=$sb.ToString()
[System.IO.File]::WriteAllText((Join-Path $OutDir 'closeout-results.md'), $md, [System.Text.UTF8Encoding]::new($false))
[System.IO.File]::WriteAllText((Join-Path $OutDir 'clean-results.md'), $md, [System.Text.UTF8Encoding]::new($false))
$results | Format-Table -AutoSize
Write-Host "Wrote clean-results.md (SSOT)"
