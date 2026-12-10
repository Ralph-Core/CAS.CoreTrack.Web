/* =============================================================================
   CORETRACK - PEV ALIGN 2: ONE SIGNATURE PER ROLE PER EVALUATION     2026-11-26
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: pev
   Run after  : Manual/pev_align_1_Sfr3CardFlags.sql
   Matches    : Sql/Performance_Evaluation_Schema.sql (DESIGN NOTES note 8)
   Same design as Manual/scr_align_2_SignatureRoleUnique.sql, with one difference:
   pev.Signatures has NO IsDeleted column (Current/pev_tables.sql), so every row is live and
   the unique index is NOT filtered. (A signature is never soft-deleted in this module;
   ISignature.IsDeleted defaults to false for such tables.)

   Why: BR-SIG-006 and design 6.4 promise "one signature per role per record (DB unique)".
   The deployed pev.Signatures has only IX_Signatures_EvaluationId, so two rows for the same
   evaluation and role are possible (and the old portal data may contain some).

   What it does
     1  Lists duplicates per (EvaluationId, Role), compared CASE-INSENSITIVELY
        (migrated roles vary in case: 'Employee' and 'employee').
        If any exist it lists them and STOPS - nothing is created.
        It never deletes or updates data. Resolve by hand, keeping the signature that was
        really signed, then run it again. A commented-out helper below shows how to delete the
        later duplicates; it is NOT run.
     2  Creates the unique index
          UX_Signatures_EvaluationId_Role ON pev.Signatures (EvaluationId, Role)
        Serves: "does this evaluation already have a signature for this role?" on sign, and
        keeps the DB the last line of defence against a double-click race.
        The existing IX_Signatures_EvaluationId is left in place.
     3  Lists the result and the Role collation.

   CASE: the index is as case-insensitive as the Role column's collation. The script prints
   that collation. Case-insensitive ('_CI_') = 'Employee' and 'employee' collide in the index.
   Case-sensitive or binary = it would NOT block them; the script then prints a WARNING, and
   the app must normalise Role (lower-case) before saving.

   Run with sqlcmd -I (QUOTED_IDENTIFIER ON; the script also sets it).
   Re-runnable: if the index exists, steps 1 and 2 do nothing.
   EF follow-up (done in the code on this branch): PevSignatureConfiguration maps
     HasIndex(e => new { e.EvaluationId, e.Role }).IsUnique().HasDatabaseName("UX_Signatures_EvaluationId_Role")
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
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'pev.Signatures')
                                         AND name = N'UX_Signatures_EvaluationId_Role')
AND EXISTS (SELECT 1 FROM pev.Signatures
            GROUP BY EvaluationId, Role COLLATE Latin1_General_CI_AS
            HAVING COUNT(*) > 1)
BEGIN
    DECLARE @Groups INT =
        (SELECT COUNT(*) FROM (SELECT 1 AS x FROM pev.Signatures
                               GROUP BY EvaluationId, Role COLLATE Latin1_General_CI_AS
                               HAVING COUNT(*) > 1) g);
    PRINT CONCAT(N'STOPPED: ', @Groups, N' evaluation/role group(s) have more than one signature. '
               , N'Resolve by hand (nothing was changed), then run this script again.');

    -- every offending row, oldest signature first
    SELECT s.EvaluationId, s.EvaluationSignatureId, s.Role, s.SignedByEmployeeId, s.SignedAt
    FROM pev.Signatures s
    WHERE EXISTS (SELECT 1 FROM pev.Signatures d
                  WHERE d.EvaluationId = s.EvaluationId
                    AND d.Role COLLATE Latin1_General_CI_AS = s.Role COLLATE Latin1_General_CI_AS
                    AND d.EvaluationSignatureId <> s.EvaluationSignatureId)
    ORDER BY s.EvaluationId, s.Role COLLATE Latin1_General_CI_AS, s.SignedAt, s.EvaluationSignatureId;

    /* Optional, by hand, after reviewing the list above - keeps the EARLIEST signature per role:
    DELETE s
    FROM pev.Signatures s
    WHERE EXISTS (SELECT 1 FROM pev.Signatures k
                  WHERE k.EvaluationId = s.EvaluationId
                    AND k.Role COLLATE Latin1_General_CI_AS = s.Role COLLATE Latin1_General_CI_AS
                    AND (k.SignedAt < s.SignedAt OR (k.SignedAt = s.SignedAt AND k.EvaluationSignatureId < s.EvaluationSignatureId)));
    */

    SET NOEXEC ON;     -- later batches are skipped; the last batch turns it off again
END
GO

/* 2. Unique index ---------------------------------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'pev.Signatures')
                                         AND name = N'UX_Signatures_EvaluationId_Role')
BEGIN
    CREATE UNIQUE INDEX UX_Signatures_EvaluationId_Role
        ON pev.Signatures (EvaluationId, Role);
    PRINT N'Created UX_Signatures_EvaluationId_Role.';
END
ELSE
    PRINT N'UX_Signatures_EvaluationId_Role already exists - nothing to do.';
GO

/* 3. Check ------------------------------------------------------------------------ */
SELECT i.name AS IndexName, i.is_unique, i.filter_definition
FROM sys.indexes i
WHERE i.object_id = OBJECT_ID(N'pev.Signatures') AND i.name LIKE N'%EvaluationId%';

DECLARE @Collation SYSNAME = (SELECT c.collation_name FROM sys.columns c
                              WHERE c.object_id = OBJECT_ID(N'pev.Signatures') AND c.name = N'Role');
PRINT CONCAT(N'pev.Signatures.Role collation: ', @Collation);
IF @Collation LIKE N'%[_]CS[_]%' OR @Collation LIKE N'%[_]BIN%'
    PRINT N'WARNING: Role is case-SENSITIVE, so the index does NOT block ''Employee'' vs ''employee''. The app must normalise Role before saving.';
GO

SET NOEXEC OFF;
GO
