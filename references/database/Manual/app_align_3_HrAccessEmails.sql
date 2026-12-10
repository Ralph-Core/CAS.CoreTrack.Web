/* =============================================================================
   CORETRACK - APP ALIGN 3: app.HrAccessEmails (who counts as HR for SFR3 PEV)
   -----------------------------------------------------------------------------
   Database   : [cas.coretrack]   Schema: app
   Prepared   : 2026-11-26 (Plan 03, Task 2)
   Ralph runs it. Matches: Sql/App_Schema.sql section 7 (DESIGN NOTES note 6).
   Run after  : Manual/app_align_2_EmployeeSystemName.sql
   Needs QUOTED_IDENTIFIER and ANSI_NULLS ON for the filtered index: run with sqlcmd -I
   (the script also sets them).

   Why: BR-PEV-011 / decisions #2, #5, #6. An HR Personnel user sees only SFR3 Performance
   Evaluation records, and only when the caller's work email is in this list. Several emails
   are allowed (decision #6). Nothing else reads the list yet; the service is a later task.

   What it does
     1  Creates app.HrAccessEmails if it is missing.
     2  Creates the filtered unique index UX_HrAccessEmails_Email_Live
          ON app.HrAccessEmails (Email) WHERE IsDeleted = 0
        Serves: "is the signed-in user's email on the live list?" (equality seek on Email) and
        stops the same email being added twice. A removed email (IsDeleted = 1) can be added again.
     3  Seeds HR1@onecoredevit.com, Scope SFR3_PEV, only if no row with that email exists AND
        @SeedDevHrEmail (step 0, at the top) is 1. On production (172.16.254.3) set it to 0 unless
        Ralph confirms who owns that mailbox: a listed email can view every SFR3 evaluation.
     4  Lists the table.

   Email comparison is CASE-INSENSITIVE on purpose: the column carries the explicit collation
   Latin1_General_CI_AS, so the result does not depend on the database default. The server
   compares the signed-in user's email with this column, and 'HR1@OneCoreDevIT.com' must match
   'hr1@onecoredevit.com'. The app still trims the email before saving (the index does not ignore
   leading or trailing spaces).

   Times (ADR 0009): no DB default fills CreatedAt; the application stamps it from
   IDateTimeProvider. The seed uses the Manila expression, never GETDATE().
   Who columns (ADR 0010): CreatedBy / UpdatedBy hold the HRIS employee id; the seed row has NULL
   (not created by a person).

   Re-runnable: every step is guarded; a second run creates and inserts nothing.
   ============================================================================= */

USE [cas.coretrack];
GO

/* 0. Setting - CHECK BEFORE RUNNING ---------------------------------------------- */
-- SEC L2: 1 = seed the dev HR test email HR1@onecoredevit.com in step 3.
DECLARE @SeedDevHrEmail BIT = 1; -- set 0 on production (172.16.254.3) unless Ralph confirms the owner
-- A variable ends at GO; the session context carries the setting to step 3's batch. Step 3 run on its
-- own (no setting in the session) seeds nothing.
EXEC sys.sp_set_session_context @key = N'SeedDevHrEmail', @value = @SeedDevHrEmail;
GO

SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;      -- required for filtered indexes
GO

/* 1. Table ----------------------------------------------------------------------- */
IF OBJECT_ID(N'app.HrAccessEmails', N'U') IS NULL
BEGIN
    CREATE TABLE app.HrAccessEmails
    (
        HrAccessEmailId  INT IDENTITY(1,1) NOT NULL,

        -- Who and for what
        Email            NVARCHAR(320) COLLATE Latin1_General_CI_AS NOT NULL,   -- compared case-insensitively
        Scope            NVARCHAR(50)      NOT NULL,                            -- 'SFR3_PEV' (only value today)

        -- Audit (IsDeleted = removed from the list; ADR 0002)
        IsDeleted        BIT               NOT NULL CONSTRAINT DF_HrAccessEmails_IsDeleted DEFAULT (0),
        CreatedBy        INT               NULL,
        CreatedAt        DATETIME          NOT NULL,                            -- no default: the app stamps it (ADR 0009)
        UpdatedBy        INT               NULL,
        UpdatedAt        DATETIME          NULL,

        CONSTRAINT PK_HrAccessEmails PRIMARY KEY (HrAccessEmailId),
        -- Add a new scope here in the same change that adds the constant in code.
        CONSTRAINT CK_HrAccessEmails_Scope CHECK (Scope IN (N'SFR3_PEV'))
    );
    PRINT N'Created app.HrAccessEmails.';
END
ELSE
    PRINT N'app.HrAccessEmails already exists - nothing to create.';
GO

/* 2. Live-unique email ------------------------------------------------------------ */
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'app.HrAccessEmails')
                                         AND name = N'UX_HrAccessEmails_Email_Live')
BEGIN
    CREATE UNIQUE INDEX UX_HrAccessEmails_Email_Live
        ON app.HrAccessEmails (Email) WHERE IsDeleted = 0;
    PRINT N'Created UX_HrAccessEmails_Email_Live.';
END
GO

/* 3. Seed (only when step 0's @SeedDevHrEmail = 1) ------------------------------- */
IF CAST(SESSION_CONTEXT(N'SeedDevHrEmail') AS BIT) = 1
BEGIN
    INSERT INTO app.HrAccessEmails (Email, Scope, IsDeleted, CreatedBy, CreatedAt)
    SELECT v.Email, v.Scope, 0, NULL, CAST(SYSDATETIMEOFFSET() AT TIME ZONE N'Singapore Standard Time' AS DATETIME)
    FROM (VALUES (N'HR1@onecoredevit.com', N'SFR3_PEV')) AS v (Email, Scope)
    WHERE NOT EXISTS (SELECT 1 FROM app.HrAccessEmails h WHERE h.Email = v.Email);
    PRINT CONCAT(N'Seeded ', @@ROWCOUNT, N' row(s).');
END
ELSE
    PRINT N'@SeedDevHrEmail is not 1 - HR1@onecoredevit.com not seeded.';
GO

/* 4. Check ------------------------------------------------------------------------ */
SELECT HrAccessEmailId, Email, Scope, IsDeleted, CreatedBy, CreatedAt FROM app.HrAccessEmails ORDER BY HrAccessEmailId;
SELECT i.name AS IndexName, i.is_unique, i.filter_definition
FROM sys.indexes i WHERE i.object_id = OBJECT_ID(N'app.HrAccessEmails') AND i.name IS NOT NULL;
GO
