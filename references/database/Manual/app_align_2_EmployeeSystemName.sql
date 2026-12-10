/* =============================================================================
   CORETRACK - APP ALIGN 2: one active roster row per SFR3 system name
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: app
   Prepared   : 2026-11-24 (decided by Claude at Ralph's request, 2026-11-24)
   Ralph runs it. Re-runnable: the index is created only if missing.

   Why
     The SFR3 import (Sfr3 Analytics) finds the employee for each row of the SFR3 file by
     matching the file's name to the ACTIVE app.EmployeeRosters.EmployeeSystemName
     (SFR3_Schema.sql, DESIGN NOTES note 2). If two active roster rows carry the same
     system name, a score can be credited to the wrong employee. This index makes the
     database refuse the second one.

   What it does
     1  Lists active roster rows that already share a system name (same rule as the import:
        trimmed, case-insensitive). If this returns rows, fix them in Team Roster first -
        step 2 is skipped while duplicates exist, so nothing fails half-way.
     2  Creates the filtered unique index
          UX_EmployeeRosters_EmployeeSystemName_Active
          ON app.EmployeeRosters (EmployeeSystemName)
          WHERE IsActive = 1 AND EmployeeSystemName IS NOT NULL
        (NULL = no SFR3 name yet; any number of those is allowed).

   Note: the database collation is case-insensitive, so 'John Doe' and 'JOHN DOE' collide
   in the index, as they do in the import. Leading spaces are not ignored by the index, so
   the Team Roster service (not built yet) must trim the name before saving it.

   After running: add the index to Current/app_tables.sql.
   ============================================================================= */

USE [cas.coretrack];
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;      -- required for filtered indexes
GO

/* 1. Duplicates (must be empty before the index can be created) ----------------- */
SELECT UPPER(LTRIM(RTRIM(r.EmployeeSystemName))) AS SystemName,
       COUNT(*)                                  AS ActiveRows,
       STRING_AGG(CAST(r.EmployeeId AS NVARCHAR(20)), N', ') AS EmployeeIds
FROM app.EmployeeRosters r
WHERE r.IsActive = 1 AND r.EmployeeSystemName IS NOT NULL
GROUP BY UPPER(LTRIM(RTRIM(r.EmployeeSystemName)))
HAVING COUNT(*) > 1;
GO

/* 2. Index (skipped while duplicates exist) ------------------------------------- */
IF NOT EXISTS (SELECT 1 FROM sys.indexes
               WHERE object_id = OBJECT_ID(N'app.EmployeeRosters')
                 AND name = N'UX_EmployeeRosters_EmployeeSystemName_Active')
BEGIN
    IF EXISTS (SELECT 1 FROM app.EmployeeRosters r
               WHERE r.IsActive = 1 AND r.EmployeeSystemName IS NOT NULL
               GROUP BY UPPER(LTRIM(RTRIM(r.EmployeeSystemName)))
               HAVING COUNT(*) > 1)
        PRINT N'Skipped: active roster rows share a system name (see step 1). Fix them, then run again.';
    ELSE
        CREATE UNIQUE INDEX UX_EmployeeRosters_EmployeeSystemName_Active
            ON app.EmployeeRosters (EmployeeSystemName)
            WHERE IsActive = 1 AND EmployeeSystemName IS NOT NULL;
END
GO

/* 3. Check ------------------------------------------------------------------------ */
SELECT i.name AS IndexName, i.is_unique, i.filter_definition
FROM sys.indexes i
WHERE i.object_id = OBJECT_ID(N'app.EmployeeRosters')
  AND i.name = N'UX_EmployeeRosters_EmployeeSystemName_Active';
GO
