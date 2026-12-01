/*
    BaoMart - least-privilege SQL login for the Backend at runtime (Task 8.5.4 / 8.5.4.1)

    Final permissions of BaoMartApp (and nothing else):
      - server: no server role membership
      - BaoMart: member of db_datareader and db_datawriter only
      - BaoMart: DENY INSERT, UPDATE, DELETE ON dbo.__EFMigrationsHistory (SELECT stays allowed)
      - no direct GRANT besides the implicit database CONNECT created with the user

    Never does:
      - grant sysadmin, db_owner, db_ddladmin, db_securityadmin, db_accessadmin or any other permission
      - DENY anything on business tables, or DENY SELECT
      - change sa, BaoMartMigrationRunner or any other login/user
      - change schema or data
      - DROP, recreate, reset or re-permission an existing BaoMartApp login or user

    Allowed starting state: ONLY "no BaoMartApp login and no BaoMartApp user". Every other state stops
    with a specific error before anything is created (see the state check below). Repair of a partial
    state needs its own task and approval.

    How to run (sysadmin required; approved separately): sqlcmd only (or SSMS in SQLCMD mode).
    The password is NOT in this file. It is supplied at run time through the sqlcmd scripting variable
    BaoMartAppPassword, e.g. from a process-only environment variable of the same name. Never pass it
    with -v on a command line and never use sqlcmd -e (echo).
*/
:on error exit
SET NOCOUNT ON;
SET XACT_ABORT ON;

-- ---------- 1. Server and database guards ----------
IF IS_SRVROLEMEMBER(N'sysadmin') <> 1
    THROW 51200, N'STOP: run this script as a member of sysadmin. Nothing was changed.', 1;

IF DB_ID(N'BaoMart') IS NULL
    THROW 51201, N'STOP: database BaoMart does not exist. Nothing was changed.', 1;

IF DATABASEPROPERTYEX(N'BaoMart', 'Status') <> N'ONLINE'
   OR DATABASEPROPERTYEX(N'BaoMart', 'Updateability') <> N'READ_WRITE'
   OR DATABASEPROPERTYEX(N'BaoMart', 'UserAccess') <> N'MULTI_USER'
    THROW 51202, N'STOP: BaoMart is not ONLINE / READ_WRITE / MULTI_USER. Nothing was changed.', 1;

-- ---------- 2. Password variable guard ----------
DECLARE @password nvarchar(128) = N'$(BaoMartAppPassword)';
IF CHARINDEX(N'$' + N'(', @password) > 0
    THROW 51204, N'STOP: sqlcmd variable BaoMartAppPassword was not supplied (run with sqlcmd / SQLCMD mode). Nothing was changed.', 1;
