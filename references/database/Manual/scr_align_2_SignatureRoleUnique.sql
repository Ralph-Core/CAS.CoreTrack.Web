/* =============================================================================
   CORETRACK - SCR ALIGN 2: ONE LIVE SIGNATURE PER ROLE PER SCORECARD  2026-11-24
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: scr
   Run after  : Manual/scr_align_1_Sfr3CardFlags.sql
   Matches    : Sql/Scorecard_Schema.sql (DESIGN NOTES note 5)

   Why: BR-SIG-006 and design 6.4 promise "one signature per role per record (DB unique)".
   The deployed scr.Signatures has only IX_Signatures_ScorecardId, so two live rows for
   the same scorecard and role are possible.

   What it does
     1  Lists live duplicates per (ScorecardId, Role), compared CASE-INSENSITIVELY
        (migrated roles vary in case: 'Employee' and 'employee').
        If any exist it lists them and STOPS - nothing is created.
        It never deletes or updates data. Resolve by hand (e.g. set IsDeleted = 1 on
        the extra rows - keep the one that was really signed), then run it again.
     2  Creates the filtered unique index
          UX_Signatures_ScorecardId_Role_Live ON scr.Signatures (ScorecardId, Role)
          WHERE IsDeleted = 0
        Serves: "does this scorecard already have a live signature for this role?"
        on sign, and keeps the DB the last line of defence against a double-click race.
        Soft-deleted rows are not counted (ADR 0002). The existing IX_Signatures_ScorecardId
        is left in place.
     3  Lists the result and the Role collation.

   CASE: the index is as case-insensitive as the Role column's collation. The script
   prints that collation. Case-insensitive ('_CI_') = 'Employee' and 'employee' collide
   in the index. Case-sensitive or binary ('_CS_', '_BIN') = the index would NOT block
   them; the script then prints a WARNING, and the app must normalise Role (lower-case)
   before saving. The duplicate check in step 1 is case-insensitive either way.

   Needs QUOTED_IDENTIFIER and ANSI_NULLS ON for the filtered index: run with sqlcmd -I.

   Re-runnable: if the index exists, steps 1 and 2 do nothing. A second run changes 0 rows.
   EF follow-up (NOT in this script): after Ralph runs it and Current/ is refreshed, add to
   ScorecardSignatureConfiguration.cs:
     HasIndex(e => new { e.ScorecardId, e.Role }).IsUnique()
         .HasFilter("[IsDeleted] = 0").HasDatabaseName("UX_Signatures_ScorecardId_Role_Live")
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;      -- these SET options are required for filtered indexes
GO

/* 1. Live duplicates (case-insensitive). Stops the script if any ------------------ */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'scr.Signatures')
                                         AND name = N'UX_Signatures_ScorecardId_Role_Live')
AND EXISTS (SELECT 1 FROM scr.Signatures
            WHERE IsDeleted = 0
            GROUP BY ScorecardId, Role COLLATE Latin1_General_CI_AS
            HAVING COUNT(*) > 1)
BEGIN
    DECLARE @Groups INT =
        (SELECT COUNT(*) FROM (SELECT 1 AS x FROM scr.Signatures
                               WHERE IsDeleted = 0
                               GROUP BY ScorecardId, Role COLLATE Latin1_General_CI_AS
                               HAVING COUNT(*) > 1) g);
    PRINT CONCAT(N'STOPPED: ', @Groups, N' scorecard/role group(s) have more than one live signature. '
               , N'Resolve by hand (nothing was changed), then run this script again.');

    -- every offending row, oldest signature first
    SELECT s.ScorecardId, s.ScorecardSignatureId, s.Role, s.SignedByEmployeeId, s.SignedAt
    FROM scr.Signatures s
    WHERE s.IsDeleted = 0
      AND EXISTS (SELECT 1 FROM scr.Signatures d
                  WHERE d.IsDeleted = 0 AND d.ScorecardId = s.ScorecardId
                    AND d.Role COLLATE Latin1_General_CI_AS = s.Role COLLATE Latin1_General_CI_AS
                    AND d.ScorecardSignatureId <> s.ScorecardSignatureId)
    ORDER BY s.ScorecardId, s.Role COLLATE Latin1_General_CI_AS, s.SignedAt, s.ScorecardSignatureId;

    SET NOEXEC ON;     -- later batches are skipped; the last batch turns it off again
END
GO

/* 2. Filtered unique index ----------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'scr.Signatures')
                                         AND name = N'UX_Signatures_ScorecardId_Role_Live')
BEGIN
    CREATE UNIQUE INDEX UX_Signatures_ScorecardId_Role_Live
        ON scr.Signatures (ScorecardId, Role)
        WHERE IsDeleted = 0;
    PRINT N'Created UX_Signatures_ScorecardId_Role_Live.';
END
ELSE
    PRINT N'UX_Signatures_ScorecardId_Role_Live already exists - nothing to do.';
GO

/* 3. Check ------------------------------------------------------------------------ */
SELECT i.name AS IndexName, i.is_unique, i.filter_definition
FROM sys.indexes i
WHERE i.object_id = OBJECT_ID(N'scr.Signatures') AND i.name LIKE N'%ScorecardId%';

DECLARE @Collation SYSNAME = (SELECT c.collation_name FROM sys.columns c
                              WHERE c.object_id = OBJECT_ID(N'scr.Signatures') AND c.name = N'Role');
PRINT CONCAT(N'scr.Signatures.Role collation: ', @Collation);
IF @Collation LIKE N'%[_]CS[_]%' OR @Collation LIKE N'%[_]BIN%'
    PRINT N'WARNING: Role is case-SENSITIVE, so the index does NOT block ''Employee'' vs ''employee''. The app must normalise Role before saving.';
GO

SET NOEXEC OFF;
GO
