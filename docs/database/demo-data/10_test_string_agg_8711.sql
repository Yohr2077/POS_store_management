/*
    BaoMart - Msg 8711 isolation test (Task 8.6.10, guard revised in Task 8.6.10.1)   NO TABLE WRITES, TEST ONLY

    Purpose
      Find out which statement shape raises
        Msg 8711 "Multiple ordered aggregate functions in the same scope have mutually incompatible orderings."
      on this SQL Server 2022 instance. The fingerprint statements of 01/02 are reproduced on in-memory data.

    What this file does
      - Every test uses its own table variable (@M) with the same column definitions as
        dbo.__EFMigrationsHistory (MigrationId nvarchar(150) PRIMARY KEY, ProductVersion nvarchar(32),
        database collation SQL_Latin1_General_CP1_CI_AS) plus a uniqueidentifier column like Users.UserId.
      - It never reads or writes a real table, never opens a transaction, uses no dynamic SQL, no DDL,
        and changes no session mode such as NOEXEC, PARSEONLY or FMTONLY.
        The only INSERTs go into the batch-local table variable @M.

    Where to run
      Database BaoMart_DemoData_Test (or tempdb), login BaoMartApp. Never BaoMart, never sa or another sysadmin.

    How the guard stops the run, and its limits
      In SSMS, every batch between two GO lines is sent separately. An error in one batch, including THROW
      or RETURN, ends only that batch; SSMS still sends every later batch. Plain T-SQL cannot stop the rest
      of the file without sysadmin rights (a severity 20+ error), which this login must not have.
      The stop therefore uses the client, not T-SQL:
        - The file must run in SQLCMD mode (SSMS: Query > SQLCMD Mode) or with sqlcmd.exe.
        - The client directive "on error exit" is active only for the guard batch. The guard checks the
          database (exactly BaoMart_DemoData_Test or tempdb, binary comparison), the login
          (ORIGINAL_LOGIN() exactly BaoMartApp), that the login is not sysadmin, and that SQLCMD mode is on.
          If any check fails, the guard raises an error and the client ends the whole script: no test runs.
        - After the guard, the directive is switched to "on error ignore", so the expected Msg 8711 errors
          of the tests do not stop the remaining tests.
      Limits (check manually before every run):
        - Without SQLCMD mode, the directive lines are sent as T-SQL and fail with "Incorrect syntax near ':'",
          and the guard cannot stop the later batches. The guard then reports that the run is not valid.
          The tests still only use table variables, so nothing is written even then.
        - If you execute only a selected part of the file, the guard is not part of that selection.
        - Confirm in the SSMS status bar or connection dialog that you are connected as BaoMartApp to
          BaoMart_DemoData_Test before pressing Execute.

    How to read the result (Messages tab in SSMS, or the sqlcmd output file)
      "GUARD OK ..." must be the first line after the guard. Each test then has two batches: a header batch
      that prints "=== Txx ..." and the test batch itself.
        "Txx RESULT: OK"                      -> the statement compiled and ran.
        "Txx RESULT: RUNTIME ERROR Msg ..."   -> runtime error, caught by TRY/CATCH.
        header followed directly by "Msg 8711" and no "Txx RESULT" line
                                              -> compile-time error. TRY/CATCH cannot catch an error that
                                                 stops the whole batch from compiling, so nothing in that
                                                 batch ran (not even the INSERT into @M). The run continues
                                                 with the next batch ("on error ignore").

    Run
      SSMS: connect as BaoMartApp to BaoMart_DemoData_Test, enable Query > SQLCMD Mode, open this file,
            Execute, read the Messages tab.
      sqlcmd (SQLCMD mode is always on; do NOT add -b, the file controls error handling itself):
        sqlcmd -S localhost,1432 -d BaoMart_DemoData_Test -U BaoMartApp -C -I -f 65001 -i 10_test_string_agg_8711.sql -o 10_test_string_agg_8711.log
*/
:setvar SQLCMD_MODE_ACTIVE "YES"
:on error exit
GO

SET NOCOUNT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
GO

/* ---------- Guard batch (runs under "on error exit": any error here ends the whole script) ---------- */
DECLARE @GuardProblems nvarchar(2000) = N'';

