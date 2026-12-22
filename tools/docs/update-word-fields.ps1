<#
.SYNOPSIS
  Updates the contents (TOC) and all fields of the generated Word documents in Microsoft Word, saves them with cached
  page numbers, removes the "update fields on open" prompt, and exports each document to PDF.

.DESCRIPTION
  Run after tools/docs/build_word.py, in an interactive Windows session with Microsoft Word installed:
      powershell -ExecutionPolicy Bypass -File tools/docs/update-word-fields.ps1
  Word is shown (-Visible) because some tenants require an interactive session to save (for example a sensitivity
  label prompt). On 2026-12-21 Word refused to save from a hidden automation session on the build machine
  (existing documents opened read-only; SaveAs failed with "Command failed"), so this step is run by a person.

  For each docs/word/*.docx the script:
    1. opens the file in Word, updates every table of contents and every field, saves and closes it;
    2. removes <w:updateFields> from word/settings.xml, so readers are not asked to update fields;
    3. checks that the saved file contains cached PAGEREF results (contents page numbers);
    4. exports a PDF to artifacts/word-pdf/ and reports the page count.
  Exit code 0 when every document passes, 1 otherwise. The Markdown files remain the source.
#>
[CmdletBinding()]
param(
    [string]$WordDirectory,
    [string]$PdfDirectory,
    [switch]$Hidden
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
if (-not $WordDirectory) { $WordDirectory = Join-Path $root 'docs\word' }
if (-not $PdfDirectory) { $PdfDirectory = Join-Path $root 'artifacts\word-pdf' }
New-Item -ItemType Directory -Force -Path $PdfDirectory | Out-Null
Add-Type -AssemblyName System.IO.Compression, System.IO.Compression.FileSystem

function Remove-UpdateFields([string]$path) {
    $zip = [IO.Compression.ZipFile]::Open($path, [IO.Compression.ZipArchiveMode]::Update)
    try {
        $entry = $zip.GetEntry('word/settings.xml')
        $reader = New-Object IO.StreamReader($entry.Open())
        $xml = $reader.ReadToEnd(); $reader.Close()
        $clean = [regex]::Replace($xml, '<w:updateFields\b[^>]*/>', '')
        if ($clean -ne $xml) {
            $entry.Delete()
            $new = $zip.CreateEntry('word/settings.xml')
            $writer = New-Object IO.StreamWriter($new.Open(), (New-Object Text.UTF8Encoding($false)))
            $writer.Write($clean); $writer.Close()
        }
    }
    finally { $zip.Dispose() }
}

function Get-PartText([string]$path, [string]$part) {
    $zip = [IO.Compression.ZipFile]::OpenRead($path)
    try { $r = New-Object IO.StreamReader($zip.GetEntry($part).Open()); try { $r.ReadToEnd() } finally { $r.Close() } }
    finally { $zip.Dispose() }
}

$word = New-Object -ComObject Word.Application
$word.Visible = -not $Hidden
$word.DisplayAlerts = 0
$results = @()
try {
    foreach ($file in Get-ChildItem $WordDirectory -Filter *.docx | Where-Object { $_.Name -notlike '~$*' }) {
        $r = [ordered]@{ File = $file.Name; Saved = $false; PageRefs = 0; UpdatePrompt = $true; Pages = 0; Pdf = ''; Result = 'FAIL' }
        try {
            $doc = $word.Documents.Open($file.FullName, $false, $false, $false)
            if ($doc.ReadOnly) { throw 'Word opened the document read-only; close other copies and remove ~$ lock files.' }
            foreach ($toc in $doc.TablesOfContents) { $toc.Update() }
            [void]$doc.Fields.Update()
            foreach ($toc in $doc.TablesOfContents) { $toc.Update() }   # again, after page numbers settle
            $r.Pages = $doc.ComputeStatistics(2)
            $doc.Save()
            $pdf = Join-Path $PdfDirectory ([IO.Path]::ChangeExtension($file.Name, '.pdf'))
            $doc.ExportAsFixedFormat($pdf, 17)
            $doc.Close([ref]0)
            $r.Saved = $true
            $r.Pdf = $pdf
            Remove-UpdateFields $file.FullName
            $docXml = Get-PartText $file.FullName 'word/document.xml'
            $r.PageRefs = ([regex]::Matches($docXml, 'PAGEREF')).Count
            $r.UpdatePrompt = (Get-PartText $file.FullName 'word/settings.xml') -match '<w:updateFields'
            if ($r.PageRefs -gt 0 -and -not $r.UpdatePrompt) { $r.Result = 'PASS' }
        }
        catch { $r.Result = "FAIL: $($_.Exception.Message)" }
        $results += [pscustomobject]$r
    }
}
finally {
    $word.Quit([ref]0)
    [void][Runtime.InteropServices.Marshal]::ReleaseComObject($word)
}

$results | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
if (@($results | Where-Object { $_.Result -ne 'PASS' }).Count -gt 0 -or $results.Count -eq 0) { exit 1 }
exit 0
