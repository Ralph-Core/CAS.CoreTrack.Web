/* =============================================================================
   CORETRACK - PIP ALIGN 1: STATUS ON THE PIP                        2026-11-27
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: pip
   Run after  : Sql/PIP_Schema.sql (and migration 03 if it has run)
   Matches    : Sql/PIP_Schema.sql (DESIGN NOTES note 7), Current/pip_tables.sql
   Same design as cch.Sessions.Status / pev.Evaluations.Status (Plan 05 ruling R1).

   Why: BR-SIG-005 keeps Pending / Completed on the record. pip.Sessions.StatusId is NOT
   that status: it is the "status chosen on the form", which the old form never sends
   (always NULL for PIPs made in the UI). It stays, read-only and unused.

   What it does
     1  Adds pip.Sessions.Status as NVARCHAR(50) NULL (so existing rows can be backfilled).
     2  Backfills rows where it is NULL (BR-PIP-004, the old dashboard rule): 'Completed'
        when the PIP has an 'Employee' row in pip.Signatures AND no live
        (IsDeleted = 0) check-in lacks an 'Employee' row in pip.WeeklyCheckInSignatures;
        otherwise 'Pending'.
     3  Makes it NOT NULL, adds DF_Sessions_Status DEFAULT N'Pending' and
        CK_Sessions_Status CHECK (Pending | Completed). The app always sets Status itself
        (the default only protects hand-made inserts).
     4  Lists the result.

   Re-runnable: every step is guarded; a second run changes 0 rows.
   Never deletes data.
   ============================================================================= */

USE [cas.coretrack];
GO

/* 1. Column (NULL first) -------------------------------------------------------- */
IF COL_LENGTH(N'pip.Sessions', N'Status') IS NULL
    ALTER TABLE pip.Sessions ADD Status NVARCHAR(50) NULL;
GO

/* 2. Backfill (only rows still NULL) ---------------------------------------------- */
-- Dynamic SQL: on a first run the column does not exist yet when this batch is compiled.
DECLARE @Backfilled INT = 0;
EXEC sp_executesql N'
UPDATE s
SET    s.Status = CASE WHEN EXISTS (SELECT 1 FROM pip.Signatures g
                                    WHERE g.SessionId = s.SessionId AND g.Role = N''Employee'')
                        AND NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInLogs c
                                        WHERE c.SessionId = s.SessionId AND c.IsDeleted = 0
                                          AND NOT EXISTS (SELECT 1 FROM pip.WeeklyCheckInSignatures cs
                                                          WHERE cs.WeeklyCheckInId = c.WeeklyCheckInId
                                                            AND cs.Role = N''Employee''))
                       THEN N''Completed'' ELSE N''Pending'' END
FROM   pip.Sessions s
WHERE  s.Status IS NULL;
SET @n = @@ROWCOUNT;', N'@n INT OUTPUT', @n = @Backfilled OUTPUT;
PRINT CONCAT(N'Backfilled ', @Backfilled, N' PIP(s).');
GO

/* 3. NOT NULL, default, CHECK ------------------------------------------------------ */
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'pip.Sessions')
                                       AND name = N'Status' AND is_nullable = 1)
    ALTER TABLE pip.Sessions ALTER COLUMN Status NVARCHAR(50) NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID(N'pip.Sessions')
                                                       AND name = N'DF_Sessions_Status')
    ALTER TABLE pip.Sessions ADD CONSTRAINT DF_Sessions_Status DEFAULT (N'Pending') FOR Status;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'pip.Sessions')
                                                     AND name = N'CK_Sessions_Status')
    ALTER TABLE pip.Sessions ADD CONSTRAINT CK_Sessions_Status
        CHECK (Status = N'Completed' OR Status = N'Pending');
GO

/* 4. Check ------------------------------------------------------------------------ */
SELECT Status, IsDeleted, COUNT(*) AS Sessions
FROM pip.Sessions GROUP BY Status, IsDeleted ORDER BY Status, IsDeleted;
GO
