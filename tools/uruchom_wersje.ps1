# SUK – symulator LCS
# © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
# Zakaz edycji bez zgody autora.

<#
.SYNOPSIS
  Uruchamia wybraną wersję SUK, Edytora zobrazowania albo Edytora UT, opcjonalnie z plikiem stacji.
.DESCRIPTION
  Wersje:
    repo      – bieżący kod z repozytorium (budowany przed startem, jak uruchom.bat),
    SUKdriver – robocza paczka ..\SUKdriver (obok repozytorium),
    0.1.x     – wydania z artifacts\release\SUK-<wersja>-win-x64 (gotowe programy, bez budowania).
  Stacje: z folderu stacje\ wybranej paczki i z SUKdriver\stacje. SUK otwiera <układ>_zob.json (pulpit taki, jaki jest zapisany –
  przebudowę z zobrazowania robi „Buduj pulpit SUK” w edytorze albo stacje\uruchom_pulpit.cmd), Edytor zobrazowania <układ>.zob.json,
  Edytor UT <układ>.ut.json.
.EXAMPLE
  uruchom_wersje.bat                                        (menu)
  uruchom_wersje.bat -Lista                                 (same listy wersji i stacji)
  uruchom_wersje.bat -Wersja SUKdriver -Program SUK -Stacja B
  uruchom_wersje.bat -Wersja 0.1.4 -Program EZ -Stacja B
  uruchom_wersje.bat -Wersja repo -Program UT
