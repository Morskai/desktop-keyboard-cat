$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
Push-Location -LiteralPath $PSScriptRoot
try {
    $output = '桌面键盘猫.exe'
    $coats = 'ragdoll','white','calico','siamese','sphynx' | ForEach-Object {
        "/resource:assets/coats/$_.svg,Coats.$_.svg"
    }
    & $compiler /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32manifest:app.manifest /win32icon:cat.ico "/out:$output" @coats /reference:System.Xml.dll /reference:System.Drawing.dll /reference:System.Windows.Forms.dll AssemblyInfo.cs CatCoat.cs CoatDrawing.cs BreedFigure.cs Program.cs PetWindow.cs LayerSurface.cs PetInput.cs PetMotion.cs PetArt.cs
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed.' }
    Get-Item -LiteralPath $output | Select-Object FullName, Length
}
finally {
    Pop-Location
}