IF LEN(@password) < 24
   OR @password NOT LIKE N'%[A-Z]%' COLLATE Latin1_General_BIN
   OR @password NOT LIKE N'%[a-z]%' COLLATE Latin1_General_BIN
   OR @password NOT LIKE N'%[0-9]%'
   OR CHARINDEX(N'''', @password) > 0 OR CHARINDEX(N';', @password) > 0
    THROW 51205, N'STOP: password must be >= 24 characters with upper case, lower case and digits, and contain no quote or semicolon. Nothing was changed.', 1;

USE [BaoMart];

-- ---------- 3. Schema guards ----------
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NULL
    THROW 51207, N'STOP: table dbo.__EFMigrationsHistory not found. Nothing was changed.', 1;

IF NOT EXISTS (SELECT 1 FROM dbo.[__EFMigrationsHistory] WHERE MigrationId = N'20261201073833_AddSalesAndSaleStockMovements')
    THROW 51206, N'STOP: BaoMart is not at migration 11 (20261201073833_AddSalesAndSaleStockMovements). Nothing was changed.', 1;

IF DATABASE_PRINCIPAL_ID(N'db_datareader') IS NULL OR DATABASE_PRINCIPAL_ID(N'db_datawriter') IS NULL
    THROW 51208, N'STOP: fixed database roles db_datareader / db_datawriter not found. Nothing was changed.', 1;

-- ---------- 4. State check: stop on ANY existing or partial BaoMartApp state ----------
DECLARE @loginExists bit = CASE WHEN SUSER_ID(N'BaoMartApp') IS NOT NULL THEN 1 ELSE 0 END;
DECLARE @userExists bit = CASE WHEN DATABASE_PRINCIPAL_ID(N'BaoMartApp') IS NOT NULL THEN 1 ELSE 0 END;
DECLARE @userBySid bit = CASE WHEN EXISTS (
        SELECT 1 FROM sys.database_principals dp
        JOIN sys.server_principals sp ON sp.sid = dp.sid
        WHERE sp.name = N'BaoMartApp') THEN 1 ELSE 0 END;

IF @loginExists = 1 AND @userExists = 0 AND @userBySid = 0
    THROW 51210, N'STOP: PARTIAL STATE - login BaoMartApp exists but has no user in BaoMart (an earlier run stopped after CREATE LOGIN). Nothing was changed; repair needs a separate approved task.', 1;
IF @loginExists = 0 AND @userExists = 1
    THROW 51211, N'STOP: PARTIAL STATE - database user BaoMartApp exists without a BaoMartApp login (orphaned user). Nothing was changed; repair needs a separate approved task.', 1;
IF @loginExists = 1 AND (@userExists = 1 OR @userBySid = 1)
    THROW 51212, N'STOP: login and database user for BaoMartApp already exist. This script never modifies existing accounts or their permissions; verify them read-only in a separate task. Nothing was changed.', 1;

-- From here the state is: no login, no user.

-- ---------- 5. Create the login (server level; cannot be rolled back with the database steps) ----------
DECLARE @createLogin nvarchar(max) =
    N'CREATE LOGIN [BaoMartApp] WITH PASSWORD = ' + QUOTENAME(@password, N'''')
    + N', DEFAULT_DATABASE = [BaoMart], CHECK_POLICY = ON, CHECK_EXPIRATION = OFF;';
EXEC sys.sp_executesql @createLogin;
SET @createLogin = NULL;
SET @password = NULL;

-- ---------- 6. Database user, roles, DENY and verification in ONE transaction ----------
-- If anything below fails (including verification), XACT_ABORT rolls all of it back, so the only possible
-- partial state is "login exists without a user" (stopped by guard 51210 on any re-run).
BEGIN TRANSACTION;

    CREATE USER [BaoMartApp] FOR LOGIN [BaoMartApp] WITH DEFAULT_SCHEMA = [dbo];
    ALTER ROLE [db_datareader] ADD MEMBER [BaoMartApp];
    ALTER ROLE [db_datawriter] ADD MEMBER [BaoMartApp];
    DENY INSERT, UPDATE, DELETE ON OBJECT::dbo.[__EFMigrationsHistory] TO [BaoMartApp];

    -- 6a. Catalog verification: role membership, explicit permissions, server roles.
    DECLARE @roles nvarchar(400) = (
        SELECT STRING_AGG(r.name, N',') WITHIN GROUP (ORDER BY r.name)
        FROM sys.database_role_members m
        JOIN sys.database_principals r ON r.principal_id = m.role_principal_id
        WHERE m.member_principal_id = DATABASE_PRINCIPAL_ID(N'BaoMartApp'));
    DECLARE @perms nvarchar(1000) = (
        SELECT STRING_AGG(p.state_desc + N' ' + p.permission_name + N' ' + p.class_desc
                          + CASE WHEN p.class = 1 THEN N' ' + OBJECT_SCHEMA_NAME(p.major_id) + N'.' + OBJECT_NAME(p.major_id) ELSE N'' END, N',')
               WITHIN GROUP (ORDER BY p.state_desc, p.permission_name)
        FROM sys.database_permissions p
        WHERE p.grantee_principal_id = DATABASE_PRINCIPAL_ID(N'BaoMartApp'));
    DECLARE @serverRoles int = (
        SELECT COUNT(*) FROM sys.server_role_members m
        WHERE m.member_principal_id = SUSER_ID(N'BaoMartApp'));

    IF @roles IS NULL OR @roles <> N'db_datareader,db_datawriter'
        THROW 51213, N'STOP: role membership is not exactly db_datareader,db_datawriter. Database changes rolled back; the login remains (partial state 51210).', 1;
    IF @perms IS NULL OR @perms <> N'DENY DELETE OBJECT_OR_COLUMN dbo.__EFMigrationsHistory,DENY INSERT OBJECT_OR_COLUMN dbo.__EFMigrationsHistory,DENY UPDATE OBJECT_OR_COLUMN dbo.__EFMigrationsHistory,GRANT CONNECT DATABASE'
        THROW 51214, N'STOP: explicit permissions are not exactly CONNECT + DENY INSERT/UPDATE/DELETE on dbo.__EFMigrationsHistory. Database changes rolled back; the login remains (partial state 51210).', 1;
    IF @serverRoles <> 0
        THROW 51215, N'STOP: BaoMartApp is a member of a server role. Database changes rolled back; the login remains (partial state 51210).', 1;

    -- 6b. Effective-permission verification as the new user (impersonation is reverted immediately).
    EXECUTE AS USER = N'BaoMartApp';
        DECLARE @eff TABLE (Name sysname, Value int);
        INSERT INTO @eff (Name, Value) VALUES
            (N'SELECT __EFMigrationsHistory', HAS_PERMS_BY_NAME(N'dbo.__EFMigrationsHistory', N'OBJECT', N'SELECT')),
            (N'INSERT __EFMigrationsHistory', HAS_PERMS_BY_NAME(N'dbo.__EFMigrationsHistory', N'OBJECT', N'INSERT')),
            (N'UPDATE __EFMigrationsHistory', HAS_PERMS_BY_NAME(N'dbo.__EFMigrationsHistory', N'OBJECT', N'UPDATE')),
            (N'DELETE __EFMigrationsHistory', HAS_PERMS_BY_NAME(N'dbo.__EFMigrationsHistory', N'OBJECT', N'DELETE')),
            (N'SELECT SalesOrders', HAS_PERMS_BY_NAME(N'dbo.SalesOrders', N'OBJECT', N'SELECT')),
            (N'INSERT SalesOrders', HAS_PERMS_BY_NAME(N'dbo.SalesOrders', N'OBJECT', N'INSERT')),
            (N'UPDATE Inventory', HAS_PERMS_BY_NAME(N'dbo.Inventory', N'OBJECT', N'UPDATE')),
            (N'DELETE PurchaseOrderDetails', HAS_PERMS_BY_NAME(N'dbo.PurchaseOrderDetails', N'OBJECT', N'DELETE')),
            (N'CREATE TABLE', HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'CREATE TABLE')),
            (N'ALTER schema dbo', HAS_PERMS_BY_NAME(N'dbo', N'SCHEMA', N'ALTER')),
            (N'ALTER StockMovements', HAS_PERMS_BY_NAME(N'dbo.StockMovements', N'OBJECT', N'ALTER')),
            (N'ALTER ANY USER', HAS_PERMS_BY_NAME(DB_NAME(), N'DATABASE', N'ALTER ANY USER')),
            (N'db_owner', IS_MEMBER(N'db_owner')),
            (N'db_ddladmin', IS_MEMBER(N'db_ddladmin'));
    REVERT;

    IF EXISTS (SELECT 1 FROM @eff WHERE
            (Name IN (N'SELECT __EFMigrationsHistory', N'SELECT SalesOrders', N'INSERT SalesOrders', N'UPDATE Inventory', N'DELETE PurchaseOrderDetails') AND ISNULL(Value, 0) <> 1)
         OR (Name NOT IN (N'SELECT __EFMigrationsHistory', N'SELECT SalesOrders', N'INSERT SalesOrders', N'UPDATE Inventory', N'DELETE PurchaseOrderDetails') AND ISNULL(Value, 0) <> 0))
        THROW 51216, N'STOP: effective permissions of BaoMartApp are not as designed. Database changes rolled back; the login remains (partial state 51210).', 1;

COMMIT TRANSACTION;

-- ---------- 7. Summary (no secret values) ----------
SELECT
    N'BaoMartApp' AS LoginName,
    (SELECT CAST(is_disabled AS int) FROM sys.server_principals WHERE name = N'BaoMartApp') AS LoginDisabled,
    @roles AS DatabaseRoles,
    @perms AS ExplicitPermissions,
    @serverRoles AS ServerRoles,
    N'OK' AS Result;
SELECT Name AS EffectiveCheck, Value FROM @eff ORDER BY Name;
