$ErrorActionPreference = 'Stop'

$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
$source = Join-Path $PSScriptRoot 'src'
$output = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$shared = @('ScreenConfiguration.cs', 'ScreenAppearance.cs', 'CodexUsageClient.cs', 'CodexAccounts.cs')
$targets = [ordered]@{
    'ScreenCover.exe' = $shared + @('ScreenCover.cs', 'CoverSession.cs', 'CoverForm.cs', 'CodexUsagePanel.cs')
    'change.exe' = $shared + @('Change.cs')
    'ScreenCoverHotkey.exe' = @('ScreenCoverHotkey.cs')
}

foreach ($target in $targets.GetEnumerator()) {
    $executable = Join-Path $output $target.Key
    $files = @($target.Value | ForEach-Object { Join-Path $source $_ })
    & $compiler /nologo /target:winexe /optimize+ /codepage:65001 /warnaserror+ `
        /reference:System.Windows.Forms.dll /reference:System.Drawing.dll /reference:System.Runtime.Serialization.dll `
        "/win32manifest:$source\ScreenCover.manifest" "/out:$executable" @files
    if ($LASTEXITCODE -ne 0) {
        throw "$($target.Key) build failed with exit code $LASTEXITCODE."
    }

    Write-Output $executable
}
