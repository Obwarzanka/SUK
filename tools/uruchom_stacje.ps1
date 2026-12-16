# SUK – symulator LCS
# © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
# Zakaz edycji bez zgody autora.

<#
.SYNOPSIS
  Okno z listą wszystkich stacji: „Otwórz w EZ” (edytor zobrazowania, *.zob.json) i „Uruchom SUK” (pulpit, *_zob.json).
.DESCRIPTION
  Stacje z projekty_ut (bez folderów „_…”) i z ..\SUKdriver\stacje. Uruchamia zbudowane programy (bin\Release) bez budowania,
  więc można otworzyć kilka naraz; budowanie – przycisk „Zbuduj programy” (przy zamkniętych programach).
  Kilka SUK naraz: zaznacz stacje (Ctrl / Shift + klik) i „Uruchom SUK” – łączą się przez serwer SRK gry (SimRailLAN), bo mod nadaje tylko do jednego.
  -Lista – sama lista w konsoli; -Zrzut plik.png – obraz okna (test).
#>
param([switch]$Lista, [string]$Zrzut)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$exeEZ = Join-Path $repo 'app\Lcs.EdytorZobrazowania2\bin\Release\net10.0-windows\EdytorZobrazowania2.exe'
$exeSUK = Join-Path $repo 'app\LcsWidzew\bin\Release\net10.0-windows\LcsWidzew.exe'

function Get-Stacje {
    $zrodla = @(@{ N = 'projekty_ut'; K = Join-Path $repo 'projekty_ut' }, @{ N = 'SUKdriver'; K = Join-Path (Split-Path $repo -Parent) 'SUKdriver\stacje' })
    $wyn = @{}
    foreach ($z in $zrodla | Where-Object { Test-Path -LiteralPath $_.K }) {
        foreach ($f in Get-ChildItem -LiteralPath $z.K -Recurse -File -Filter '*zob.json') {
            $wzgl = $f.FullName.Substring($z.K.Length + 1)
            if ($wzgl -match '(^|\\)_') { continue }
            $ez = $f.Name.EndsWith('.zob.json'); if (-not $ez -and -not $f.Name.EndsWith('_zob.json')) { continue }
            $nazwa = $f.Name.Substring(0, $f.Name.Length - 9)
            # stacje\X\edytor\X.zob.json → pulpit stacji\X\X_zob.json (jak „Buduj pulpit SUK”)
            $kat = $f.DirectoryName; if ((Split-Path $kat -Leaf) -eq 'edytor') { $kat = Split-Path $kat -Parent }
            $k = "$kat|$nazwa".ToLowerInvariant()
            if (-not $wyn[$k]) { $wyn[$k] = [pscustomobject]@{ Nazwa = $nazwa; Zrodlo = $z.N; EZ = $null; SUK = $null } }
            if ($ez) { $wyn[$k].EZ = $f } else { $wyn[$k].SUK = $f }
        }
    }
    $wyn.Values | Sort-Object Nazwa, Zrodlo
}
function Get-Stan($s) {
    if (-not $s.SUK) { 'brak – zbuduj w EZ („Buduj pulpit SUK”)' }
    elseif ($s.EZ -and $s.EZ.LastWriteTime -gt $s.SUK.LastWriteTime.AddMinutes(1)) { 'jest, ale rysunek nowszy – przebuduj w EZ' }
    else { 'gotowy' }
}

if ($Lista) { Get-Stacje | ForEach-Object { [pscustomobject]@{ Stacja = $_.Nazwa; Folder = $_.Zrodlo; EZ = [bool]$_.EZ; SUK = Get-Stan $_ } } | Format-Table -AutoSize | Out-String -Width 200; exit 0 }

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
[System.Windows.Forms.Application]::EnableVisualStyles()
$w = New-Object System.Windows.Forms.Form -Property @{ Text = 'Stacje – EZ i SUK'; ClientSize = '860,600'; StartPosition = 'CenterScreen'; MinimumSize = '700,400'; Font = New-Object System.Drawing.Font('Segoe UI', 10) }
$szukaj = New-Object System.Windows.Forms.TextBox -Property @{ Left = 80; Top = 12; Width = 768; Anchor = 'Top,Left,Right' }
$w.Controls.Add((New-Object System.Windows.Forms.Label -Property @{ Text = 'Szukaj:'; Left = 12; Top = 15; Width = 64 }))
$w.Controls.Add($szukaj)
$lv = New-Object System.Windows.Forms.ListView -Property @{ Left = 12; Top = 46; Width = 836; Height = 456; Anchor = 'Top,Bottom,Left,Right'; View = 'Details'; FullRowSelect = $true; MultiSelect = $true; HideSelection = $false }
[void]$lv.Columns.Add('Stacja', 300); [void]$lv.Columns.Add('Folder', 110); [void]$lv.Columns.Add('Pulpit SUK', 400)
$w.Controls.Add($lv)
function New-Przycisk($t, $x, $sz) {
    $b = New-Object System.Windows.Forms.Button -Property @{ Text = $t; Left = $x; Top = 550; Width = $sz; Height = 36; Anchor = 'Bottom,Left' }
    $w.Controls.Add($b); $b
}
$bEZ = New-Przycisk 'Otwórz w EZ' 12 150; $bSUK = New-Przycisk 'Uruchom SUK' 170 150
$bUT = New-Przycisk 'SUK – lista układów UT' 328 190; $bOd = New-Przycisk 'Odśwież' 526 100; $bBud = New-Przycisk 'Zbuduj programy' 634 150

