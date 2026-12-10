/* =============================================================================
   CORETRACK - DATA MIGRATION: SETUP (run once, before any module migration)
   -----------------------------------------------------------------------------
   Target     : [cas.coretrack]  (new system)
   Source     : [cas.ops_portal] (old Ops Portal database) on ANOTHER server,
                reached through a linked server
   Prepared   : 2026-11-17

   What it does
     Creates schema [old] in cas.coretrack with one SYNONYM per old table/view,
     e.g.  old.coaching_sessions  ->  [<LinkedServer>].[cas.ops_portal].[dbo].[coaching_sessions]
     Every module migration script reads ONLY from old.<table>, so the linked
     server name lives in one place: @Source below.

   BEFORE YOU RUN
     1. Ask your DBA for (or create) a linked server on the cas.coretrack server
        that points to the old server, with read access to [cas.ops_portal].
        Test it:  SELECT TOP 1 * FROM [<LinkedServer>].[cas.ops_portal].[dbo].[user_access_types];
     2. Put the linked server name in @Source below (keep the brackets).

   If you later restore a copy of cas.ops_portal on the SAME server instead,
   set @Source = N'[cas.ops_portal].[dbo]' and run this script again; no module
   script has to change.

   Not included: tables of [cas.super_application] (application_settings,
   client_informations, core_system_access, core_systems, database_connections,
   login_credentials, user_types) - they belong to the super application, not
   the Ops Portal.

   After the whole migration is finished and verified, the [old] schema can be
   dropped (block at the end, commented out).
   ============================================================================= */

USE [cas.coretrack];
GO

SET NOCOUNT ON;
GO

IF SCHEMA_ID(N'old') IS NULL
    EXEC (N'CREATE SCHEMA old AUTHORIZATION dbo;');
GO

/* -----------------------------------------------------------------------------
   >>> EDIT THIS LINE <<<   linked server + old database + schema, all bracketed
   ----------------------------------------------------------------------------- */
DECLARE @Source NVARCHAR(400) = N'[OLD_SERVER_LINK].[cas.ops_portal].[dbo]';

-- Every old table and view the module migrations read
DECLARE @Objects TABLE (Seq INT IDENTITY(1,1), ObjectName SYSNAME);
INSERT INTO @Objects (ObjectName) VALUES
    -- app (general)
    (N'user_access_types'), (N'permissions'), (N'user_access_type_permissions'), (N'user_access'),
    (N'system_menus'), (N'saved_signatures'), (N'roster_teams'), (N'employee_rosters'),
    -- (permission_denial_logs is not carried over - see 01_App_Migration.sql)
    -- coaching
    (N'coaching_sessions'), (N'coaching_signatures'), (N'coaching_templates'),
    -- scorecard
    (N'scorecards'), (N'scorecard_signatures'),
    -- performance evaluation
    (N'performance_evaluation_templates'), (N'performance_evaluation_sections'), (N'performance_evaluation_criteria'),
    (N'performance_evaluation_rating_scales'), (N'performance_evaluations'), (N'performance_evaluation_response'),
    (N'performance_evaluation_signature'),
    -- policy
    (N'policy_document_templates'), (N'policy_document_permissions'), (N'policy_employee_acknowledgments'),
    (N'policy_management_signatures'), (N'policy_employee_admin_signatures'),
    -- ops violation report
    (N'ovr_violation_types'), (N'ovr_offense_levels'), (N'ovr_violation_offense_level_map'), (N'ovr_offense_items'),
    (N'ovr_sanction_type'), (N'ovr_violation_offense_level_sanction_map'), (N'ovr_offense_item_sanction_map'),
    (N'ovr_templates'), (N'ovr_violation_reports'), (N'ovr_violation_records'), (N'ovr_offense_records'),
    (N'ovr_sanction_records'), (N'ovr_signatures'),
    -- pip
    (N'pip_status'), (N'pip_review_objectives'), (N'pip_templates'), (N'pip_sessions'), (N'pip_issues'),
    (N'pip_signatures'), (N'pip_weekly_checkin_logs'), (N'pip_review_objective_records'),
    -- trainee attendance / evr
    (N'evr_rule_sets'), (N'evr_rule_levels'), (N'evr_detection_runs'), (N'evr_trainee_enrolments'),
    (N'evr_trainee_statuses'), (N'evr_trainee_remarks'), (N'evr_occurrences'), (N'evr_level_events'),
    (N'evr_reports'), (N'evr_signing_requests'), (N'evr_report_signatures'), (N'evr_report_notes'),
    (N'evr_certification_summaries'), (N'evr_histories'),
    -- sfr3
    (N'sfr3_performance_metrics'), (N'sfr3_scorecard_aggregate'), (N'sfr3_system_details'),
    -- old views used for names / snapshots (they read HRIS on the old server)
    (N'vw_evr_trainee_employees'), (N'vw_operation_employees'), (N'vw_staffings');

DECLARE @Seq INT = 1, @Max INT = (SELECT MAX(Seq) FROM @Objects), @Name SYSNAME, @Sql NVARCHAR(MAX);
WHILE @Seq <= @Max
BEGIN
    SELECT @Name = ObjectName FROM @Objects WHERE Seq = @Seq;

    IF OBJECT_ID(N'old.' + QUOTENAME(@Name), N'SN') IS NOT NULL
    BEGIN
        SET @Sql = N'DROP SYNONYM old.' + QUOTENAME(@Name) + N';';
        EXEC (@Sql);
    END

    SET @Sql = N'CREATE SYNONYM old.' + QUOTENAME(@Name) + N' FOR ' + @Source + N'.' + QUOTENAME(@Name) + N';';
    EXEC (@Sql);
    SET @Seq += 1;
END
PRINT CONCAT(N'Created ', @Max, N' synonyms in schema [old] pointing to ', @Source);
GO

-- Connectivity test (a synonym is not checked until it is used)
BEGIN TRY
    DECLARE @Probe INT = (SELECT COUNT(*) FROM old.user_access_types);
    PRINT CONCAT(N'Linked server OK - old.user_access_types has ', @Probe, N' row(s).');
END TRY
BEGIN CATCH
    PRINT N'Could not read old.user_access_types: ' + ERROR_MESSAGE();
    PRINT N'Check @Source and the linked server, then run this script again.';
END CATCH;
GO


/* =============================================================================
   CLEAN-UP AFTER THE WHOLE MIGRATION (commented out on purpose)
   ============================================================================= */
/*
DECLARE @Sql NVARCHAR(MAX) = N'';
SELECT @Sql += N'DROP SYNONYM old.' + QUOTENAME(name) + N';' + CHAR(10)
FROM sys.synonyms WHERE schema_id = SCHEMA_ID(N'old');
EXEC (@Sql);
DROP SCHEMA old;
GO
*/