-- The literal below is replaced by the client only in SQLCMD mode; otherwise it stays unreplaced.
IF N'$(SQLCMD_MODE_ACTIVE)' <> N'YES'
    SET @GuardProblems = @GuardProblems + N' SQLCMD mode is off (the guard cannot stop the following batches; the run is NOT valid).';

IF DB_NAME() IS NULL
   OR DB_NAME() COLLATE Latin1_General_100_BIN2 NOT IN (N'BaoMart_DemoData_Test' COLLATE Latin1_General_100_BIN2,
                                                        N'tempdb' COLLATE Latin1_General_100_BIN2)
    SET @GuardProblems = @GuardProblems + N' Database is ' + COALESCE(DB_NAME(), N'(null)') + N', expected BaoMart_DemoData_Test or tempdb.';

IF ORIGINAL_LOGIN() IS NULL
   OR ORIGINAL_LOGIN() COLLATE Latin1_General_100_BIN2 <> N'BaoMartApp' COLLATE Latin1_General_100_BIN2
    SET @GuardProblems = @GuardProblems + N' Login is ' + COALESCE(ORIGINAL_LOGIN(), N'(null)') + N', expected BaoMartApp.';

IF COALESCE(IS_SRVROLEMEMBER('sysadmin'), 1) <> 0
    SET @GuardProblems = @GuardProblems + N' The login is (or may be) a sysadmin; use BaoMartApp.';

IF @GuardProblems <> N''
BEGIN
    PRINT N'GUARD FAILED:' + @GuardProblems;
    PRINT N'In SQLCMD mode the script ends here and no test runs. Without SQLCMD mode, cancel the execution now and ignore all later output.';
    THROW 56110, N'GUARD FAILED: wrong environment for 10_test_string_agg_8711.sql. See the message above.', 1;
END;

-- PRINT does not accept subqueries (Msg 1046), so the compatibility level is read into a variable first.
DECLARE @CompatibilityLevel tinyint = (SELECT compatibility_level FROM sys.databases WHERE name = DB_NAME());
PRINT CONCAT(N'GUARD OK: database=', DB_NAME(), N', login=', ORIGINAL_LOGIN(), N', sysadmin=', IS_SRVROLEMEMBER('sysadmin'), N', SQLCMD mode=on');
PRINT CONCAT(N'Server: ', REPLACE(LEFT(@@VERSION, CHARINDEX(CHAR(10), @@VERSION + CHAR(10)) - 1), CHAR(13), N''),
             N' | compatibility level=', @CompatibilityLevel);
GO

/* From here on, errors must not end the script: several tests are expected to raise Msg 8711. */
:on error ignore
GO

/* =====================================================================================================
   T01  One STRING_AGG WITHIN GROUP, ORDER BY a plain nvarchar column. Nothing else in the SELECT.
   Expected: OK.
   ===================================================================================================== */
PRINT N'=== T01: one STRING_AGG, ORDER BY plain nvarchar column';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
BEGIN TRY
    SELECT STRING_AGG(m.MigrationId, N',') WITHIN GROUP (ORDER BY m.MigrationId) AS T01
    FROM @M m;
    PRINT N'T01 RESULT: OK';
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T01 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* =====================================================================================================
   T02  One STRING_AGG WITHIN GROUP, ORDER BY column COLLATE Latin1_General_100_BIN2. Nothing else.
   This is the sort key that Task 8.6.9 suspected.
   Expected: unknown (this is what the test decides).
   ===================================================================================================== */
PRINT N'=== T02: one STRING_AGG, ORDER BY column COLLATE Latin1_General_100_BIN2';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
BEGIN TRY
    SELECT STRING_AGG(m.MigrationId, N',') WITHIN GROUP (ORDER BY m.MigrationId COLLATE Latin1_General_100_BIN2) AS T02
    FROM @M m;
    PRINT N'T02 RESULT: OK';
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T02 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* =====================================================================================================
   T03  COUNT_BIG(*) and one STRING_AGG WITHIN GROUP (ORDER BY plain column) in the same SELECT.
   Expected: OK (COUNT_BIG is not an ordered aggregate).
   ===================================================================================================== */
