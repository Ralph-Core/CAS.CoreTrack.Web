/* =============================================================================
   ovr_check_01_MigratedReports.sql   (READ ONLY - SELECT statements only, no writes)
   -----------------------------------------------------------------------------
   Plan 07 (OVR) spot check of 5 migrated reports, after 02_OVR_Migration.sql.
   Run on dev (172.16.254.4) in SSMS.

   Needs the old.* synonyms created by 00_Migration_Setup.sql (they point at
   cas.ops_portal.dbo). If old.ovr_violation_reports does not exist, delete the
   o./os./ot./oi. joins and columns and compare against the old portal by hand.

   Expected:
     Query 1  NameMatch = OK on all 5 rows.
              StoredStatus = ExpectedStatus on all 5 rows (BR-OVR-004: Completed
              only when BOTH an Employee and a Supervisor signature exist).
              OldSigRoles lists the same roles as HasEmployeeSig / HasSupervisorSig.
     Query 2  SnapVsOld = OK on every row; SnapVsCurrent = 'same' (a 'renamed since'
              row only if someone edited the setup lists - that proves BR-OVR-005).
              No NULL in the Snapshot column (a NULL would be a bug).
   If the Pending picks all have 0 signatures, also run:
     SELECT ReportId FROM ovr.Signatures GROUP BY ReportId HAVING COUNT(*) = 1;
   and re-check one of those reports by hand.
   ============================================================================= */
USE [cas.coretrack];
SET NOCOUNT ON;

-- Pick 5: up to 3 Completed and 2 Pending (newest first), only reports that have at least one violation tick.
DROP TABLE IF EXISTS #Pick;
SELECT ReportId, Status INTO #Pick FROM (
    SELECT TOP (3) h.ReportId, h.Status FROM ovr.ViolationReports h
    WHERE h.Status = N'Completed' AND EXISTS (SELECT 1 FROM ovr.ViolationRecords v WHERE v.ReportId = h.ReportId)
    ORDER BY h.ReportId DESC
) c
UNION ALL
SELECT ReportId, Status FROM (
    SELECT TOP (2) h.ReportId, h.Status FROM ovr.ViolationReports h
    WHERE h.Status = N'Pending' AND EXISTS (SELECT 1 FROM ovr.ViolationRecords v WHERE v.ReportId = h.ReportId)
    ORDER BY h.ReportId DESC
) p;

-- 1) Header: names and Status against the two signatures (and the old report / old signatures)
SELECT r.ReportId, r.EmployeeFullName AS NewName, o.employee_fullname AS OldName,
 NameMatch = CASE WHEN r.EmployeeFullName = o.employee_fullname THEN 'OK' ELSE 'DIFF' END,
 r.Status AS StoredStatus,
 HasEmployeeSig   = CASE WHEN EXISTS (SELECT 1 FROM ovr.Signatures s WHERE s.ReportId = r.ReportId AND s.Role = N'Employee')   THEN 1 ELSE 0 END,
 HasSupervisorSig = CASE WHEN EXISTS (SELECT 1 FROM ovr.Signatures s WHERE s.ReportId = r.ReportId AND s.Role = N'Supervisor') THEN 1 ELSE 0 END,
 ExpectedStatus   = CASE WHEN EXISTS (SELECT 1 FROM ovr.Signatures s WHERE s.ReportId = r.ReportId AND s.Role = N'Employee')
                          AND EXISTS (SELECT 1 FROM ovr.Signatures s WHERE s.ReportId = r.ReportId AND s.Role = N'Supervisor')
                         THEN N'Completed' ELSE N'Pending' END,
 OldSigRoles = (SELECT STRING_AGG(LOWER(LTRIM(RTRIM(os.role))), ',') FROM old.ovr_signatures os WHERE os.ovr_id = r.ReportId)
FROM ovr.ViolationReports r
JOIN #Pick p ON p.ReportId = r.ReportId
LEFT JOIN old.ovr_violation_reports o ON o.ovr_id = r.ReportId
ORDER BY r.ReportId;

-- 2) Violation snapshots: saved name vs current setup name vs old setup name
SELECT v.ReportId, N'Violation' AS Kind, v.ViolationName AS Snapshot, t.ViolationName AS CurrentSetup, ot.violation_name AS OldSetup,
 SnapVsOld = CASE WHEN v.ViolationName = LTRIM(RTRIM(ot.violation_name)) THEN 'OK' ELSE 'DIFF' END,
 SnapVsCurrent = CASE WHEN v.ViolationName = t.ViolationName THEN 'same' ELSE 'renamed since' END
FROM ovr.ViolationRecords v JOIN #Pick p ON p.ReportId = v.ReportId
LEFT JOIN ovr.ViolationTypes t ON t.ViolationTypeId = v.ViolationTypeId
LEFT JOIN old.ovr_violation_types ot ON ot.violation_type_id = v.ViolationTypeId
UNION ALL
-- 3) Policy violation (offense) snapshots, with the level name
SELECT x.ReportId, N'Offense ' + ISNULL(x.OffenseLevelName, N'(no level)'), x.OffenseName, i.OffenseName, oi.offense_name,
 CASE WHEN x.OffenseName = LTRIM(RTRIM(oi.offense_name)) THEN 'OK' ELSE 'DIFF' END,
 CASE WHEN x.OffenseName = i.OffenseName THEN 'same' ELSE 'renamed since' END
FROM ovr.OffenseRecords x JOIN #Pick p ON p.ReportId = x.ReportId
LEFT JOIN ovr.OffenseItems i ON i.OffenseItemId = x.OffenseItemId
LEFT JOIN old.ovr_offense_items oi ON oi.offense_item_id = x.OffenseItemId
UNION ALL
-- 4) Sanction snapshots
SELECT s.ReportId, N'Sanction', s.SanctionName, t.SanctionName, ot.sanction_name,
 CASE WHEN s.SanctionName = LTRIM(RTRIM(ot.sanction_name)) THEN 'OK' ELSE 'DIFF' END,
 CASE WHEN s.SanctionName = t.SanctionName THEN 'same' ELSE 'renamed since' END
FROM ovr.SanctionRecords s JOIN #Pick p ON p.ReportId = s.ReportId
LEFT JOIN ovr.SanctionTypes t ON t.SanctionTypeId = s.SanctionTypeId
LEFT JOIN old.ovr_sanction_type ot ON ot.sanction_type_id = s.SanctionTypeId
ORDER BY ReportId, Kind;

DROP TABLE #Pick;
