<#
.SYNOPSIS
    CoreTrack migration 08 (policies), file step: copies the old policy .docx files into the new file store
    and writes a .sql file that records their stored names in pol.Documents.StoredFileName.

.DESCRIPTION
    Plan 06 ruling R17 / R7. Run AFTER 08_Policy_Migration.sql (the documents must exist, with StoredFileName NULL).

    For each document it takes   <OldRoot>\ops_portal\policies\<DocumentId>\<FileName>   (.docx only),
    checks the content signature the way FileContentCheck does (a .docx is a zip: 50 4B 03 04),
    and COPIES it to           <FilesRoot>\policy-documents\<32 lowercase hex GUID>.docx
    (the same naming as IFileStore / LocalFileStore). The source is never moved, changed or deleted.
    SHA-256 of every copied file is printed and kept in a manifest.

    It never connects to a database. It writes <OutputSql>; Ralph reviews and runs that file with
        sqlcmd -I -x -f 65001 -i <OutputSql>
    (-x: no sqlcmd variable expansion, security audit L3; -f 65001: the file is written as UTF-8 with a BOM; or SSMS).
    The UPDATEs only touch rows whose StoredFileName is still NULL, so the .sql can be re-run.
    08_Policy_Migration.sql keeps the old FileName exactly (not trimmed), so the name looked for on disk is the old one.

    Which documents: either -DocumentsCsv (the last result set of 08_Policy_Migration.sql saved as CSV with the
    header DocumentId,FileName) or, without it, every numeric folder under ...\policies that holds exactly ONE .docx
    (the old portal also left a .pdf and <employeeId>.pdf files there; those are ignored).

    Re-runnable: a manifest (<OutputSql>.manifest.csv) remembers DocumentId -> stored name -> SHA-256. A second run
    reuses the same stored name when the copied file is still there and the source still has the same hash
    (nothing is copied again), and rewrites the same .sql. A changed source gets a NEW stored name; the earlier
    copy is left in place (never deleted by this script). A stored name read back from the manifest is used only when
    it is a store name (32 lowercase hex + extension, security audit L3); otherwise it is ignored and the file copied
    again.

    Files that are skipped are listed with the reason: not .docx, file name with a path, missing, empty,
    content is not a .docx, more than one .docx in the folder (scan mode).

.PARAMETER OldRoot
    The old portal's BaseFileLocation (the folder that contains "ops_portal"). Production per the old config:
    C:\systemroot\cas\system_documents\   (see docs/modules/coaching.md open question (z)). No default on purpose.

.PARAMETER FilesRoot
    The new application's Files:Root (appsettings). The script creates <FilesRoot>\policy-documents if needed.

.PARAMETER DocumentsCsv
    Optional CSV with the columns DocumentId,FileName.

.PARAMETER OutputSql
    Where to write the UPDATE script. Default: 08_Policy_Files_Copy.generated.sql next to this script.

.PARAMETER DryRun
    Checks and reports everything but copies nothing and writes no files.

.EXAMPLE
    .\08_Policy_Files_Copy.ps1 -OldRoot 'C:\systemroot\cas\system_documents\' -FilesRoot 'D:\coretrack\files' -DocumentsCsv .\docs.csv
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$OldRoot,
    [Parameter(Mandatory = $true)][string]$FilesRoot,
    [string]$DocumentsCsv,
    [string]$OutputSql = (Join-Path $PSScriptRoot '08_Policy_Files_Copy.generated.sql'),
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2

$policiesDir = Join-Path $OldRoot 'ops_portal\policies'
$destDir     = Join-Path $FilesRoot 'policy-documents'
$manifest    = $OutputSql + '.manifest.csv'

