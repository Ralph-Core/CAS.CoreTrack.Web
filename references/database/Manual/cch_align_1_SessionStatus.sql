/* =============================================================================
   CORETRACK - CCH ALIGN 1: STATUS ON THE COACHING LOG               2026-11-27
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: cch
   Run after  : Sql/Coaching_Schema.sql (and migration 05 if it has run)
   Matches    : Sql/Coaching_Schema.sql (DESIGN NOTES note 5), Current/cch_tables.sql
   Same design as pev.Evaluations.Status / scr.Scorecards.Status (Plan 04 ruling R1).

   Why: BR-SIG-005 keeps Pending / Completed on the record. cch.Sessions has no Status
   column, so the state would have to be worked out from signatures on every query. The
   column is also the EF concurrency token (a second acknowledgement or an edit after
   signing loses and is answered 409).

   What it does
     1  Adds cch.Sessions.Status as NVARCHAR(50) NULL (so existing rows can be backfilled).
     2  Backfills rows where it is NULL: 'Completed' when the session has an employee
        signature (role compared case-insensitively: migrated roles vary in case),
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
IF COL_LENGTH(N'cch.Sessions', N'Status') IS NULL
    ALTER TABLE cch.Sessions ADD Status NVARCHAR(50) NULL;
GO

/* 2. Backfill (only rows still NULL) ---------------------------------------------- */
-- Dynamic SQL: on a first run the column does not exist yet when this batch is compiled.
DECLARE @Backfilled INT = 0;
EXEC sp_executesql N'
UPDATE s
SET    s.Status = CASE WHEN EXISTS (SELECT 1 FROM cch.Signatures g
                                    WHERE g.CoachingId = s.CoachingId
                                      AND g.Role COLLATE Latin1_General_CI_AS = N''employee'')
                       THEN N''Completed'' ELSE N''Pending'' END
FROM   cch.Sessions s
WHERE  s.Status IS NULL;
SET @n = @@ROWCOUNT;', N'@n INT OUTPUT', @n = @Backfilled OUTPUT;
PRINT CONCAT(N'Backfilled ', @Backfilled, N' session(s).');
GO

/* 3. NOT NULL, default, CHECK ------------------------------------------------------ */
IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'cch.Sessions')
                                       AND name = N'Status' AND is_nullable = 1)
    ALTER TABLE cch.Sessions ALTER COLUMN Status NVARCHAR(50) NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID(N'cch.Sessions')
                                                       AND name = N'DF_Sessions_Status')
    ALTER TABLE cch.Sessions ADD CONSTRAINT DF_Sessions_Status DEFAULT (N'Pending') FOR Status;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID(N'cch.Sessions')
                                                     AND name = N'CK_Sessions_Status')
    ALTER TABLE cch.Sessions ADD CONSTRAINT CK_Sessions_Status
        CHECK (Status = N'Completed' OR Status = N'Pending');
GO

/* 4. Check ------------------------------------------------------------------------ */
SELECT Status, IsDeleted, COUNT(*) AS Sessions
FROM cch.Sessions GROUP BY Status, IsDeleted ORDER BY Status, IsDeleted;
GO
