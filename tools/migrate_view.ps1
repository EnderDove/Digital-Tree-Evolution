$enc = New-Object System.Text.UTF8Encoding($false)
$t = [IO.File]::ReadAllText("Assets/Scripts/Sim/GenomeDescriber.cs")
$t = $t -replace 'namespace DigitalTrees\.Sim\b', 'namespace DigitalTrees.SimNative'
$t = $t -replace 'Conditions\.KindOf', 'CondTables.KindOf' -replace 'Conditions\.OpOf', 'CondTables.OpOf'
[IO.File]::WriteAllText("Assets/Scripts/SimNative/GenomeDescriber.cs", $t, $enc)
$n = 0
Get-ChildItem "Assets/Scripts/UnityLayer" -Recurse -Filter *.cs | ForEach-Object {
    $s = [IO.File]::ReadAllText($_.FullName)
    if ($s -match 'using DigitalTrees\.Sim;') {
        [IO.File]::WriteAllText($_.FullName, ($s -replace 'using DigitalTrees\.Sim;', 'using DigitalTrees.SimNative;'), $enc); $n++
    }
}
Write-Host "using at $n files replaced"