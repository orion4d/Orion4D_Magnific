# Windows PowerShell 5.1 or later. Local runtime only.
[CmdletBinding()]
param([string]$ArchiveDirectory, [switch]$Offline)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$assets = Get-Content -LiteralPath (Join-Path $PSScriptRoot 'assets.json') -Raw | ConvertFrom-Json
$target = Join-Path $root 'dist\Orion4D_Portable'
if (!$ArchiveDirectory) { $ArchiveDirectory = Join-Path $root 'archives' }
function Test-OrionAsset {
    param($Path,$Item)
    if (!(Test-Path -LiteralPath $Path -PathType Leaf)) { return $false }
    if ((Get-Item -LiteralPath $Path).Length -ne $Item.size) { return $false }
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash -eq $Item.sha256
}
# Update only Orion application files, keeping models, runtime, preferences and renders.
function Update-OrionApp {
    param([string]$Dir)
    if (Test-Path -LiteralPath (Join-Path $Dir 'Orion4D_Upscaler_Pro.exe')) { return }
    if (!(Test-Path -LiteralPath (Join-Path $Dir 'Orion4D_Magnific.exe'))) { return }
    Write-Host "Mise a jour de l'interface et du moteur Orion4D Upscaler Pro..."
    foreach ($name in 'Engine','tests') {
        & robocopy.exe (Join-Path $root $name) (Join-Path $Dir $name) /E /IS /IT /XJ /R:2 /W:1 /XD __pycache__ /XF *.pyc /NFL /NDL /NJH /NJS
        if ($LASTEXITCODE -ge 8) { throw "Copie impossible : $name" }
    }
    Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination (Join-Path $Dir 'src')
    foreach ($name in 'DEMARRAGE.md','LIRE-MOI.txt') { Copy-Item -LiteralPath (Join-Path $root $name) -Destination $Dir }
    Get-ChildItem (Join-Path $root 'desktop') -Filter 'Orion4D_Upscaler_Pro.*' -File | Sort-Object { $_.Extension -eq '.exe' } | Copy-Item -Destination $Dir
}
function Test-OrionInstall {
    param($Dir)
    $python = Join-Path $Dir 'python\python.exe'
    $app = Join-Path $Dir 'Orion4D_Upscaler_Pro.exe'
    if (!(Test-Path -LiteralPath $python) -or !(Test-Path -LiteralPath $app)) { throw "Installation incomplete dans $Dir" }
    & $python -s -X utf8 -B -c "import sys, pathlib, torch, torchvision, sam2, cv2; assert sys.version_info[:2]==(3,13); assert pathlib.Path(torch.__file__).resolve().is_relative_to(pathlib.Path(sys.executable).parent.resolve()); print('Python',sys.version.split()[0], 'PyTorch',torch.__version__); print(torch.cuda.get_device_name(0) if torch.cuda.is_available() else 'CUDA indisponible - verifier le pilote NVIDIA')"
    if ($LASTEXITCODE -ne 0) { throw 'Echec du test Python / PyTorch.' }
    $p = Start-Process -FilePath $app -ArgumentList '--diagnostic' -WindowStyle Hidden -PassThru -Wait -WorkingDirectory $Dir
    if ($p.ExitCode -ne 0) { throw 'Echec du diagnostic .NET.' }
}
if (![Environment]::Is64BitOperatingSystem) { throw 'Windows x64 requis.' }
if (Test-Path -LiteralPath $target) {
    Write-Host "Installation existante conservee. Verification..."
    Update-OrionApp $target
    Test-OrionInstall $target
    Write-Host "Orion est pret dans $target"
    exit 0
}
if ($target.Length -gt 100) { throw 'Choisir un chemin plus court, par exemple D:\Orion.' }
$tar = Get-Command tar.exe -CommandType Application
$drive = [IO.Path]::GetPathRoot($root)
if ($drive -match '^[a-zA-Z]:\\$' -and ([IO.DriveInfo]::new($drive)).AvailableFreeSpace -lt 5200000000) { throw 'Espace insuffisant. Prevoir environ 9 Go avec les archives.' }
[IO.Directory]::CreateDirectory($ArchiveDirectory) | Out-Null
$direct = Join-Path $ArchiveDirectory 'direct'
$legacy = @($assets | Where-Object {Test-Path -LiteralPath (Join-Path $ArchiveDirectory $_.name)}).Count -eq 2
if ($legacy) {
    foreach ($item in $assets) {
        if (!(Test-OrionAsset (Join-Path $ArchiveDirectory $item.name) $item)) { throw "Archive incorrecte : $($item.name)" }
    }
} else {
    [IO.Directory]::CreateDirectory($direct) | Out-Null
    $zip = Join-Path $direct 'python.zip'
    $candidate = $zip
    if (!(Test-Path -LiteralPath $zip)) {
        if ($Offline) { throw "Python absent du cache : $zip" }
        Write-Host "Telechargement de Python 3.13.11 x64..."
        $candidate = "$zip.part"
        & curl.exe -q -fsSL --proto '=https' --proto-redir '=https' --retry 3 --connect-timeout 30 -o $candidate 'https://www.python.org/ftp/python/3.13.11/python-3.13.11-embed-amd64.zip'
        if ($LASTEXITCODE) { throw 'Echec du telechargement de Python.' }
    }
    if ((Get-FileHash -LiteralPath $candidate -Algorithm SHA256).Hash -ne '1EC066FB61BA5E8C73E29E048CD07C26850F74585E3A116005135B31B8004890') { throw "Python invalide : $candidate" }
    if ($candidate -ne $zip) { [IO.File]::Move($candidate,$zip) }
}
$stage = Join-Path $root ('dist\setup-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
[IO.Directory]::CreateDirectory($stage) | Out-Null
$ready = Join-Path $stage 'Orion4D_Portable'
if ($legacy) {
    foreach ($item in $assets) {
        & $tar.Source -xf (Join-Path $ArchiveDirectory $item.name) -C $stage
        if ($LASTEXITCODE) { throw "Echec de l'extraction dans $stage" }
    }
} else {
    $py = Join-Path $ready 'python'
    foreach ($name in 'python','Data','models','output_orion','Core\input','src') {
        [IO.Directory]::CreateDirectory((Join-Path $ready $name)) | Out-Null
    }
    & $tar.Source -xf $zip -C $py
    if ($LASTEXITCODE) { throw "Python non extrait dans $py" }
    Set-Content -LiteralPath (Join-Path $py 'python313._pth') -Encoding ascii -Value @('python313.zip','.','Lib','Lib/site-packages','Lib/site-packages/win32','Lib/site-packages/win32/lib')
    Get-ChildItem (Join-Path $root 'desktop') -File | Copy-Item -Destination $ready
    Get-ChildItem (Join-Path $root 'desktop') -Filter '*140*.dll' | Copy-Item -Destination $py
    Write-Host 'Installation locale. Le premier demarrage peut prendre plusieurs minutes.'
    $flags = @('--install')
    if ($Offline) { $flags += '--offline' }
    & (Join-Path $py 'python.exe') -s -X utf8 -B (Join-Path $PSScriptRoot 'dependencies.py') $direct @flags
    if ($LASTEXITCODE) { throw "Echec des dependances. Cache conserve. Dossier temporaire : $stage" }
    foreach ($component in 'dotnet.exe','shared/Microsoft.NETCore.App/9.0.23/coreclr.dll','shared/Microsoft.WindowsDesktop.App/9.0.23/PresentationFramework.dll') {
        if (!(Test-Path -LiteralPath (Join-Path $ready "dotnet/$component"))) { throw "Runtime incomplet : $component" }
    }
    foreach ($name in 'Core','Engine','tests') {
        & robocopy.exe (Join-Path $root $name) (Join-Path $ready $name) /E /XJ /R:2 /W:1 /XD __pycache__ /XF *.pyc /NFL /NDL /NJH /NJS
        if ($LASTEXITCODE -ge 8) { throw "Copie impossible : $name" }
    }
    Get-ChildItem (Join-Path $root 'src') -File | Copy-Item -Destination (Join-Path $ready 'src')
    Copy-Item -LiteralPath (Join-Path $root 'Data/settings.txt.example') -Destination (Join-Path $ready 'Data/settings.txt')
    foreach ($name in 'DEMARRAGE.md','LIRE-MOI.txt') { Copy-Item -LiteralPath (Join-Path $root $name) -Destination $ready }
}
Write-Host 'Verification de Python, PyTorch et .NET. Le premier chargement peut prendre plusieurs minutes.'
Update-OrionApp $ready
Test-OrionInstall $ready
[IO.Directory]::Move($ready,$target)
[IO.Directory]::Delete($stage,$false)
Write-Host "Installation terminee : $target"
