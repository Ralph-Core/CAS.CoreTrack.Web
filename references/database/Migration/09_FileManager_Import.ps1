<#
.SYNOPSIS
    CoreTrack migration 09 (File Manager): walks the old file-manager folder tree, copies the importable files
    into the new file store and writes a .sql file that fills the staging table fmg.ImportStaging.

.DESCRIPTION
    Plan 06 ruling R17. The old File Manager has no database tables: it is the folder tree
        <OldRoot>\ops_portal\file-manager\**
    This script lists that tree (folders and files, relative path, size, creation time) and COPIES every file whose
    extension is allowed and whose content matches its extension into
        <FilesRoot>\file-manager\<32 lowercase hex GUID>.<lowercase extension>
    (the same naming as IFileStore / LocalFileStore), with its SHA-256. The source is never moved, changed or deleted.
    It never connects to a database.

    Run order (Ralph):  1 this script   2 the generated .sql (-OutputSql)   3 09_FileManager_Import.sql
    Run both .sql files with:   sqlcmd -I -x -f 65001 -i <file>
        -x        NO sqlcmd variable expansion (security audit L3): an imported name holding "$(" must never be read
                  as a sqlcmd variable. Neither script uses sqlcmd variables.
        -f 65001  the generated .sql is written as UTF-8 WITH a BOM (names are Unicode); without it sqlcmd may read
                  it in the console code page and mangle non-ASCII names (Task 2 M5).
    The generated .sql creates fmg.ImportStaging if it does not exist and inserts only rows that are not staged yet,
    so it can be run again; 09_FileManager_Import.sql then builds fmg.Folders / fmg.Files from the staging rows.

    Which extensions: -AllowedTypesCsv (a CSV of the ACTIVE rows of fmg.AllowedFileTypes with the columns
    Extension,ContentType[,MaxSizeMb]; Extension with its dot, e.g. .pdf) or, without it, the 13 verifiable types of
    today's seed (pdf doc docx xls xlsx csv ppt pptx txt jpg jpeg png gif). An extension IFileStore cannot verify by
    content (mp4, mp3, ...) is never copied, whatever the list says (FileContentCheck). 09_FileManager_Import.sql
    checks the extensions against the database again.

    Skipped items are listed with the reason: extension not allowed / not verifiable, content does not match the
    extension, empty file, name over 255 characters, path over 800 characters, larger than the type's MaxSizeMb,
    symbolic link / junction, a name the File Manager refuses (ruling R16: \ / : * ? " < > |, control or Unicode
    format characters such as U+202E, "." / "..", leading or trailing spaces) or holding "$(" (security audit L3), and
    a folder or file that cannot be read (access denied, path too long for this PowerShell): those are reported and the
    walk goes on (Task 2 M6). A skipped FOLDER takes its whole subtree with it.

    Re-runnable: a manifest (<OutputSql>.manifest.csv) remembers RelativePath -> stored name -> SHA-256; a second run
    reuses the same stored name when the copy is still there and the source hash is unchanged (nothing copied again).
    A changed source gets a new stored name; the earlier copy stays (never deleted by this script). A stored name read
    back from the manifest is used only when it is a store name (32 lowercase hex + extension, security audit L3).

.PARAMETER OldRoot
    The old portal's BaseFileLocation (the folder that contains "ops_portal"). Production per the old config:
    C:\systemroot\cas\system_documents\   (docs/modules/coaching.md open question (z)). No default on purpose.

.PARAMETER FilesRoot
    The new application's Files:Root. The script creates <FilesRoot>\file-manager if needed.

.PARAMETER AllowedTypesCsv
    Optional CSV of the active allowed types (Extension,ContentType[,MaxSizeMb]).

.PARAMETER OutputSql
    Where to write the staging script. Default: 09_FileManager_Import.generated.sql next to this script.

.PARAMETER DryRun
    Lists and checks everything but copies nothing and writes no files.

