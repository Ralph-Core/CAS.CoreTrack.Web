-- CORE AGILE SYSTEM: create the client/tenant application database.
-- Idempotent. Safe to re-run.
--
-- This is the ONE script in this repository that issues CREATE DATABASE, and the one
-- script that must NOT be run with `sqlcmd -d <database>` against the database it is
-- creating -- that database does not exist yet. Connect to `master` instead:
--
--     sqlcmd -S <server> -d master -I -v DbName="<database>" -i db/000_create_database.sql
--
-- It creates ONLY the empty database. The tables inside it come from db/seed/, which
-- is run afterwards against the new database -- see db/bootstrap.ps1, which does both
-- halves in the right order, or "Database setup" in README.md for the manual sequence.
--
-- SCOPE: this creates the CLIENT/TENANT application database (the one the
-- `System_Template` connection name resolves to). It does NOT create the
-- super-application database that holds `database_connections`; that database is the
-- super application's responsibility and this template neither creates nor manages it.

SET NOCOUNT ON;

-- $(DbName) is a sqlcmd variable, supplied with -v DbName="...". It is deliberately
-- NOT defaulted: silently creating a database under a guessed name on whichever server
-- the caller happened to point at is worse than refusing to run. Omitting -v is already
-- fatal -- sqlcmd aborts on an undefined variable before this script reaches SQL Server
-- -- so the only case left to catch here is an explicitly empty value.
IF LTRIM(RTRIM(N'$(DbName)')) = N''
BEGIN
    RAISERROR('DbName is required and must not be blank. Re-run with:  sqlcmd -S <server> -d master -I -v DbName="<database>" -i db/000_create_database.sql', 16, 1);
    SET NOEXEC ON;
END
GO

-- QUOTENAME defends the identifier: a database name is an identifier, so it cannot be
-- parameterised and must be concatenated -- which makes escaping the only protection.
DECLARE @db  SYSNAME = N'$(DbName)';
DECLARE @sql NVARCHAR(MAX);

IF DB_ID(@db) IS NULL
BEGIN
    SET @sql = N'CREATE DATABASE ' + QUOTENAME(@db) + N';';
    EXEC sys.sp_executesql @sql;
    PRINT 'Created database ' + QUOTENAME(@db) + '.';
END
ELSE
BEGIN
    PRINT 'Database ' + QUOTENAME(@db) + ' already exists -- left untouched.';
END
GO

-- READ_COMMITTED_SNAPSHOT keeps readers from blocking on writers, which is what the
-- list endpoints do constantly. ALTER is skipped when already ON: setting it requires
-- exclusive access and would otherwise block behind any open session on a live database.
DECLARE @db  SYSNAME = N'$(DbName)';
DECLARE @sql NVARCHAR(MAX);

IF EXISTS (SELECT 1 FROM sys.databases WHERE name = @db AND is_read_committed_snapshot_on = 0)
BEGIN
    SET @sql = N'ALTER DATABASE ' + QUOTENAME(@db) + N' SET READ_COMMITTED_SNAPSHOT ON WITH ROLLBACK IMMEDIATE;';
    EXEC sys.sp_executesql @sql;
    PRINT 'READ_COMMITTED_SNAPSHOT set ON.';
END
GO

SET NOEXEC OFF;
