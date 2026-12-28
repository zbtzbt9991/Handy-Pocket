param([switch]$Check,[string]$Output)
$ErrorActionPreference="Stop"
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $f=@('/nologo','/platform:x64','/codepage:65001','/optimize+','/win32icon:pocket.ico','/resource:logo.png,logo.png','/resource:hero.png,hero.png','/r:System.dll','/r:System.Core.dll','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Runtime.dll','/r:System.Xaml.dll','/r:System.Web.Extensions.dll')
    foreach($lib in 'WindowsBase','PresentationFramework','PresentationCore'){$f+="/r:$fx\WPF\$lib.dll"}
    foreach($lib in 'Foundation','Globalization','Media','Graphics','Storage'){$f+="/r:$env:WINDIR\System32\WinMetadata\Windows.$lib.winmd"}
    $tests=@()
    if($Check){$f+=@('/target:exe','/define:QA,OVERLAY_TEST');$tests=@('tests\SnipPixels.cs','tests\SnipWindows.cs');if(!$Output){$Output='check.exe'}}
    else {$f+='/target:winexe';if(!$Output){$Output='Pocket.exe'}}
    & "$fx\csc.exe" @f "/out:$Output" Ui.cs PocketMenus.cs RemovalDialog.cs Pocket.cs View.cs Mini.cs Actions.cs Shelf.cs Snip.cs LocalOcr.cs FloatNote.cs Verify.cs @tests
    if($LASTEXITCODE -ne 0){throw "Compilation failed"}
    Get-Item -LiteralPath $Output | Select-Object Name,Length
} finally {Pop-Location}
