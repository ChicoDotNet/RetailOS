using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace RetailOS.Persistence.Local.Backup;

public sealed record BackupFile(string Name, long Bytes, string Sha256);
public sealed record BackupManifest(int Version, DateTimeOffset CreatedAtUtc, IReadOnlyList<BackupFile> Files);

/// <summary>Offline maintenance only. Caller must stop all RetailOS processes and prevent new ones from starting.</summary>
public static class LocalBackup
{
    private static readonly string[] Names = ["identity.db", "store.db"];
    private const string ManifestName = "manifest.json";

    /// <summary>Creates a consistent offline backup at a new destination, including a verification manifest.</summary>
    public static BackupManifest CreateOffline(string dataDirectory, string destination)
    {
        var source = Path.TrimEndingDirectorySeparator(Path.GetFullPath(dataDirectory));
        var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(destination));
        var relative = Path.GetRelativePath(source, target);
        if (relative == "." || (!Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal)))
            throw new ArgumentException("Backup destination must be outside the data directory.", nameof(destination));
        if (Directory.Exists(target) || File.Exists(target)) throw new IOException("Backup destination already exists.");
        foreach (var name in Names)
            if (!File.Exists(Path.Combine(source, name))) throw new FileNotFoundException("Required local database missing.", name);
        var parent = Path.GetDirectoryName(target) ?? throw new ArgumentException("Destination must be a new directory.");
        Directory.CreateDirectory(parent);
        var staging = Path.Combine(parent, ".retailos-backup-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(staging);
        try
        {
            // Reserve both databases against SQLite writers before taking either snapshot.
            // The offline requirement also prevents cross-database operations in flight.
            using var identityLock = Open(Path.Combine(source, Names[0]), SqliteOpenMode.ReadWrite);
            using var identityTx = identityLock.BeginTransaction(deferred: false);
            using var storeLock = Open(Path.Combine(source, Names[1]), SqliteOpenMode.ReadWrite);
            using var storeTx = storeLock.BeginTransaction(deferred: false);
            var files = new List<BackupFile>();
            foreach (var name in Names)
            {
                var dest = Path.Combine(staging, name);
                using (var input = Open(Path.Combine(source, name), SqliteOpenMode.ReadOnly))
                using (var output = Open(dest, SqliteOpenMode.ReadWriteCreate))
                {
                    input.BackupDatabase(output);
                    using var cmd = output.CreateCommand();
                    cmd.CommandText = "PRAGMA journal_mode=DELETE;";
                    if (!string.Equals(cmd.ExecuteScalar() as string, "delete", StringComparison.OrdinalIgnoreCase))
                        throw new IOException("Snapshot journal mode could not be finalized.");
                    CheckIntegrity(output);
                }
                files.Add(Describe(dest, name));
            }
            var manifest = new BackupManifest(1, DateTimeOffset.UtcNow, files.ToArray());
            File.WriteAllText(Path.Combine(staging, ManifestName), JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true }));
            if (!Verify(staging)) throw new IOException("Backup failed verification.");
            Directory.Move(staging, target); // publish only a complete snapshot; same parent volume
            return manifest;
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }

    /// <summary>Validates the manifest and file integrity of an existing backup.</summary>
    public static bool Verify(string directory)
    {
        try
        {
            var root = Path.GetFullPath(directory);
            var manifest = JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(Path.Combine(root, ManifestName)));
            if (manifest is null || manifest.Version != 1 || manifest.Files is null || manifest.Files.Count != Names.Length ||
                !manifest.Files.Select(x => x.Name).OrderBy(x => x, StringComparer.Ordinal).SequenceEqual(Names, StringComparer.Ordinal))
                return false;
            foreach (var file in manifest.Files)
            {
                var path = Path.Combine(root, file.Name);
                if (File.Exists(path + "-wal") || File.Exists(path + "-shm") || File.Exists(path + "-journal")) return false;
                var actual = Describe(path, file.Name);
                if (actual.Bytes != file.Bytes || !string.Equals(actual.Sha256, file.Sha256, StringComparison.Ordinal)) return false;
                using var connection = Open(path, SqliteOpenMode.ReadOnly);
                CheckIntegrity(connection);
            }
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or SqliteException or ArgumentException or NullReferenceException)
        { return false; }
    }

    private static SqliteConnection Open(string path, SqliteOpenMode mode)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = mode, Pooling = false, ForeignKeys = true, DefaultTimeout = 5
        }.ToString());
        try { connection.Open(); return connection; }
        catch { connection.Dispose(); throw; }
    }

    private static BackupFile Describe(string path, string name)
    {
        using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        return new(name, stream.Length, Convert.ToHexString(SHA256.HashData(stream)));
    }

    private static void CheckIntegrity(SqliteConnection connection)
    {
        using var cmd = connection.CreateCommand();
        cmd.CommandText = "PRAGMA integrity_check;";
        using (var reader = cmd.ExecuteReader())
        {
            if (!reader.Read() || reader.GetString(0) != "ok" || reader.Read()) throw new IOException("SQLite integrity check failed.");
        }
        cmd.CommandText = "PRAGMA foreign_key_check;";
        using var foreignKeys = cmd.ExecuteReader();
        if (foreignKeys.Read()) throw new IOException("SQLite foreign-key integrity check failed.");
    }
}