$plikSrk = Join-Path $env:LOCALAPPDATA 'SUK\LcsWidzew\srk_adres.txt'
$cSrk = New-Object System.Windows.Forms.CheckBox -Property @{ Text = 'SUK przez serwer SRK gry (SimRailLAN), adres:'; Left = 14; Top = 512; Width = 330; Height = 26; Anchor = 'Bottom,Left' }
$tSrk = New-Object System.Windows.Forms.TextBox -Property @{ Left = 350; Top = 512; Width = 250; Anchor = 'Bottom,Left'; Text = 'tcp://127.0.0.1:51528' }
if (Test-Path -LiteralPath $plikSrk) { $a = "$(Get-Content -LiteralPath $plikSrk -Raw)".Trim(); if ($a) { $tSrk.Text = $a } }
$w.Controls.Add($cSrk); $w.Controls.Add($tSrk)

$script:stacje = @()
function Update-Lista {
    $lv.BeginUpdate(); $lv.Items.Clear()
    foreach ($s in $script:stacje | Where-Object { $_.Nazwa.IndexOf($szukaj.Text.Trim(), [StringComparison]::CurrentCultureIgnoreCase) -ge 0 }) {
        $it = New-Object System.Windows.Forms.ListViewItem($s.Nazwa); [void]$it.SubItems.Add($s.Zrodlo); [void]$it.SubItems.Add((Get-Stan $s)); $it.Tag = $s
        [void]$lv.Items.Add($it)
    }
    if ($lv.Items.Count) { $lv.Items[0].Selected = $true }
    $lv.EndUpdate(); Update-Przyciski
}
function Get-Wybrane { foreach ($it in $lv.SelectedItems) { $it.Tag } }
function Update-Przyciski {
    $s = @(Get-Wybrane); $n = @($s | Where-Object { $_.SUK }).Count
    $bEZ.Enabled = $s.Count -eq 1 -and [bool]$s[0].EZ; $bSUK.Enabled = $n -gt 0
    $bSUK.Text = if ($n -gt 1) { "Uruchom SUK ($n)" } else { 'Uruchom SUK' }
    # kilka SUK naraz – tylko przez serwer SRK (port UDP moda dostaje jeden program)
    if ($n -gt 1) { $cSrk.Checked = $true }
    $cSrk.Enabled = $n -le 1
}
function Start-Program($exe, $arg) {
    if (-not (Test-Path -LiteralPath $exe)) { [void][System.Windows.Forms.MessageBox]::Show("Program nie jest zbudowany:`n$exe`n`nKliknij przycisk: Zbuduj programy.", 'Stacje'); return }
    $p = @{ FilePath = $exe; WorkingDirectory = Split-Path $exe }; if ($arg) { $p.ArgumentList = $arg }
    try { Start-Process @p } catch { [void][System.Windows.Forms.MessageBox]::Show($_.Exception.Message, 'Stacje') }
}
$lv.Add_SelectedIndexChanged({ Update-Przyciski })
$szukaj.Add_TextChanged({ Update-Lista })
$bEZ.Add_Click({ Start-Program $exeEZ "`"$(@(Get-Wybrane)[0].EZ.FullName)`"" })
$bSUK.Add_Click({
    $tryb = '--simrail'
    if ($cSrk.Checked) {
        $adr = $tSrk.Text.Trim()
        if ($adr -notmatch '^[\w.:/\[\]-]+$') { [void][System.Windows.Forms.MessageBox]::Show('Wpisz adres serwera SRK, np. tcp://127.0.0.1:51528.', 'Stacje'); return }
        $tryb = "--srk $adr"
        try { [void](New-Item -ItemType Directory -Force (Split-Path $plikSrk)); [IO.File]::WriteAllText($plikSrk, $adr) } catch { }
    }
    foreach ($s in @(Get-Wybrane | Where-Object { $_.SUK })) { Start-Program $exeSUK "--station `"$($s.SUK.FullName)`" $tryb" }
})
$lv.Add_DoubleClick({ if ($bSUK.Enabled) { $bSUK.PerformClick() } elseif ($bEZ.Enabled) { $bEZ.PerformClick() } })
$bUT.Add_Click({ Start-Program $exeSUK $null })
$bOd.Add_Click({ $script:stacje = @(Get-Stacje); Update-Lista })
$bBud.Add_Click({
    $dn = Join-Path $repo '.tools\dotnet\dotnet.exe'; if (-not (Test-Path $dn)) { $dn = 'dotnet' }
    Start-Process cmd.exe -WorkingDirectory (Join-Path $repo 'app') -ArgumentList "/c `"`"$dn`" build LcsWidzew\LcsWidzew.csproj -c Release --nologo & `"$dn`" build Lcs.EdytorZobrazowania2\Lcs.EdytorZobrazowania2.csproj -c Release --nologo & pause`""
})
$script:stacje = @(Get-Stacje); Update-Lista
if ($Zrzut) {
    $w.Add_Shown({ $w.Refresh(); $b = New-Object System.Drawing.Bitmap($w.Width, $w.Height); $w.DrawToBitmap($b, (New-Object System.Drawing.Rectangle(0, 0, $w.Width, $w.Height))); $b.Save($Zrzut); $w.Close() })
}
[void]$w.ShowDialog()
