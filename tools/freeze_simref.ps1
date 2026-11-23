$src = "Assets/Scripts/Sim"; $dst = "Assets/Scripts/SimRef"
if (Test-Path $dst) { Write-Error "SimRef уже существует: эталон заморожен, повторный запуск запрещён"; exit 1 }
New-Item -ItemType Directory -Force $dst | Out-Null
$enc = New-Object System.Text.UTF8Encoding($false)
Get-ChildItem $src -Filter *.cs | Where-Object { $_.Name -notlike "SelfTest*" -and $_.Name -ne "GenomeDescriber.cs" } | ForEach-Object {
    $t = [IO.File]::ReadAllText($_.FullName)
    $t = $t -replace 'namespace DigitalTrees\.Sim\b', 'namespace DigitalTrees.SimRef'
    $t = "// ЗАМОРОЖЕНО (этап 1): эталон управляемой реализации. Не править. Удаляется на этапе 6.`r`n" + $t
    [IO.File]::WriteAllText((Join-Path $dst $_.Name), $t, $enc)
}
Write-Host "Скопировано:" (Get-ChildItem $dst -Filter *.cs).Count