#>
param(
    [string]$Wersja,
    [ValidateSet('', 'SUK', 'EZ', 'UT')][string]$Program = '',
    [string]$Stacja,       # nazwa folderu stacji albo pełna ścieżka pliku; „-” = bez stacji
    [switch]$Lista
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..')).Path
$driver = Join-Path (Split-Path $repo -Parent) 'SUKdriver'

$programy = [ordered]@{
    SUK = @{ Nazwa = 'SUK (pulpit)';         Folder = 'SUK';                 Exe = 'LcsWidzew';           Projekt = 'LcsWidzew';               Plik = '*_zob.json' }
    EZ  = @{ Nazwa = 'Edytor zobrazowania';  Folder = 'EdytorZobrazowania2'; Exe = 'EdytorZobrazowania2'; Projekt = 'Lcs.EdytorZobrazowania2'; Plik = '*.zob.json' }
    UT  = @{ Nazwa = 'Edytor UT';            Folder = 'EdytorUT';            Exe = 'EdytorUT';            Projekt = 'Lcs.EdytorUT';            Plik = '*.ut.json' }
}

function Get-Opis([string]$kat) {
    $w = Join-Path $kat 'WERSJA.txt'
    if (-not (Test-Path $w)) { return '' }
    $l = @(Get-Content $w -Encoding UTF8)
    $zb = ($l | Where-Object { $_ -like 'zbudowano:*' } | Select-Object -First 1) -replace '^zbudowano:\s*', ''
    "$($l[0])$(if ($zb) { ", zbudowano $zb" })"
}

# --- wersje
$wersje = @()
$commit = (git -C $repo log -1 --format='%h %cd' --date=format:'%Y-%m-%d %H:%M') 2>$null
$wersje += [pscustomobject]@{ Klucz = 'repo'; Opis = "bieżący kod z repozytorium (buduje przed startem; $commit)"; Kat = $repo; Repo = $true }
if (Test-Path (Join-Path $driver 'programy')) {
    $wersje += [pscustomobject]@{ Klucz = 'SUKdriver'; Opis = "robocza paczka SUKdriver ($(Get-Opis $driver))"; Kat = $driver; Repo = $false }
}
$rel = Join-Path $repo 'artifacts\release'
if (Test-Path $rel) {
    Get-ChildItem $rel -Directory -Filter 'SUK-*-win-x64' |
        ForEach-Object { [pscustomobject]@{ K = ($_.Name -replace '^SUK-|-win-x64$', ''); D = $_ } } |
        Sort-Object { try { [version]$_.K } catch { [version]'0.0' } } -Descending |
        ForEach-Object { $wersje += [pscustomobject]@{ Klucz = $_.K; Opis = "wydanie ($(Get-Opis $_.D.FullName))"; Kat = $_.D.FullName; Repo = $false } }
}

# --- pliki stacji (folder stacji i jego edytor\), bez kopii zapasowych
function Get-PlikiStacji($wer, $prog) {
    $zrodla = @()
    if (-not $wer.Repo) { $zrodla += Join-Path $wer.Kat 'stacje' }
    $zrodla += Join-Path $driver 'stacje'
    $zrodla = $zrodla | Where-Object { Test-Path $_ } | ForEach-Object { (Resolve-Path $_).Path } | Select-Object -Unique
    $koncowka = $prog.Plik.TrimStart('*')
    foreach ($z in $zrodla) {
        foreach ($st in Get-ChildItem $z -Directory | Where-Object { $_.Name -ne 'narzedzia' }) {
            foreach ($k in @($st.FullName, (Join-Path $st.FullName 'edytor'))) {
                if (-not (Test-Path $k)) { continue }
                Get-ChildItem $k -File -Filter $prog.Plik | Where-Object {
                    $_.Name.EndsWith($koncowka) -and -not ($koncowka -eq '.zob.json' -and $_.Name.EndsWith('_zob.json'))
                } | ForEach-Object {
                    [pscustomobject]@{ Stacja = $st.Name; Plik = $_.FullName; Zrodlo = $z
                        Krotko = "$($st.Name)\$($_.FullName.Substring($st.FullName.Length + 1))" }
                }
            }
        }
    }
}

function Select-Z($tytul, $pozycje, [scriptblock]$opis, [switch]$ZZerem, $zero = '') {
    Write-Host ''; Write-Host $tytul -ForegroundColor Cyan
    if ($ZZerem) { Write-Host "   0. $zero" }
    for ($i = 0; $i -lt $pozycje.Count; $i++) { Write-Host ("  {0,2}. {1}" -f ($i + 1), (& $opis $pozycje[$i])) }
    while ($true) {
        $t = Read-Host 'Numer (Enter = koniec)'
        if (-not $t) { exit 0 }
        $n = 0
        if ([int]::TryParse($t, [ref]$n)) {
            if ($ZZerem -and $n -eq 0) { return $null }
            if ($n -ge 1 -and $n -le $pozycje.Count) { return $pozycje[$n - 1] }
        }
        Write-Host 'Nie ma takiej pozycji.' -ForegroundColor Yellow
    }
}

if ($Lista) {
    Write-Host 'Wersje:' -ForegroundColor Cyan
    $wersje | ForEach-Object { Write-Host ("  {0,-10} {1}" -f $_.Klucz, $_.Opis) }
    foreach ($p in $programy.Keys) {
        Write-Host "Pliki stacji dla $p ($($programy[$p].Plik)):" -ForegroundColor Cyan
        Get-PlikiStacji $wersje[0] $programy[$p] | ForEach-Object { Write-Host "  $($_.Krotko)   [$($_.Zrodlo)]" }
    }
    exit 0
}

# --- wybór
$interaktywnie = -not $Wersja
if ($Wersja) {
    $wer = $wersje | Where-Object { $_.Klucz -eq $Wersja -or "v$($_.Klucz)" -eq $Wersja } | Select-Object -First 1
    if (-not $wer) { throw "Nie ma wersji $Wersja. Dostępne: $(($wersje | ForEach-Object Klucz) -join ', ')" }
} else {
    Write-Host 'Uruchamianie wersji SUK' -ForegroundColor Green
    $wer = Select-Z 'Wersja:' $wersje { param($w) "$($w.Klucz) – $($w.Opis)" }
}

if (-not $Program) {
    $Program = (Select-Z 'Program:' @($programy.Keys) { param($k) $programy[$k].Nazwa })
}
$prog = $programy[$Program]

$plik = $null
if ($Stacja -and $Stacja -ne '-') {
    if (Test-Path $Stacja -PathType Leaf) { $plik = (Resolve-Path $Stacja).Path }
    else {
        $kand = @(Get-PlikiStacji $wer $prog | Where-Object { $_.Stacja -eq $Stacja })
        if ($kand.Count -eq 0) { throw "Stacja $Stacja nie ma pliku $($prog.Plik) (wersja $($wer.Klucz))" }
        $plik = $kand[0].Plik
        if ($kand.Count -gt 1) { Write-Host "Kilka plików $($prog.Plik) w stacji $Stacja – biorę $($kand[0].Krotko)" -ForegroundColor Yellow }
    }
} elseif (-not $Stacja -and $interaktywnie) {
    $kand = @(Get-PlikiStacji $wer $prog)
    if ($kand.Count -gt 0) {
        $wyb = Select-Z "Stacja ($($prog.Plik)):" $kand { param($k) "$($k.Krotko)$(if ($k.Zrodlo -like "$driver*") { '   [SUKdriver]' } else { '' })" } -ZZerem 'bez stacji'
        if ($wyb) { $plik = $wyb.Plik }
    }
}

$argumenty = @()
if ($plik) { $argumenty = if ($Program -eq 'SUK') { @('--station', $plik) } else { @($plik) } }

Write-Host ''
Write-Host "Start: $($prog.Nazwa), wersja $($wer.Klucz)$(if ($plik) { ", $plik" })" -ForegroundColor Green
if ($wer.Repo) {
    # bieżący kod: budowanie i start przez wspólny launcher (ten sam co uruchom.bat)
    $env:SUK_PROJECT = $prog.Projekt; $env:SUK_EXE = $prog.Exe
    $cmd = Join-Path $repo 'tools\uruchom_program.cmd'
    $linia = '"' + $cmd + '"'
    foreach ($a in $argumenty) { $linia += ' "' + $a + '"' }
    & cmd.exe /c "`"$linia`""
    exit $LASTEXITCODE
}
$exe = Join-Path $wer.Kat "programy\$($prog.Folder)\$($prog.Exe).exe"
if (-not (Test-Path $exe)) { throw "Brak $exe" }
if ($argumenty.Count) { Start-Process $exe -ArgumentList ($argumenty | ForEach-Object { '"' + $_ + '"' }) -WorkingDirectory (Split-Path $exe) }
else { Start-Process $exe -WorkingDirectory (Split-Path $exe) }
