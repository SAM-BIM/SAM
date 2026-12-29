# Targeted Tas validation of SAM PR 234 (TAS-VALIDATION-PLAN.md T1-T10). PowerShell 5.1.
# Same staged-OCCT route as the BS2027 run B-rot20 (IBPSA2027-SAM-OCCT/work/tas/north/run-rot20.ps1): TasProbe prepare with
# the cell assignment mapped by volume and extent (models/<id>-assignment.csv), rotate-z 20, run (gbXML, T3D, TBD, UpdateZones,
# AddIZAMs, annual simulation), results, tbd-surfaces on a copy of the TBD. Isolated APPDATA (copy of the SAM profile).
# Every step is time-boxed; on a timeout the harness and TBD/TSD/TAS3D are killed and that model stops. A TSD of 1 KB or less
# is never opened.
param([string[]]$Models = @('M1-F', 'M2-F', 'M1-R', 'M2-R', 'M0-R'))
$ErrorActionPreference = 'Stop'
$root = 'C:\Users\michal\Documents\SAM_daily\2026-10-25-Softthouse\handover\evidence\2026-12-07-snap-near-tie\tas'
$work = 'C:\Users\michal\Documents\GitHub\SAM-BIM\IBPSA2027-SAM-OCCT\work\tas'
$probe = "$work\probe-bin\TasProbe.exe"
$env:APPDATA = "$root\profile\AppData\Roaming"

function Stop-Tas { Get-Process | Where-Object { $_.ProcessName -match '^(TBD|TSD|TAS3D|Tas3D)' } | Stop-Process -Force -ErrorAction SilentlyContinue }

function Invoke-Step([string]$id, [string]$label, [string[]]$argList, [int]$minutes) {
  Write-Output ("{0:HH:mm:ss} START {1} {2}" -f (Get-Date), $id, $label)
  $log = "$root\logs\$id-$label.log"
  $p = Start-Process -FilePath $probe -ArgumentList $argList -NoNewWindow -PassThru -RedirectStandardOutput $log -RedirectStandardError "$log.err"
  $null = $p.Handle
  if (-not $p.WaitForExit($minutes * 60000)) {
    $p.Kill(); Stop-Tas
    "TIMEOUT after $minutes min (exit 124)" | Out-File -Append -Encoding utf8 $log
    throw "TIMEOUT $id $label after $minutes min"
  }
  Get-Content $log | Select-Object -Last 2 | ForEach-Object { "   $_" }
  if ($p.ExitCode -ne 0) { throw "FAILED $id $label exit $($p.ExitCode)" }
}

New-Item -ItemType Directory -Force "$root\logs", "$root\runs" | Out-Null
foreach ($id in $Models) {
  try {
    $m = "$root\models"; $r = "$root\runs\$id"
    New-Item -ItemType Directory -Force $r | Out-Null
    Invoke-Step $id 'prepare' @('prepare', "`"$work\original-model.json`"", "`"$m\$id-staged.json`"", "`"$m\$id-assignment.csv`"", "`"$m\$id-matched.json`"", "`"$m\$id-prepare`"") 10
    Invoke-Step $id 'rotate' @('rotate-z', "`"$m\$id-matched.json`"", "`"$m\$id-rot20.json`"", '20') 10
    Invoke-Step $id 'inventory' @('inventory', "`"$m\$id-rot20.json`"", "`"$m\$id-rot20`"") 10
    Invoke-Step $id 'run' @('run', "`"$m\$id-rot20.json`"", "`"$r`"", 'occt') 25
    $tsd = Get-Item "$r\occt.tsd" -ErrorAction SilentlyContinue
    if ($null -eq $tsd -or $tsd.Length -le 1024) { throw "STUB or missing TSD for $id ($($tsd.Length) bytes): not opened" }
    Invoke-Step $id 'results' @('results', "`"$r\occt.tsd`"", "`"$r\$id`"") 10
    Copy-Item "$r\occt.tbd" "$r\surfaces-copy.tbd" -Force
    Invoke-Step $id 'surfaces' @('tbd-surfaces', "`"$r\surfaces-copy.tbd`"", 'SZ') 10
    Copy-Item "$root\logs\$id-surfaces.log" "$r\$id-surfaces.txt" -Force
    Write-Output ("{0:HH:mm:ss} DONE {1}" -f (Get-Date), $id)
  } catch {
    Write-Output ("{0:HH:mm:ss} STOPPED {1}: {2}" -f (Get-Date), $id, $_.Exception.Message)
    Stop-Tas
  }
}
Write-Output ("{0:HH:mm:ss} ALL DONE" -f (Get-Date))