PRINT N'=== T03: COUNT_BIG(*) + one STRING_AGG, ORDER BY plain nvarchar column';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
BEGIN TRY
    SELECT COUNT_BIG(*) AS RowCnt,
           STRING_AGG(m.MigrationId, N',') WITHIN GROUP (ORDER BY m.MigrationId) AS T03
    FROM @M m;
    PRINT N'T03 RESULT: OK';
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T03 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* =====================================================================================================
   T04  Two STRING_AGG WITHIN GROUP in the same SELECT with different ORDER BY.
   Expected: Msg 8711 (the documented case of the message).
   ===================================================================================================== */
PRINT N'=== T04: two STRING_AGG in one SELECT, different ORDER BY (MigrationId vs RowGuid)';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
BEGIN TRY
    SELECT STRING_AGG(m.MigrationId, N',') WITHIN GROUP (ORDER BY m.MigrationId) AS ByMigrationId,
           STRING_AGG(m.MigrationId, N',') WITHIN GROUP (ORDER BY m.RowGuid) AS ByRowGuid
    FROM @M m;
    PRINT N'T04 RESULT: OK';
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T04 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* =====================================================================================================
   T05  COUNT_BIG(*) and one STRING_AGG WITHIN GROUP (ORDER BY column COLLATE ...) in the same SELECT.
   Minimal form of the statement reported at line 486 after Task 8.6.8.
   Expected: unknown.
   ===================================================================================================== */
PRINT N'=== T05: COUNT_BIG(*) + one STRING_AGG, ORDER BY column COLLATE Latin1_General_100_BIN2';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
BEGIN TRY
    SELECT COUNT_BIG(*) AS RowCnt,
           STRING_AGG(m.MigrationId, N',') WITHIN GROUP (ORDER BY m.MigrationId COLLATE Latin1_General_100_BIN2) AS T05
    FROM @M m;
    PRINT N'T05 RESULT: OK';
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T05 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* =====================================================================================================
   T06  Exact shape of the statement reported at line 486 (01 after Task 8.6.8): variable assignment,
        COUNT_BIG(*), HASHBYTES/COALESCE/STRING_AGG(CONVERT(nvarchar(max), CONCAT(...)), NCHAR(10)),
        ORDER BY MigrationId COLLATE Latin1_General_100_BIN2.
   Expected: unknown. If T06 fails and T05 passes, the cause is in the expression, not in the sort key alone.
   ===================================================================================================== */
PRINT N'=== T06: exact 8.6.8 fingerprint statement shape (COUNT_BIG + STRING_AGG ... ORDER BY ... COLLATE)';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
DECLARE @FpMigrationsRows bigint, @FpMigrationsSha256 char(64);
BEGIN TRY
    SELECT @FpMigrationsRows = COUNT_BIG(*),
           @FpMigrationsSha256 = CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE(STRING_AGG(CONVERT(nvarchar(max),
               CONCAT(DATALENGTH(h.MigrationId), N':', h.MigrationId, N'|', DATALENGTH(h.ProductVersion), N':', h.ProductVersion)), NCHAR(10))
               WITHIN GROUP (ORDER BY h.MigrationId COLLATE Latin1_General_100_BIN2), N'')), 2)
    FROM @M h;
    PRINT CONCAT(N'T06 RESULT: OK rows=', @FpMigrationsRows, N' sha256=', @FpMigrationsSha256);
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T06 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* =====================================================================================================
   T07  Exact shape of the current fingerprint statement (01/02 after Task 8.6.9): no COUNT_BIG in the
        statement, ORDER BY plain MigrationId, same expression as T06.
   Expected: OK. If T07 fails, the Task 8.6.9 fix does not solve the problem.
   ===================================================================================================== */
PRINT N'=== T07: exact 8.6.9 fingerprint statement shape (STRING_AGG alone, ORDER BY plain column)';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
DECLARE @FpMigrationsRows bigint, @FpMigrationsSha256 char(64);
BEGIN TRY
    SELECT @FpMigrationsRows = COUNT_BIG(*) FROM @M;
    SELECT @FpMigrationsSha256 = CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE(STRING_AGG(CONVERT(nvarchar(max),
               CONCAT(DATALENGTH(h.MigrationId), N':', h.MigrationId, N'|', DATALENGTH(h.ProductVersion), N':', h.ProductVersion)), NCHAR(10))
               WITHIN GROUP (ORDER BY h.MigrationId), N'')), 2)
    FROM @M h;
    PRINT CONCAT(N'T07 RESULT: OK rows=', @FpMigrationsRows, N' sha256=', @FpMigrationsSha256);
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T07 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* =====================================================================================================
   T08  Control: two STRING_AGG WITHIN GROUP in the same SELECT with the SAME ORDER BY.
   Expected: OK (identical orderings are compatible).
   ===================================================================================================== */
