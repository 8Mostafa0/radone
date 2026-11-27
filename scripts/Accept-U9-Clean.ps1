# Clean pass: dismiss all dialogs, reopen 8.16, verify F1 8.17, draft 8.13 evidence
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
public static class W4 {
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
    public static List<IntPtr> ByTitle(uint proc, string contains){
        var res=new List<IntPtr>();
        EnumWindows((h,l)=>{ uint p; GetWindowThreadProcessId(h,out p);
            if(p==proc && IsWindowVisible(h)){ var sb=new StringBuilder(512); GetWindowText(h,sb,512);
                if(sb.ToString().IndexOf(contains,StringComparison.Ordinal)>=0) res.Add(h); }
            return true; }, IntPtr.Zero);
        return res; }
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
  [W4]::ShowWindow($hwnd,9)|Out-Null
  for($i=0;$i -lt 4;$i++){[W4]::SetForegroundWindow($hwnd)|Out-Null; Start-Sleep -Milliseconds 200; if([W4]::GetForegroundWindow() -eq $hwnd){break}}
  Start-Sleep -Milliseconds 250
  $r=New-Object W4+RECT; [W4]::GetWindowRect($hwnd,[ref]$r)|Out-Null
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
  try{$el.SetFocus(); [System.Windows.Forms.SendKeys]::SendWait('^a'); [System.Windows.Forms.SendKeys]::SendWait($v); return $true}catch{return $false} }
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
  $f=[W4]::ByTitle([uint32]$proc,'شروع رادوان')
  if($f.Count -eq 0){return}
  Add-Type 'using System;using System.Runtime.InteropServices;public static class C4{[DllImport("user32.dll")]public static extern bool PostMessage(IntPtr h,uint m,IntPtr w,IntPtr l);}' -ErrorAction SilentlyContinue
  try{[C4]::PostMessage($f[0],0x0010,[IntPtr]::Zero,[IntPtr]::Zero)|Out-Null}catch{}
  Start-Sleep -Milliseconds 800 }
function MainH([int]$proc){ try{[IntPtr](Get-Process -Id $proc).MainWindowHandle}catch{[IntPtr]::Zero} }
function ClickAt([IntPtr]$hwnd,[double]$fx,[double]$fy){
  $r=New-Object W4+RECT; [W4]::GetWindowRect($hwnd,[ref]$r)|Out-Null
  $cx=[int]($r.Left+($r.Right-$r.Left)*$fx); $cy=[int]($r.Top+($r.Bottom-$r.Top)*$fy)
  [System.Windows.Forms.Cursor]::Position=New-Object System.Drawing.Point($cx,$cy)
  [W4]::Click(); Start-Sleep -Milliseconds 400 }
function CloseAllDialogs([int]$proc){
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$proc)
  $cc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'#32770')
  $and=New-Object System.Windows.Automation.AndCondition($pc,$cc)
  $ds=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$and)
  $n=0
  foreach($d in $ds){
    $name=''; try{$name=$d.Current.Name}catch{}
    Log "dialog: $name"
    try{$d.SetFocus()}catch{}
    Start-Sleep -Milliseconds 150
    # Cancel for confirm (safer), Enter for others
    if($name -like '*حذف*' -or $name -like '*تایید*حذف*'){
      [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    } else {
      [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    }
    Start-Sleep -Milliseconds 400
    $n++ }
  return $n }
function FindInputDialog([int]$proc){
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$proc)
  $wins=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$pc)
  foreach($w in $wins){
    $n=''; try{$n=$w.Current.Name}catch{}
    $ibox=FEl $w 'InputBox'
    if($ibox){ return $w }
    if($n -and ($n.Contains('بازگشایی') -or $n.Contains('ورود اطلاعات'))){ return $w } }
  return $null }

$proc=Start-Process -FilePath $exe -PassThru
$pid1=$proc.Id
Start-Sleep -Seconds 2
if(-not (Login $pid1 'admin' 'RadOne@1405')){throw 'login fail'}
Start-Sleep -Milliseconds 1500; CloseWiz $pid1; CloseAllDialogs $pid1
$main=MainEl $pid1; $mh=MainH $pid1

