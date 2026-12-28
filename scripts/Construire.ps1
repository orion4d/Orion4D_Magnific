# Rebuild the desktop app and copy tracked source files into the local distribution.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$target = Join-Path $root 'dist\Orion4D_Portable'
if (!(Test-Path -LiteralPath (Join-Path $target 'python\python.exe'))) {
    throw 'Lancer Installer_Python.bat avant la compilation.'
}
if (!(Get-Command dotnet.exe -ErrorAction SilentlyContinue)) { throw 'SDK .NET 9 x64 requis.' }
$project = Join-Path $root 'src\Orion.csproj'
& dotnet.exe publish $project -c Release --no-self-contained -p:DebugType=None -o $target
if ($LASTEXITCODE -ne 0) { throw 'Compilation impossible. Fermer Orion et verifier le SDK .NET 9.' }
foreach ($name in 'Core','Engine','tests') {
    $from = Join-Path $root $name
    $to = Join-Path $target $name
    & robocopy.exe $from $to /E /R:2 /W:1 /XD __pycache__ /XF *.pyc /NFL /NDL /NJH /NJS
    if ($LASTEXITCODE -ge 8) { throw "Copie impossible : $name" }
}
Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination (Join-Path $target 'src')
Write-Host "Compilation terminee dans $target"
exit 0
