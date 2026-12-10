/* =============================================================================
   CORETRACK - CCH ALIGN 2: ONE SIGNATURE PER ROLE PER COACHING LOG   2026-11-27
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: cch
   Run after  : Manual/cch_align_1_SessionStatus.sql
   Matches    : Sql/Coaching_Schema.sql (DESIGN NOTES note 6), Current/cch_tables.sql
   Same design as Manual/pev_align_2_SignatureRoleUnique.sql (Plan 04 ruling R2):
   cch.Signatures has NO IsDeleted column, so every row is live and the unique index
   is NOT filtered.

   Why: BR-SIG-006 and design 6.4 promise "one signature per role per record (DB unique)".
   The deployed cch.Signatures has only IX_Signatures_CoachingId, so two rows for the same
   log and role are possible (and the old portal data may contain some).

   What it does
     1  Lists duplicates per (CoachingId, Role), compared CASE-INSENSITIVELY.
        If any exist it lists them and STOPS - nothing is created.
        It never deletes or updates data. Resolve by hand, keeping the signature that was
        really signed, then run it again. A commented-out helper shows how to delete the
        later duplicates; it is NOT run.
     2  Creates the unique index
          UX_Signatures_CoachingId_Role ON cch.Signatures (CoachingId, Role)
        Serves: "does this log already have a signature for this role?" on sign, and
        keeps the DB the last line of defence against a double-click race.
        IX_Signatures_CoachingId is left in place.
     3  Lists the result and the Role collation (a case-sensitive collation does not
        block 'Employee' vs 'employee'; the script prints a WARNING then).

   Run with sqlcmd -I (QUOTED_IDENTIFIER ON; the script also sets it).
   Re-runnable: if the index exists, steps 1 and 2 do nothing.
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
GO

/* 1. Duplicates (case-insensitive). Stops the script if any ------------------------ */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'cch.Signatures')
                                         AND name = N'UX_Signatures_CoachingId_Role')
AND EXISTS (SELECT 1 FROM cch.Signatures
            GROUP BY CoachingId, Role COLLATE Latin1_General_CI_AS
            HAVING COUNT(*) > 1)
BEGIN
    DECLARE @Groups INT =
        (SELECT COUNT(*) FROM (SELECT 1 AS x FROM cch.Signatures
                               GROUP BY CoachingId, Role COLLATE Latin1_General_CI_AS
                               HAVING COUNT(*) > 1) g);
    PRINT CONCAT(N'STOPPED: ', @Groups, N' coaching log/role group(s) have more than one signature. '
               , N'Resolve by hand (nothing was changed), then run this script again.');

    -- every offending row, oldest signature first
    SELECT s.CoachingId, s.CoachingSignatureId, s.Role, s.SignedByEmployeeId, s.SignedAt
    FROM cch.Signatures s
    WHERE EXISTS (SELECT 1 FROM cch.Signatures d
                  WHERE d.CoachingId = s.CoachingId
                    AND d.Role COLLATE Latin1_General_CI_AS = s.Role COLLATE Latin1_General_CI_AS
                    AND d.CoachingSignatureId <> s.CoachingSignatureId)
    ORDER BY s.CoachingId, s.Role COLLATE Latin1_General_CI_AS, s.SignedAt, s.CoachingSignatureId;

    /* Optional, by hand, after reviewing the list above - keeps the EARLIEST signature per role:
    DELETE s
    FROM cch.Signatures s
    WHERE EXISTS (SELECT 1 FROM cch.Signatures k
                  WHERE k.CoachingId = s.CoachingId
                    AND k.Role COLLATE Latin1_General_CI_AS = s.Role COLLATE Latin1_General_CI_AS
                    AND (k.SignedAt < s.SignedAt OR (k.SignedAt = s.SignedAt AND k.CoachingSignatureId < s.CoachingSignatureId)));
    */

    SET NOEXEC ON;     -- later batches are skipped; the last batch turns it off again
END
GO

/* 2. Unique index ---------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'cch.Signatures')
                                         AND name = N'UX_Signatures_CoachingId_Role')
BEGIN
    CREATE UNIQUE INDEX UX_Signatures_CoachingId_Role
        ON cch.Signatures (CoachingId, Role);
    PRINT N'Created UX_Signatures_CoachingId_Role.';
END
ELSE
    PRINT N'UX_Signatures_CoachingId_Role already exists - nothing to do.';
GO

/* 3. Check ------------------------------------------------------------------------ */
SELECT i.name AS IndexName, i.is_unique, i.filter_definition
FROM sys.indexes i
WHERE i.object_id = OBJECT_ID(N'cch.Signatures') AND i.name LIKE N'%CoachingId%';

DECLARE @Collation SYSNAME = (SELECT c.collation_name FROM sys.columns c
                              WHERE c.object_id = OBJECT_ID(N'cch.Signatures') AND c.name = N'Role');
PRINT CONCAT(N'cch.Signatures.Role collation: ', @Collation);
IF @Collation LIKE N'%[_]CS[_]%' OR @Collation LIKE N'%[_]BIN%'
    PRINT N'WARNING: Role is case-SENSITIVE, so the index does NOT block ''Employee'' vs ''employee''. The app must normalise Role before saving.';
GO

SET NOEXEC OFF;
GO
