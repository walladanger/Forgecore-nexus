using Microsoft.Data.Sqlite;

namespace ForgeCore.Nexus.Infrastructure.Tests;

internal static class SqliteTestCleanup
{
    public static void DeleteDirectory(string directory)
    {
        SqliteConnection.ClearAllPools();
        if (Directory.Exists(directory))
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