if (-not (Test-Path -LiteralPath $policiesDir -PathType Container)) {
    throw "Old policies folder not found: $policiesDir (check -OldRoot)."
}
if (-not (Test-Path -LiteralPath $FilesRoot -PathType Container)) {
    throw "Files root not found: $FilesRoot (check -FilesRoot; create it first, the script will not invent a root)."
}
$policiesFull = [System.IO.Path]::GetFullPath($policiesDir).TrimEnd('\') + '\'

function Test-DocxHead([string]$Path) {
    # FileContentCheck: docx / xlsx / pptx start with the zip signature 50 4B 03 04.
    $fs = [System.IO.File]::Open($Path, 'Open', 'Read', 'Read')
    try {
        $buf = New-Object byte[] 4
        $n = $fs.Read($buf, 0, 4)
        return ($n -eq 4 -and $buf[0] -eq 0x50 -and $buf[1] -eq 0x4B -and $buf[2] -eq 0x03 -and $buf[3] -eq 0x04)
    } finally { $fs.Dispose() }
}

# ---- 1. the documents to handle --------------------------------------------------------------------------------
$docs = @()      # objects: DocumentId, FileName
$skipped = @()   # objects: DocumentId, FileName, Reason

if ($DocumentsCsv) {
    foreach ($row in (Import-Csv -LiteralPath $DocumentsCsv)) {
        $id = 0
        if (-not [int]::TryParse(([string]$row.DocumentId).Trim(), [ref]$id) -or $id -le 0) {
            $skipped += [pscustomobject]@{ DocumentId = $row.DocumentId; FileName = $row.FileName; Reason = 'DocumentId is not a positive number' }
            continue
        }
        $docs += [pscustomobject]@{ DocumentId = $id; FileName = [string]$row.FileName }
    }
} else {
    foreach ($dir in (Get-ChildItem -LiteralPath $policiesDir -Directory | Where-Object { $_.Name -match '^[0-9]+$' })) {
        $found = @(Get-ChildItem -LiteralPath $dir.FullName -File | Where-Object { $_.Extension -ieq '.docx' })
        if ($found.Count -eq 1) {
            $docs += [pscustomobject]@{ DocumentId = [int]$dir.Name; FileName = $found[0].Name }
        } else {
            $skipped += [pscustomobject]@{ DocumentId = $dir.Name; FileName = ''; Reason = "scan mode: $($found.Count) .docx files in the folder (use -DocumentsCsv)" }
        }
    }
}

# ---- 2. manifest of earlier runs -------------------------------------------------------------------------------
$previous = @{}
if (Test-Path -LiteralPath $manifest) {
    foreach ($m in (Import-Csv -LiteralPath $manifest)) { $previous[[string]$m.DocumentId] = $m }
}

# ---- 3. check, copy ---------------------------------------------------------------------------------------------
if (-not $DryRun -and -not (Test-Path -LiteralPath $destDir)) {
    New-Item -ItemType Directory -Path $destDir | Out-Null
}

$results = @()   # objects: DocumentId, StoredFileName, Sha256, Source, Action (Copied | Reused)
foreach ($d in ($docs | Sort-Object DocumentId)) {
    $name = $d.FileName
    if ([string]::IsNullOrWhiteSpace($name)) { $skipped += [pscustomobject]@{ DocumentId = $d.DocumentId; FileName = $name; Reason = 'no file name' }; continue }
    # The old name is data, never a path: leaf names only, .docx only.
    if ($name.IndexOfAny([System.IO.Path]::GetInvalidFileNameChars()) -ge 0) {
        $skipped += [pscustomobject]@{ DocumentId = $d.DocumentId; FileName = $name; Reason = 'file name contains a path or invalid characters' }; continue
    }
    if ([System.IO.Path]::GetExtension($name) -ine '.docx') {
        $skipped += [pscustomobject]@{ DocumentId = $d.DocumentId; FileName = $name; Reason = 'not a .docx (a binary .doc cannot be stamped, R7)' }; continue
    }
    $source = [System.IO.Path]::GetFullPath((Join-Path (Join-Path $policiesDir ([string]$d.DocumentId)) $name))
    if (-not $source.StartsWith($policiesFull, [System.StringComparison]::OrdinalIgnoreCase)) {
        $skipped += [pscustomobject]@{ DocumentId = $d.DocumentId; FileName = $name; Reason = 'resolves outside the policies folder' }; continue
    }
    if (-not (Test-Path -LiteralPath $source -PathType Leaf)) {
        $skipped += [pscustomobject]@{ DocumentId = $d.DocumentId; FileName = $name; Reason = 'file not found in the old folder' }; continue
    }
    if ((Get-Item -LiteralPath $source).Length -eq 0) {
        $skipped += [pscustomobject]@{ DocumentId = $d.DocumentId; FileName = $name; Reason = 'file is empty' }; continue
    }
    if (-not (Test-DocxHead $source)) {
        $skipped += [pscustomobject]@{ DocumentId = $d.DocumentId; FileName = $name; Reason = 'content is not a .docx (zip signature missing)' }; continue
    }

    $sha = (Get-FileHash -LiteralPath $source -Algorithm SHA256).Hash.ToLowerInvariant()

    # Reuse the earlier copy when it is still there and the source is unchanged.
    $prev = $previous[[string]$d.DocumentId]
    if ($prev -and -not ([string]$prev.StoredFileName -cmatch '^[0-9a-f]{32}\.[a-z0-9]{1,5}$')) {
        # Security audit L3: never join a manifest value that is not a store name to a path.
        Write-Warning "The manifest entry for document $($d.DocumentId) has an invalid stored name; it is ignored and the file is copied again."
        $prev = $null
    }
    if ($prev -and $prev.Sha256 -eq $sha -and (Test-Path -LiteralPath (Join-Path $destDir $prev.StoredFileName) -PathType Leaf)) {
        $copyHash = (Get-FileHash -LiteralPath (Join-Path $destDir $prev.StoredFileName) -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($copyHash -eq $sha) {
            $results += [pscustomobject]@{ DocumentId = $d.DocumentId; StoredFileName = $prev.StoredFileName; Sha256 = $sha; Source = $source; Action = 'Reused' }
            continue
        }
    }

    # IFileStore naming: 32 lowercase hex GUID + lowercase extension. Written as .part, then renamed (no overwrite).
    $stored = [guid]::NewGuid().ToString('N') + '.docx'
    if (-not $DryRun) {
        $target = Join-Path $destDir $stored
        $part = $target + '.part'
        Copy-Item -LiteralPath $source -Destination $part
        $partHash = (Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash.ToLowerInvariant()
        if ($partHash -ne $sha) { Remove-Item -LiteralPath $part; throw "Copy of document $($d.DocumentId) does not match its source hash." }
        Move-Item -LiteralPath $part -Destination $target
    }
    $results += [pscustomobject]@{ DocumentId = $d.DocumentId; StoredFileName = $stored; Sha256 = $sha; Source = $source; Action = 'Copied' }
}

# ---- 4. outputs -------------------------------------------------------------------------------------------------
if (-not $DryRun) {
    $results | Select-Object DocumentId, StoredFileName, Sha256, Source | Export-Csv -LiteralPath $manifest -NoTypeInformation -Encoding UTF8

    $sql = New-Object System.Collections.Generic.List[string]
    $sql.Add('/* Generated by 08_Policy_Files_Copy.ps1 - review, then run with  sqlcmd -I -x -f 65001 -i <this file>. Never deletes data.')
    $sql.Add('   -x: no sqlcmd variable expansion. -f 65001: this file is UTF-8 with a BOM.')
    $sql.Add('   Sets pol.Documents.StoredFileName for the documents whose file was copied into <Files:Root>\policy-documents.')
    $sql.Add('   Only rows whose StoredFileName is still NULL are changed, so a second run changes 0 rows. */')
    $sql.Add('USE [cas.coretrack];')
    $sql.Add('GO')
    $sql.Add('SET NOCOUNT ON; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON; SET XACT_ABORT ON;')
    $sql.Add('DECLARE @Expected INT = ' + @($results).Count + ', @Updated INT = 0, @n INT;')
    $sql.Add('BEGIN TRAN;')
    foreach ($r in ($results | Sort-Object DocumentId)) {
        $sql.Add("UPDATE pol.Documents SET StoredFileName = N'$($r.StoredFileName)' WHERE DocumentId = $($r.DocumentId) AND StoredFileName IS NULL; SET @n = @@ROWCOUNT; SET @Updated += @n;")
    }
    $sql.Add('COMMIT;')
    $sql.Add("PRINT CONCAT(N'StoredFileName set on ', @Updated, N' of ', @Expected, N' document(s) (0 on a re-run, or when a row already had a name).');")
    $sql.Add('SELECT COUNT(*) AS Documents, SUM(CASE WHEN StoredFileName IS NULL THEN 1 ELSE 0 END) AS StillWithoutFile FROM pol.Documents;')
    $sql.Add('GO')
    [System.IO.File]::WriteAllLines($OutputSql, $sql, (New-Object System.Text.UTF8Encoding($true)))
}

# ---- 5. report --------------------------------------------------------------------------------------------------
Write-Host ''
Write-Host "Documents considered : $(@($docs).Count + @($skipped | Where-Object { -not $_.FileName -and $_.Reason -like 'scan mode*' }).Count)"
Write-Host "Copied               : $(@($results | Where-Object Action -eq 'Copied').Count)"
Write-Host "Reused (unchanged)   : $(@($results | Where-Object Action -eq 'Reused').Count)"
Write-Host "Skipped              : $(@($skipped).Count)"
foreach ($s in $skipped) { Write-Host ("  SKIPPED  document {0}  '{1}'  - {2}" -f $s.DocumentId, $s.FileName, $s.Reason) }
foreach ($r in ($results | Sort-Object DocumentId)) { Write-Host ("  {0,-7} document {1,-6} -> {2}  sha256 {3}" -f $r.Action, $r.DocumentId, $r.StoredFileName, $r.Sha256) }
if ($DryRun) { Write-Host 'DRY RUN: nothing was copied or written.' }
else { Write-Host "SQL written to $OutputSql"; Write-Host "Manifest     $manifest" }