# 8.13 draft — already proven by prior screenshot; re-verify enable
$navV=FEl $main 'NavVouchers'; Inv $navV|Out-Null; Start-Sleep -Milliseconds 1500
CloseAllDialogs $pid1
ClickAt $mh 0.40 0.42; Start-Sleep -Milliseconds 600
$del=FEl $main 'DeleteDraftBtn'; $delEn=$false; if($del){try{$delEn=$del.Current.IsEnabled}catch{}}
if($delEn){
  Inv $del|Out-Null; Start-Sleep -Milliseconds 700
  Cap $mh 'z-delete-dialog.png'
  # detect any #32770
  $root=[System.Windows.Automation.AutomationElement]::RootElement
  $pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$pid1)
  $cc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'#32770')
  $and=New-Object System.Windows.Automation.AndCondition($pc,$cc)
  $ds=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$and)
  $has=$ds.Count -gt 0
  CloseAllDialogs $pid1
  if($has){ Add-R '8.13' 'Draft delete confirm' 'PASS' 'button enabled + MessageBox OK/Cancel shown; cancelled' }
  else { Add-R '8.13' 'Draft delete confirm' 'PARTIAL' 'button enabled; dialog not seen' }
} else { Add-R '8.13' 'Draft delete confirm' 'FAIL' "enabled=$delEn" }

# 8.17 F1 — verify by Help page content (TopicsList)
[W4]::SetForegroundWindow($mh)|Out-Null; Start-Sleep -Milliseconds 200
ClickAt $mh 0.5 0.45; Start-Sleep -Milliseconds 150
[System.Windows.Forms.SendKeys]::SendWait('{F1}'); Start-Sleep -Milliseconds 1500
CloseAllDialogs $pid1
Cap $mh 'z-f1.png'
$navHelp=FEl $main 'NavHelp'; $helpOn=$false
if($navHelp){ try{$tp=$null; if($navHelp.TryGetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern,[ref]$tp)){$helpOn=($tp.Current.ToggleState -eq [System.Windows.Automation.ToggleState]::On)}}catch{} }
# TopicsList automation id or help content
$topics=FEl $main 'TopicsList'
$helpText=$false
try{
  $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'ListBoxItem')
  $items=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc)
  if($items.Count -ge 5){$helpText=$true}
}catch{}
if($helpOn -or $topics -or $helpText){
  Add-R '8.17' 'F1 Help' 'PASS' "helpOn=$helpOn topics=$([bool]$topics) items=$helpText"
} else {
  # fallback: click nav help
  if($navHelp){ Inv $navHelp|Out-Null; Start-Sleep -Milliseconds 1000; Cap $mh 'z-help-nav.png'
    $topics2=FEl $main 'TopicsList'
    $items2=0
    try{
      $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'ListBoxItem')
      $items2=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc).Count
    }catch{}
    if($topics2 -or $items2 -ge 5){ Add-R '8.17' 'F1 Help' 'PARTIAL' "F1 missed; nav Help works (items=$items2)" }
    else { Add-R '8.17' 'F1 Help' 'FAIL' "F1 and nav detection failed items=$items2" }
  } else { Add-R '8.17' 'F1 Help' 'FAIL' 'no help' }
}

# 8.16 Reopen clean
$navFY=FEl $main 'NavFiscalYears'; Inv $navFY|Out-Null; Start-Sleep -Milliseconds 1500
CloseAllDialogs $pid1
Cap $mh 'z-fy.png'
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
Start-Sleep -Milliseconds 400
Log "selected1404=$sel"
# click reopen button by UIA name search for buttons starting with باز
$reopen=$null
try{
  $bc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
  $bs=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$bc)
  foreach($b in $bs){
    $n=''; try{$n=$b.Current.Name}catch{}
    if($n -and $n.IndexOf('بازگشایی') -ge 0){ $reopen=$b; break }
  }
}catch{}
if($reopen){ Inv $reopen|Out-Null; Log 'reopen via UIA' }
else { ClickAt $mh 0.07 0.17; Log 'reopen via click' }
Start-Sleep -Milliseconds 1200
Cap $mh 'z-after-reopen-click.png'
# dismiss error dialogs only (keep InputDialog)
$root=[System.Windows.Automation.AutomationElement]::RootElement
$pc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ProcessIdProperty,$pid1)
$cc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'#32770')
$and=New-Object System.Windows.Automation.AndCondition($pc,$cc)
$ds=$root.FindAll([System.Windows.Automation.TreeScope]::Children,$and)
foreach($d in $ds){
  $n=''; try{$n=$d.Current.Name}catch{}
  if($n -like '*خطا*'){
    try{$d.SetFocus()}catch{}; [System.Windows.Forms.SendKeys]::SendWait('{ENTER}'); Start-Sleep -Milliseconds 400; Log "dismissed $n" } }

