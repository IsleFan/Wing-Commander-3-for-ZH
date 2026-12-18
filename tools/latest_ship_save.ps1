# Keep the default slot-only output for callers that just need the index.
param([switch]$WithDisc)
$ErrorActionPreference = 'Stop'
$game = Join-Path $PSScriptRoot '..\build\p3\Kilrathi_Saga'
function Get-ChunkLength([byte[]]$data, [int]$offset) {
    [Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($data, $offset + 4))
}

$saves = Get-ChildItem -LiteralPath $game -File -Filter '*.WSG' |
    Where-Object { $_.Name -match '^000000[0-9]{2}\.WSG$' } |
    Sort-Object LastWriteTimeUtc, Name -Descending

foreach ($save in $saves) {
    # Skip empty, truncated and unrelated files. Check the FORM length and
    # player chunk without modifying any saved data or assuming a callsign.
    if ($save.Length -lt 28 -or $save.Length -gt 1MB) { continue }
    $bytes = [IO.File]::ReadAllBytes($save.FullName)
    $ascii = [Text.Encoding]::ASCII
    if ($bytes.Length -ne $save.Length -or $ascii.GetString($bytes, 0, 4) -ne 'FORM' -or
        (Get-ChunkLength $bytes 0) -ne $bytes.Length - 8 -or
        $ascii.GetString($bytes, 8, 8) -ne 'SAVEINFO' -or (Get-ChunkLength $bytes 12) -ne 8 -or
        [BitConverter]::ToUInt32($bytes, 20) -ne 6) { continue }
    $disc = [BitConverter]::ToUInt32($bytes, 24)
    if ($disc -lt 1 -or $disc -gt 4) { continue }
    $offset = 12
    $player = $false
    while ($offset + 8 -le $bytes.Length) {
        $length = Get-ChunkLength $bytes $offset
        if ($length -lt 0 -or $length -gt $bytes.Length - $offset - 8) { break }
        if ($ascii.GetString($bytes, $offset, 4) -eq 'PLYR' -and $length -eq 23) { $player = $true }
        $offset += 8 + $length + ($length % 2)
    }
    if ($player -and $offset -eq $bytes.Length) {
        if ($WithDisc) { '{0}:{1}' -f $disc, [int]$save.BaseName }
        else { [int]$save.BaseName }
        return
    }
}