.EXAMPLE
    .\09_FileManager_Import.ps1 -OldRoot 'C:\systemroot\cas\system_documents\' -FilesRoot 'D:\coretrack\files'
    sqlcmd -S <server> -E -I -x -f 65001 -i .\09_FileManager_Import.generated.sql
    sqlcmd -S <server> -E -I -x -f 65001 -i .\09_FileManager_Import.sql
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true)][string]$OldRoot,
    [Parameter(Mandatory = $true)][string]$FilesRoot,
    [string]$AllowedTypesCsv,
    [string]$OutputSql = (Join-Path $PSScriptRoot '09_FileManager_Import.generated.sql'),
    [switch]$DryRun
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2

$treeRoot = Join-Path $OldRoot 'ops_portal\file-manager'
$destDir  = Join-Path $FilesRoot 'file-manager'
$manifest = $OutputSql + '.manifest.csv'
$maxPath  = 800   # RelativePath is NVARCHAR(800): the unique key must stay under 1,700 bytes

if (-not (Test-Path -LiteralPath $treeRoot -PathType Container)) { throw "Old file-manager folder not found: $treeRoot (check -OldRoot)." }
if (-not (Test-Path -LiteralPath $FilesRoot -PathType Container)) { throw "Files root not found: $FilesRoot (check -FilesRoot; the script will not invent a root)." }
$treeFull = [System.IO.Path]::GetFullPath($treeRoot).TrimEnd('\') + '\'

# ---- allowed types (extension -> content type, max MB) -----------------------------------------------------------
# FileContentCheck's content types (what IFileStore stores); the extensions it can verify.
$verifiable = @{
    '.pdf' = 'application/pdf'; '.docx' = 'application/vnd.openxmlformats-officedocument.wordprocessingml.document'
    '.doc' = 'application/msword'; '.xlsx' = 'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'
    '.xls' = 'application/vnd.ms-excel'; '.pptx' = 'application/vnd.openxmlformats-officedocument.presentationml.presentation'
    '.ppt' = 'application/vnd.ms-powerpoint'; '.csv' = 'text/csv'; '.txt' = 'text/plain'; '.png' = 'image/png'
    '.jpg' = 'image/jpeg'; '.jpeg' = 'image/jpeg'; '.gif' = 'image/gif'; '.webp' = 'image/webp'
}
$allowed = @{}   # extension -> MaxSizeMb (0 = none)
if ($AllowedTypesCsv) {
    foreach ($t in (Import-Csv -LiteralPath $AllowedTypesCsv)) {
        $e = ([string]$t.Extension).Trim().ToLowerInvariant()
        if (-not $e.StartsWith('.')) { $e = '.' + $e }
        $mb = 0
        if ($t.PSObject.Properties.Name -contains 'MaxSizeMb' -and -not [string]::IsNullOrWhiteSpace([string]$t.MaxSizeMb)) { [void][int]::TryParse(([string]$t.MaxSizeMb), [ref]$mb) }
        $allowed[$e] = $mb
    }
} else {
    $seed = @{ '.pdf' = 50; '.doc' = 50; '.docx' = 50; '.xls' = 50; '.xlsx' = 50; '.csv' = 50; '.ppt' = 100; '.pptx' = 100; '.txt' = 10; '.jpg' = 20; '.jpeg' = 20; '.png' = 20; '.gif' = 20 }
    foreach ($k in $seed.Keys) { $allowed[$k] = $seed[$k] }
}

function Test-ContentMatches([string]$Path, [string]$Ext) {
    # FileContentCheck.Matches over the first 8192 bytes.
    $fs = [System.IO.File]::Open($Path, 'Open', 'Read', 'Read')
    try {
        $buf = New-Object byte[] 8192
        $n = $fs.Read($buf, 0, 8192)
    } finally { $fs.Dispose() }
    if ($n -le 0) { return $false }
    function StartsWith([byte[]]$b, [int]$len, [int[]]$sig) {
        if ($len -lt $sig.Length) { return $false }
        for ($i = 0; $i -lt $sig.Length; $i++) { if ($b[$i] -ne $sig[$i]) { return $false } }
        return $true
    }
    switch ($Ext) {
        '.pdf'  { return (StartsWith $buf $n @(0x25,0x50,0x44,0x46,0x2D)) }
        { $_ -in '.docx','.xlsx','.pptx' } { return (StartsWith $buf $n @(0x50,0x4B,0x03,0x04)) }
        { $_ -in '.doc','.xls','.ppt' }    { return (StartsWith $buf $n @(0xD0,0xCF,0x11,0xE0,0xA1,0xB1,0x1A,0xE1)) }
        '.png'  { return (StartsWith $buf $n @(0x89,0x50,0x4E,0x47,0x0D,0x0A,0x1A,0x0A)) }
        { $_ -in '.jpg','.jpeg' } { return (StartsWith $buf $n @(0xFF,0xD8,0xFF)) }
        '.gif'  { return ((StartsWith $buf $n @(0x47,0x49,0x46,0x38,0x37,0x61)) -or (StartsWith $buf $n @(0x47,0x49,0x46,0x38,0x39,0x61))) }
        '.webp' { return ($n -ge 12 -and (StartsWith $buf $n @(0x52,0x49,0x46,0x46)) -and $buf[8] -eq 0x57 -and $buf[9] -eq 0x45 -and $buf[10] -eq 0x42 -and $buf[11] -eq 0x50) }
        { $_ -in '.csv','.txt' } { return (-not ($buf[0..($n - 1)] -contains 0)) }
        default { return $false }
    }
}

# Ruling R16 / security audit L3: why a folder or file name cannot be imported, or $null when it can.
function Get-NameProblem([string]$Name) {
    if ($Name.Contains('$(')) { return 'name contains "$(" (sqlcmd variable syntax)' }
    foreach ($c in $Name.ToCharArray()) {
        if ([char]::IsControl($c)) { return 'name contains a control character' }
        if ([System.Globalization.CharUnicodeInfo]::GetUnicodeCategory($c) -eq [System.Globalization.UnicodeCategory]::Format) {
            return ('name contains the Unicode format character U+{0:X4}' -f [int]$c)
        }
    }
    if ($Name.IndexOfAny([char[]]'\/:*?"<>|') -ge 0) { return 'name contains one of \ / : * ? " < > |' }
    if ($Name -eq '.' -or $Name -eq '..') { return 'name is "." or ".."' }
    if ($Name.Trim().Length -eq 0) { return 'name is empty' }
    if ($Name -ne $Name.Trim()) { return 'name has leading or trailing spaces' }
    if ($Name.Length -gt 255) { return 'name longer than 255 characters' }
    return $null
}

# Security audit L3: a stored name read back from the manifest must be a store name before it is joined to a path.
$storedNamePattern = '^[0-9a-f]{32}\.[a-z0-9]{1,5}$'

function ConvertTo-SqlText([string]$s) { return "N'" + $s.Replace("'", "''") + "'" }
function ConvertTo-SqlTime([datetime]$d) { return "'" + $d.ToString('yyyy-MM-dd HH:mm:ss.fff', [System.Globalization.CultureInfo]::InvariantCulture) + "'" }
function Get-Rel([string]$FullName) { return $FullName.Substring($treeFull.Length).Replace('\', '/') }

# ---- 1. walk -----------------------------------------------------------------------------------------------------
$folders = New-Object System.Collections.Generic.List[object]   # RelativePath, ParentPath, Depth, Name, Created
$files   = New-Object System.Collections.Generic.List[object]   # + Ext, Size, FullName
$skipped = New-Object System.Collections.Generic.List[object]   # Path, Reason

function Add-Level([string]$Dir) {
    # Task 2 M6: a folder that cannot be listed (access denied, path too long) is reported and skipped, not fatal.
    try { $items = @(Get-ChildItem -LiteralPath $Dir -Force -ErrorAction Stop) }
    catch {
        $where = '(top level)'
        if ($Dir.Length -ge $treeFull.Length) { $where = Get-Rel $Dir }
        $skipped.Add([pscustomobject]@{ Path = $where; Reason = "folder cannot be listed ($($_.Exception.GetType().Name))" })
        return
    }
    foreach ($item in $items) {
        $rel = Get-Rel $item.FullName
        $problem = Get-NameProblem $item.Name
        if ($problem) { $skipped.Add([pscustomobject]@{ Path = $rel; Reason = $problem }); continue }
        if ($item.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
            $skipped.Add([pscustomobject]@{ Path = $rel; Reason = 'symbolic link / junction (not followed)' }); continue
        }
        if ($rel.Length -gt $maxPath) { $skipped.Add([pscustomobject]@{ Path = $rel.Substring(0, 120) + '...'; Reason = "path longer than $maxPath characters" }); continue }
        $parent = $null
        if ($rel.Contains('/')) { $parent = $rel.Substring(0, $rel.LastIndexOf('/')) }
        $depth = ($rel.Split('/')).Count - 1
        if ($item.PSIsContainer) {
            $folders.Add([pscustomobject]@{ RelativePath = $rel; ParentPath = $parent; Depth = $depth; Name = $item.Name; Created = $item.CreationTime })
            Add-Level $item.FullName
        } else {
            $files.Add([pscustomobject]@{ RelativePath = $rel; ParentPath = $parent; Depth = $depth; Name = $item.Name; Created = $item.CreationTime
                                          Ext = $item.Extension.ToLowerInvariant(); Size = $item.Length; FullName = $item.FullName })
        }
    }
}
Add-Level $treeRoot

# ---- 2. manifest of earlier runs ---------------------------------------------------------------------------------
$previous = @{}
if (Test-Path -LiteralPath $manifest) { foreach ($m in (Import-Csv -LiteralPath $manifest)) { $previous[[string]$m.RelativePath] = $m } }

if (-not $DryRun -and -not (Test-Path -LiteralPath $destDir)) { New-Item -ItemType Directory -Path $destDir | Out-Null }

# ---- 3. check and copy files -------------------------------------------------------------------------------------
$staged = New-Object System.Collections.Generic.List[object]   # file rows for the SQL
$copied = 0; $reused = 0
foreach ($f in ($files | Sort-Object RelativePath)) {
    $ext = $f.Ext
    if ($f.Name.Length -gt 255) { $skipped.Add([pscustomobject]@{ Path = $f.RelativePath; Reason = 'name longer than 255 characters' }); continue }
    if ($ext -notmatch '^\.[a-z0-9]{1,5}$' -or -not $allowed.ContainsKey($ext)) { $skipped.Add([pscustomobject]@{ Path = $f.RelativePath; Reason = "extension '$ext' is not an allowed type" }); continue }
    if (-not $verifiable.ContainsKey($ext)) { $skipped.Add([pscustomobject]@{ Path = $f.RelativePath; Reason = "extension '$ext' cannot be verified by content (IFileStore refuses it)" }); continue }
    if ($f.Size -eq 0) { $skipped.Add([pscustomobject]@{ Path = $f.RelativePath; Reason = 'file is empty' }); continue }
    if ($allowed[$ext] -gt 0 -and $f.Size -gt ([long]$allowed[$ext] * 1MB)) { $skipped.Add([pscustomobject]@{ Path = $f.RelativePath; Reason = "larger than the type's MaxSizeMb ($($allowed[$ext]) MB)" }); continue }

    # Task 2 M6: a file that cannot be read (access denied, path too long) is reported and skipped, not fatal.
    try {
        if (-not (Test-ContentMatches $f.FullName $ext)) { $skipped.Add([pscustomobject]@{ Path = $f.RelativePath; Reason = 'content does not match the extension' }); continue }
        $sha = (Get-FileHash -LiteralPath $f.FullName -Algorithm SHA256 -ErrorAction Stop).Hash.ToLowerInvariant()
    } catch {
        $skipped.Add([pscustomobject]@{ Path = $f.RelativePath; Reason = "file cannot be read ($($_.Exception.GetType().Name))" }); continue
    }

    $stored = $null
    $prev = $previous[$f.RelativePath]
    if ($prev -and -not ([string]$prev.StoredFileName -cmatch $storedNamePattern)) {
        # Security audit L3: never join a manifest value that is not a store name to a path.
        Write-Warning "The manifest entry for '$($f.RelativePath)' has an invalid stored name; it is ignored and the file is copied again."
        $prev = $null
    }
    if ($prev -and $prev.Sha256 -eq $sha -and (Test-Path -LiteralPath (Join-Path $destDir $prev.StoredFileName) -PathType Leaf)) {
        if ((Get-FileHash -LiteralPath (Join-Path $destDir $prev.StoredFileName) -Algorithm SHA256).Hash.ToLowerInvariant() -eq $sha) { $stored = $prev.StoredFileName; $reused++ }
    }
    if (-not $stored) {
        $stored = [guid]::NewGuid().ToString('N') + $ext     # IFileStore naming; $ext is already lower case
        if (-not $DryRun) {
            $target = Join-Path $destDir $stored
            $part = $target + '.part'
            Copy-Item -LiteralPath $f.FullName -Destination $part
            if ((Get-FileHash -LiteralPath $part -Algorithm SHA256).Hash.ToLowerInvariant() -ne $sha) { Remove-Item -LiteralPath $part; throw "Copy of '$($f.RelativePath)' does not match its source hash." }
            Move-Item -LiteralPath $part -Destination $target
        }
        $copied++
    }
    $staged.Add([pscustomobject]@{ File = $f; Stored = $stored; Sha = $sha })
}

# ---- 4. outputs --------------------------------------------------------------------------------------------------
if (-not $DryRun) {
    $staged | ForEach-Object { [pscustomobject]@{ RelativePath = $_.File.RelativePath; StoredFileName = $_.Stored; Sha256 = $_.Sha; Source = $_.File.FullName } } |
        Export-Csv -LiteralPath $manifest -NoTypeInformation -Encoding UTF8

    $sql = New-Object System.Collections.Generic.List[string]
    $sql.Add('/* Generated by 09_FileManager_Import.ps1 - review, then run with  sqlcmd -I -x -f 65001 -i <this file>,  BEFORE 09_FileManager_Import.sql.')
    $sql.Add('   -x: no sqlcmd variable expansion (names are data, never sqlcmd variables). -f 65001: this file is UTF-8 with a BOM.')
    $sql.Add('   Fills fmg.ImportStaging (created here if missing). Only rows not staged yet are inserted, so a second run adds 0. Never deletes data. */')
    $sql.Add('USE [cas.coretrack];')
    $sql.Add('GO')
    $sql.Add('SET NOCOUNT ON; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;')
    $sql.Add('IF OBJECT_ID(N''fmg.Folders'', N''U'') IS NULL BEGIN RAISERROR (N''Run Sql/FileManager_Schema.sql first.'', 16, 1); SET NOEXEC ON; END')
    $sql.Add('GO')
    # Same DDL as 09_FileManager_Import.sql expects. Unique key = 10 + 800 characters = 1,620 bytes (< 1,700).
    $sql.Add('IF OBJECT_ID(N''fmg.ImportStaging'', N''U'') IS NULL')
    $sql.Add('CREATE TABLE fmg.ImportStaging (')
    $sql.Add('    ImportStagingId INT IDENTITY(1,1) NOT NULL,')
    $sql.Add('    ItemType        NVARCHAR(10)   NOT NULL,   -- FOLDER | FILE')
    $sql.Add('    RelativePath    NVARCHAR(800)  NOT NULL,   -- below ops_portal/file-manager, / separators')
    $sql.Add('    ParentPath      NVARCHAR(800)  NULL,       -- NULL = top level')
    $sql.Add('    Depth           INT            NOT NULL,   -- 0 = top level')
    $sql.Add('    ItemName        NVARCHAR(255)  NOT NULL,')
    $sql.Add('    Extension       NVARCHAR(20)   NULL,       -- files: lower case with dot')
    $sql.Add('    ContentType     NVARCHAR(200)  NULL,')
    $sql.Add('    SizeBytes       BIGINT         NULL,')
    $sql.Add('    Checksum        CHAR(64)       NULL,       -- SHA-256, lower case hex')
    $sql.Add('    StoredFileName  NVARCHAR(100)  NULL,       -- name in <Files:Root>/file-manager')
    $sql.Add('    CreatedAtFs     DATETIME       NULL,       -- creation time on the old server (taken as Manila time)')
    $sql.Add('    FolderId        INT            NULL,       -- set by 09_FileManager_Import.sql')
    $sql.Add('    FileId          INT            NULL,       -- set by 09_FileManager_Import.sql')
    $sql.Add('    CONSTRAINT PK_ImportStaging PRIMARY KEY (ImportStagingId),')
    $sql.Add('    CONSTRAINT UQ_ImportStaging_Type_Path UNIQUE (ItemType, RelativePath)')
    $sql.Add(');')
    $sql.Add('GO')
    $sql.Add('SET NOCOUNT ON; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;')
    $n = 0
    foreach ($d in ($folders | Sort-Object RelativePath)) {
        $parent = 'NULL'; if ($d.ParentPath) { $parent = ConvertTo-SqlText $d.ParentPath }
        $sql.Add("IF NOT EXISTS (SELECT 1 FROM fmg.ImportStaging WHERE ItemType = N'FOLDER' AND RelativePath = $(ConvertTo-SqlText $d.RelativePath)) INSERT INTO fmg.ImportStaging (ItemType, RelativePath, ParentPath, Depth, ItemName, CreatedAtFs) VALUES (N'FOLDER', $(ConvertTo-SqlText $d.RelativePath), $parent, $($d.Depth), $(ConvertTo-SqlText $d.Name), $(ConvertTo-SqlTime $d.Created));")
        $n++; if ($n % 500 -eq 0) { $sql.Add('GO'); $sql.Add('SET NOCOUNT ON; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;') }
    }
    foreach ($s in $staged) {
        $f = $s.File
        $parent = 'NULL'; if ($f.ParentPath) { $parent = ConvertTo-SqlText $f.ParentPath }
        $sql.Add("IF NOT EXISTS (SELECT 1 FROM fmg.ImportStaging WHERE ItemType = N'FILE' AND RelativePath = $(ConvertTo-SqlText $f.RelativePath)) INSERT INTO fmg.ImportStaging (ItemType, RelativePath, ParentPath, Depth, ItemName, Extension, ContentType, SizeBytes, Checksum, StoredFileName, CreatedAtFs) VALUES (N'FILE', $(ConvertTo-SqlText $f.RelativePath), $parent, $($f.Depth), $(ConvertTo-SqlText $f.Name), N'$($f.Ext)', N'$($verifiable[$f.Ext])', $($f.Size), '$($s.Sha)', N'$($s.Stored)', $(ConvertTo-SqlTime $f.Created));")
        $n++; if ($n % 500 -eq 0) { $sql.Add('GO'); $sql.Add('SET NOCOUNT ON; SET ANSI_NULLS ON; SET QUOTED_IDENTIFIER ON;') }
    }
    $sql.Add('GO')
    $sql.Add('SET NOEXEC OFF;')
    $sql.Add('SELECT ItemType, COUNT(*) AS Staged, SUM(SizeBytes) AS Bytes FROM fmg.ImportStaging GROUP BY ItemType;')
    $sql.Add('GO')
    # UTF-8 with a BOM (Task 2 M5): run it with sqlcmd -f 65001.
    [System.IO.File]::WriteAllLines($OutputSql, $sql, (New-Object System.Text.UTF8Encoding($true)))

    if ($skipped.Count -gt 0) {
        $skipCsv = $OutputSql + '.skipped.csv'
        $skipped | Export-Csv -LiteralPath $skipCsv -NoTypeInformation -Encoding UTF8
    }
}

# ---- 5. report ---------------------------------------------------------------------------------------------------
Write-Host ''
Write-Host "Folders listed        : $($folders.Count)"
Write-Host "Files listed          : $($files.Count)"
Write-Host "Files copied now      : $copied"
Write-Host "Files reused (same)   : $reused"
Write-Host "Skipped (items)       : $($skipped.Count)"
foreach ($s in $skipped) { Write-Host ("  SKIPPED  '{0}'  - {1}" -f $s.Path, $s.Reason) }
if ($DryRun) { Write-Host 'DRY RUN: nothing was copied or written.' }
else { Write-Host "SQL written to $OutputSql"; Write-Host "Manifest        $manifest"; Write-Host 'Run the .sql files with: sqlcmd -I -x -f 65001 -i <file>' }
