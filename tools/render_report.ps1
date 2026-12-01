param([Parameter(Mandatory=$true)][string]$InputPath, [Parameter(Mandatory=$true)][string]$OutputDirectory)
$ErrorActionPreference = 'Stop'
$resolvedInput = (Resolve-Path -LiteralPath $InputPath).Path
$resolvedOutput = [System.IO.Path]::GetFullPath($OutputDirectory)
New-Item -ItemType Directory -Force -Path $resolvedOutput | Out-Null
$word = New-Object -ComObject Word.Application
try {
    $word.Visible = $false
    $word.DisplayAlerts = 0
    $document = $word.Documents.Open($resolvedInput, $false, $true)
    $pdf = Join-Path $resolvedOutput ([System.IO.Path]::GetFileNameWithoutExtension($resolvedInput) + '.pdf')
    $document.ExportAsFixedFormat($pdf, 17)
    $document.Close($false)
    Write-Output $pdf
} finally { $word.Quit() }