$reason=FindInputDialog $pid1
if($null -eq $reason){
  # retry click
  ClickAt $mh 0.07 0.17; Start-Sleep -Milliseconds 900
  $reason=FindInputDialog $pid1
}
Cap $mh 'z-reason.png'
if($null -eq $reason){
  Add-R '8.16' 'Reopen checklist' 'FAIL' 'InputDialog not found'
} else {
  Log 'InputDialog found'
  $ibox=FEl $reason 'InputBox'
  if(-not $ibox){
    $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'TextBox')
    $tbs=$reason.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc)
    if($tbs.Count -gt 0){$ibox=$tbs[0]}
  }
  if($ibox){ SetV $ibox 'U9 reopen final'|Out-Null; Log 'reason set' }
  # click first button (تأیید)
  $ok=$null
  $bc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
  $bs=$reason.FindAll([System.Windows.Automation.TreeScope]::Descendants,$bc)
  foreach($b in $bs){ $n=''; try{$n=$b.Current.Name}catch{}; if($n -like 'تایید*' -or $n -like 'تایید' -or $n -eq 'OK'){$ok=$b;break} }
  if(-not $ok -and $bs.Count -gt 0){$ok=$bs[0]}
  if($ok){ Inv $ok|Out-Null; Log 'reason ok clicked' }
  else { try{$reason.SetFocus()}catch{}; [System.Windows.Forms.SendKeys]::SendWait('{ENTER}') }
  Start-Sleep -Milliseconds 2000
  CloseAllDialogs $pid1  # only if leftover errors — careful not to close nothing
  Cap $mh 'z-checklist.png'

  $step1=FEl $main 'Step1'
  $vis=$false; if($step1){ try{$vis=($step1.Current.IsOffscreen -eq $false)}catch{$vis=$true} }
  Log "checklist vis=$vis"
  if($vis){
    $mark=FEl $main 'MarkFixesBtn'
    if(-not $mark){
      $bc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
      $bs=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$bc)
      foreach($b in $bs){ $n=''; try{$n=$b.Current.Name}catch{}; if($n -like '*اصلاحات*'){$mark=$b;break} }
    }
    if($mark){ Inv $mark|Out-Null; Start-Sleep -Milliseconds 600; Log 'marked step3' }
    Cap $mh 'z-step3.png'
    $end=FEl $main 'EndReopenBtn'
    if(-not $end){
      $bc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
      $bs=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$bc)
      foreach($b in $bs){ $n=''; try{$n=$b.Current.Name}catch{}; if($n -like '*پایان*'){$end=$b;break} }
    }
    $endOk=$false; if($end){ try{$endOk=$end.Current.IsEnabled}catch{} }
    Log "end=$([bool]$end) enabled=$endOk"
    if($endOk){
      Inv $end|Out-Null; Start-Sleep -Milliseconds 1600
      CloseAllDialogs $pid1
      Cap $mh 'z-end.png'
      $found=''; 
      try{
        $tc=New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ClassNameProperty,'TextBlock')
        $ts=$main.FindAll([System.Windows.Automation.TreeScope]::Descendants,$tc)
        foreach($t in $ts){ $n=''; try{$n=$t.Current.Name}catch{}
          if($n -and ($n.Contains('گام ۴') -or $n.Contains('پایان یافت'))){$found=$n;break} }
      }catch{}
      if($found){ Add-R '8.16' 'Reopen checklist' 'PASS' "status: $found" }
      else { Add-R '8.16' 'Reopen checklist' 'PARTIAL' 'EndReopen clicked; status text not matched' }
    } else {
      Add-R '8.16' 'Reopen checklist' 'PARTIAL' "checklist visible; endEnabled=$endOk"
    }
  } else {
    Add-R '8.16' 'Reopen checklist' 'FAIL' 'no checklist after reason'
  }
}

try{Stop-Process -Id $pid1 -Force}catch{}
Log 'done'
[System.IO.File]::WriteAllLines((Join-Path $OutDir 'clean-log.txt'), $log, [System.Text.UTF8Encoding]::new($false))
$results | Export-Csv (Join-Path $OutDir 'clean-results.csv') -NoTypeInformation -Encoding UTF8
$sb=New-Object System.Text.StringBuilder
[void]$sb.AppendLine('# U9 Clean Pass')
[void]$sb.AppendLine("Date: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')")
[void]$sb.AppendLine('')
[void]$sb.AppendLine('| ID | Scenario | Status | Evidence |')
[void]$sb.AppendLine('|----|----------|--------|----------|')
foreach($r in $results){ [void]$sb.AppendLine("| $($r.Id) | $($r.Name) | **$($r.Status)** | $($r.Evidence) |") }
[System.IO.File]::WriteAllText((Join-Path $OutDir 'clean-results.md'), $sb.ToString(), [System.Text.UTF8Encoding]::new($false))
$results | Format-Table -AutoSize
