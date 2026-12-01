using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Backend.Tests.Helpers;

internal static class SqliteTestProvider
{
    private static readonly CompareInfo EmailCompareInfo =
        CultureInfo.GetCultureInfo("en-US").CompareInfo;

    private static readonly Lazy<bool> Initialization = new(() =>
    {
        SQLitePCL.raw.SetProvider(
            OperatingSystem.IsWindows()
                ? new SQLitePCL.SQLite3Provider_winsqlite3()
                : new SQLitePCL.SQLite3Provider_sqlite3());
        return true;
    });

    public static void Initialize()
    {
        _ = Initialization.Value;
    }

    public static void RegisterEmailCollation(SqliteConnection connection)
    {
        Initialize();
        connection.CreateCollation(
            "SQL_Latin1_General_CP1_CI_AS",
            (left, right) => EmailCompareInfo.Compare(
                left,
                right,
                CompareOptions.IgnoreCase));
    }
}