PRINT N'=== T08: control, two STRING_AGG in one SELECT, same ORDER BY';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
BEGIN TRY
    SELECT STRING_AGG(m.MigrationId, N',') WITHIN GROUP (ORDER BY m.MigrationId) AS Ids,
           STRING_AGG(m.ProductVersion, N',') WITHIN GROUP (ORDER BY m.MigrationId) AS Versions
    FROM @M m;
    PRINT N'T08 RESULT: OK';
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T08 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* =====================================================================================================
   T09  COUNT_BIG(*) and one STRING_AGG ordered by a uniqueidentifier column (shape of the Users, Employees
        and Roles fingerprint statements, which did not raise an error before line 486).
   Expected: OK.
   ===================================================================================================== */
PRINT N'=== T09: COUNT_BIG(*) + one STRING_AGG, ORDER BY uniqueidentifier column';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
BEGIN TRY
    SELECT COUNT_BIG(*) AS RowCnt,
           STRING_AGG(m.MigrationId, N',') WITHIN GROUP (ORDER BY m.RowGuid) AS T09
    FROM @M m;
    PRINT N'T09 RESULT: OK';
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T09 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* =====================================================================================================
   T10  Original (pre-8.6.8) shape: one SELECT over a derived table whose UNION ALL branches each contain
        one STRING_AGG with a different ORDER BY.
   Expected: Msg 8711 (the error reported at line 452 of the original file).
   ===================================================================================================== */
PRINT N'=== T10: UNION ALL branches, one STRING_AGG each, different ORDER BY (original shape)';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
BEGIN TRY
    SELECT f.Name, f.Agg
    FROM (
        SELECT N'ByMigrationId' AS Name, STRING_AGG(a.MigrationId, N',') WITHIN GROUP (ORDER BY a.MigrationId) AS Agg FROM @M a
        UNION ALL
        SELECT N'ByRowGuid', STRING_AGG(b.MigrationId, N',') WITHIN GROUP (ORDER BY b.RowGuid) FROM @M b) f
    ORDER BY f.Name;
    PRINT N'T10 RESULT: OK';
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T10 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* =====================================================================================================
   T11  One STRING_AGG ordered by an expression WITHOUT COLLATE (LEFT(MigrationId, 14)).
   Separates "any expression as sort key" from "COLLATE specifically" if T02 fails.
   Expected: unknown.
   ===================================================================================================== */
PRINT N'=== T11: one STRING_AGG, ORDER BY expression without COLLATE';
GO
DECLARE @M TABLE (MigrationId nvarchar(150) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL PRIMARY KEY,
                  ProductVersion nvarchar(32) COLLATE SQL_Latin1_General_CP1_CI_AS NOT NULL,
                  RowGuid uniqueidentifier NOT NULL);
INSERT INTO @M (MigrationId, ProductVersion, RowGuid) VALUES
    (N'20261130050124_InitialAuthentication', N'10.0.0', '00000000-0000-0000-0000-000000000003'),
    (N'20261130053147_AddRoleBasedAuthorization', N'10.0.0', '00000000-0000-0000-0000-000000000001'),
    (N'20261201073833_AddSalesAndSaleStockMovements', N'10.0.0', '00000000-0000-0000-0000-000000000002');
BEGIN TRY
    SELECT STRING_AGG(m.MigrationId, N',') WITHIN GROUP (ORDER BY LEFT(m.MigrationId, 14)) AS T11
    FROM @M m;
    PRINT N'T11 RESULT: OK';
END TRY
BEGIN CATCH
    PRINT CONCAT(N'T11 RESULT: RUNTIME ERROR Msg ', ERROR_NUMBER(), N': ', ERROR_MESSAGE());
END CATCH;
GO

/* ---------- Final batch: summary only (no session settings to restore) ---------- */
PRINT N'=== END: compare each header with its RESULT line. A header followed by Msg 8711 and no RESULT line = compile-time Msg 8711.';
GO
