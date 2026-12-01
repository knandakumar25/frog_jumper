<#
.SYNOPSIS
  Phase 3 gate: checks that every engine-free source in AxiomForce.Core matches the Godot original
  except for the changes recorded in docs/PHASE3_PORT_NOTES.md.
.DESCRIPTION
  Reads the list of 44 Phase 3 source paths from the appendix of docs/UNITY_CONVERSION_PLAN.md, hashes
  each Unity copy against its Godot original, and fails when a file differs that is not on the
  allow-list below. Also fails when a listed file is missing from Core. Read-only: writes nothing.
.PARAMETER GodotRoot
  The Godot reference checkout. Defaults to the sibling frog_jumper folder.
.EXAMPLE
  pwsh parity/tools/Test-CoreSourceDiff.ps1
#>
param([string]$GodotRoot = (Join-Path $PSScriptRoot '..\..\..\frog_jumper'))

$repo = Resolve-Path (Join-Path $PSScriptRoot '..\..')
$core = Join-Path $repo 'AxiomForce\Assets\AxiomForce\Scripts\Core'
$godotScripts = Join-Path (Resolve-Path $GodotRoot) 'scripts'

# Recorded source changes (see docs/PHASE3_PORT_NOTES.md, "Source changes"). Anything else must be identical.
$recorded = @('managers/SaveStore.cs', 'world/WorldDefinition.cs', 'world/WorldQuestRules.cs')

# The 44 files: every "3:" entry of the plan's appendix script table.
$rows = Get-Content (Join-Path $repo 'docs\UNITY_CONVERSION_PLAN.md') -Encoding UTF8 | Where-Object { $_ -match '^\|\s*[a-z_/]+ \(\d+\)' }
$files = foreach ($l in $rows) {
    $c = $l.Split('|'); $folder = ($c[1].Trim() -split ' \(')[0]
    $m = [regex]::Match($c[2].Trim(), '(?:^|\s)3:\s*(.*?)(?=\.\s+\d+(?: \(\d+\))?:|\.?\s*$)')
    if (-not $m.Success) { continue }
    foreach ($n in (($m.Groups[1].Value -replace '\s*\(data\).*$', '') -replace ';.*$', '').Split(',')) {
        $n = $n.Trim().TrimEnd('.'); if ($n) { "$folder/$n.cs" }
    }
}

$bad = 0; $same = 0; $recordedSeen = 0
foreach ($f in $files) {
    $copy = Join-Path $core $f
    if (-not (Test-Path $copy)) { "MISSING in Core: $f"; $bad++; continue }
    if ((Get-FileHash $copy).Hash -eq (Get-FileHash (Join-Path $godotScripts $f)).Hash) { $same++; continue }
    if ($recorded -contains $f) { $recordedSeen++ } else { "UNRECORDED DIFFERENCE: $f"; $bad++ }
}
"files: $($files.Count); identical: $same; recorded changes: $recordedSeen; problems: $bad"
if ($files.Count -ne 44) { "Expected 44 Phase 3 files, found $($files.Count)"; $bad++ }
exit ([int]($bad -gt 0))
