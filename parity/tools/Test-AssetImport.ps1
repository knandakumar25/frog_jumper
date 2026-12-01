<#
.SYNOPSIS
  Phase 4 gate, file level: checks the Unity copy of the Godot assets without opening Unity.

.DESCRIPTION
  Read-only. Verifies that
    1. every Godot asset the copy script takes exists under Resources/assets, byte for byte, and that
       nothing else (apart from generated .asset files and .meta files) is there;
    2. Unity has written a .meta file for every copied file (so the Editor has imported it);
    3. every PNG that docs/art_regeneration.json lists, and that exists on disk, has the listed pixel size;
    4. every file in spritecook-assets.json has its recorded sha12 (SHA-256 prefix), except the .ico,
       which belongs to Phase 15;
    5. Resources/AssetIndex.txt lists every copied file plus the eight converted SpriteFrames (.tres) paths;
    6. parity/reference/audio_lengths_godot.json has a length for every audio file.
  The Unity-side checks (import settings, loadable types, sprite slices, audio lengths) are the EditMode
  tests in Tests/EditMode/Assets.

.PARAMETER GodotRoot
  The Godot reference checkout. Defaults to the sibling frog_jumper folder.

.EXAMPLE
  pwsh parity/tools/Test-AssetImport.ps1

.OUTPUTS
  One line per check and a final summary. Exit code 0 when every check passes, 1 otherwise.
#>
[CmdletBinding()]
param([string]$GodotRoot = (Join-Path $PSScriptRoot '..\..\..\frog_jumper'))

$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$godot = (Resolve-Path $GodotRoot).Path
$srcRoot = Join-Path $godot 'assets'
$resources = Join-Path $repo 'AxiomForce\Assets\AxiomForce\Resources'
$dstRoot = Join-Path $resources 'assets'

# Same rules as Copy-GodotAssets.ps1.
$include = '.png', '.mp3', '.ogg', '.wav', '.ttf', '.otf', '.json', '.csv', '.txt', '.md'
$skipNames = 'translate_progress.log', 'translate_all.js'
$source = Get-ChildItem $srcRoot -Recurse -File | Where-Object { $include -contains $_.Extension.ToLowerInvariant() -and $skipNames -notcontains $_.Name }
$rel = @{}; foreach ($f in $source) { $rel[$f.FullName.Substring($srcRoot.Length + 1).Replace('\', '/')] = $f.FullName }

$problems = 0
function Check([string]$name, [bool]$ok, [string]$detail = '') {
    if ($ok) { Write-Host "PASS  $name" } else { Write-Host "FAIL  $name  $detail"; $script:problems++ }
}

# 1. Byte-identical copy, nothing extra.
$differ = @($rel.Keys | Where-Object { $p = Join-Path $dstRoot $_; -not (Test-Path $p) -or (Get-FileHash $p -Algorithm SHA256).Hash -ne (Get-FileHash $rel[$_] -Algorithm SHA256).Hash })
Check "copy is identical ($($rel.Count) files)" ($differ.Count -eq 0) "missing or different: $($differ[0..4] -join ', ')"
$extra = @(Get-ChildItem $dstRoot -Recurse -File | Where-Object { $_.Extension -notin '.meta', '.asset' } |
    ForEach-Object { $_.FullName.Substring($dstRoot.Length + 1).Replace('\', '/') } | Where-Object { -not $rel.ContainsKey($_) })
Check 'no extra files in Unity' ($extra.Count -eq 0) "extra: $($extra[0..4] -join ', ')"

# 2. A .meta for every copied file.
$noMeta = @($rel.Keys | Where-Object { -not (Test-Path ((Join-Path $dstRoot $_) + '.meta')) })
Check 'every file has a .meta (imported by Unity)' ($noMeta.Count -eq 0) "no meta: $($noMeta[0..4] -join ', ')"

# 3. Image sizes against the art manifest.
function PngSize([string]$file) {
    $b = New-Object byte[] 24
    $s = [IO.File]::OpenRead($file); try { [void]$s.Read($b, 0, 24) } finally { $s.Dispose() }
    # IHDR holds width and height as big-endian 32-bit integers at bytes 16-19 and 20-23.
    $width = ([int]$b[16] -shl 24) + ([int]$b[17] -shl 16) + ([int]$b[18] -shl 8) + [int]$b[19]
    $height = ([int]$b[20] -shl 24) + ([int]$b[21] -shl 16) + ([int]$b[22] -shl 8) + [int]$b[23]
    return , @($width, $height)
}
$art = Get-Content (Join-Path $repo 'docs\art_regeneration.json') -Raw | ConvertFrom-Json
$entries = @($art.groups | ForEach-Object { $_.images } | Where-Object { $_.path -like 'assets/*.png' -and (Test-Path (Join-Path $godot $_.path)) })
$badSize = @($entries | Where-Object { $copy = Join-Path $dstRoot $_.path.Substring(7); -not (Test-Path $copy) -or ((PngSize $copy)[0] -ne $_.width) -or ((PngSize $copy)[1] -ne $_.height) })
Check "PNG sizes match art_regeneration.json ($($entries.Count) images)" ($entries.Count -eq 323 -and $badSize.Count -eq 0) "count=$($entries.Count) mismatches: $(($badSize | Select-Object -First 3 | ForEach-Object path) -join ', ')"

# 4. SpriteCook sha12.
$sc = Get-Content (Join-Path $repo 'spritecook-assets.json') -Raw | ConvertFrom-Json
$badHash = @($sc.files | Where-Object { $_.path -notlike '*.ico' } | Where-Object { $p = Join-Path $dstRoot $_.path.Substring(7); -not (Test-Path $p) -or (Get-FileHash $p -Algorithm SHA256).Hash.ToLower().Substring(0, 12) -ne $_.sha12 })
Check "spritecook-assets.json sha12 matches ($($sc.files.Count) files, .ico excluded)" ($sc.files.Count -eq 324 -and $badHash.Count -eq 0) "mismatches: $(($badHash | Select-Object -First 3 | ForEach-Object path) -join ', ')"

# 5. Path index.
$expectedIndex = @($rel.Keys | ForEach-Object { "res://assets/$_" }) + @(Get-ChildItem (Join-Path $srcRoot 'characters\rendered') -Filter *.tres | ForEach-Object { "res://assets/characters/rendered/$($_.Name)" })
$expectedIndex = [string[]]($expectedIndex | Sort-Object { $_ } -CaseSensitive)
$actualIndex = [string[]]((Get-Content (Join-Path $resources 'AssetIndex.txt') -Encoding UTF8) | Where-Object { $_ })
$actualIndex = [string[]]($actualIndex | Sort-Object { $_ } -CaseSensitive)
Check "AssetIndex.txt lists every asset ($($expectedIndex.Count) paths)" (($expectedIndex -join "`n") -ceq ($actualIndex -join "`n")) "expected $($expectedIndex.Count), found $($actualIndex.Count)"

# 6. Audio reference lengths.
$audio = @($rel.Keys | Where-Object { $_ -match '\.(mp3|ogg|wav)$' })
$lens = Get-Content (Join-Path $repo 'parity\reference\audio_lengths_godot.json') -Raw | ConvertFrom-Json
$noLen = @($audio | Where-Object { $null -eq $lens.PSObject.Properties["assets/$_"] -or $lens."assets/$_" -le 0 })
Check "Godot audio lengths recorded ($($audio.Count) files)" ($audio.Count -eq 311 -and $noLen.Count -eq 0) "missing: $($noLen[0..4] -join ', ')"

Write-Host ("problems: {0}" -f $problems)
exit ([int]($problems -gt 0))
