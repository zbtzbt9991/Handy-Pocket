param(
    [switch]$Check,
    [string]$Output
)

$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
    $fx = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
    $flags = @(
        '/nologo', '/platform:x64', '/codepage:65001', '/optimize+',
        '/win32icon:assets\pocket.ico',
        '/resource:assets\logo.png,logo.png',
        '/resource:assets\hero.png,hero.png',
        '/r:System.dll', '/r:System.Core.dll', '/r:System.Windows.Forms.dll',
        '/r:System.Drawing.dll', '/r:System.Runtime.dll', '/r:System.Xaml.dll',
        '/r:System.Web.Extensions.dll'
    )
    foreach ($lib in 'WindowsBase', 'PresentationFramework', 'PresentationCore') {
        $flags += "/r:$fx\WPF\$lib.dll"
    }
    foreach ($lib in 'Foundation', 'Globalization', 'Media', 'Graphics', 'Storage') {
        $flags += "/r:$env:WINDIR\System32\WinMetadata\Windows.$lib.winmd"
    }

    $sources = @(
        'src\Ui.cs', 'src\PocketMenus.cs', 'src\RemovalDialog.cs',
        'src\Pocket.cs', 'src\View.cs', 'src\Mini.cs', 'src\Actions.cs',
        'src\Shelf.cs', 'src\Snip.cs', 'src\LocalOcr.cs', 'src\FloatNote.cs'
    )
    if ($Check) {
        $flags += '/target:exe', '/define:QA,OVERLAY_TEST'
        $sources += 'tests\Verify.cs', 'tests\SnipPixels.cs', 'tests\SnipWindows.cs'
        if (!$Output) { $Output = 'check.exe' }
    } else {
        $flags += '/target:winexe'
        if (!$Output) { $Output = 'Pocket.exe' }
    }

    & "$fx\csc.exe" @flags "/out:$Output" @sources
    if ($LASTEXITCODE -ne 0) { throw 'Compilation failed' }
    Get-Item -LiteralPath $Output | Select-Object Name, Length
} finally {
    Pop-Location
}
