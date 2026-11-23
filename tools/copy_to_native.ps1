$src = "Assets/Scripts/Sim"; $dst = "Assets/Scripts/SimNative"
New-Item -ItemType Directory -Force $dst | Out-Null
$enc = New-Object System.Text.UTF8Encoding($false)
foreach ($f in @("SimParams.cs", "Terrain.cs")) {
    $t = [IO.File]::ReadAllText((Join-Path $src $f))
    $t = $t -replace 'namespace DigitalTrees\.Sim\b', 'namespace DigitalTrees.SimNative'
    [IO.File]::WriteAllText((Join-Path $dst $f), $t, $enc)
}