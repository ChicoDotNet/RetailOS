using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.Data.Sqlite;
using RetailOS.Application.Identity;
using RetailOS.Contracts.Inventory;

namespace RetailOS.Persistence.Local.Identity;

/// <summary>Local branch identity adapter; never expose this database or accept client-supplied roles/scopes.</summary>
public sealed class LocalIdentityStore : ILocalIdentity, ILocalRegisters, ILocalTerminalEnrollment
{
    private readonly string path;
    private readonly string connectionString;
    private readonly TimeProvider clock;
    private readonly LocalPasswordHasher hasher = new();
    private readonly ConcurrentDictionary<string, AuthenticatedSession> sessions = new(StringComparer.Ordinal);
    private readonly string dummyHash;

    /// <summary>Initializes a local identity store for the specified database path and clock.</summary>
    public LocalIdentityStore(string path, TimeProvider? clock = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        this.path = Path.GetFullPath(path);
        this.clock = clock ?? TimeProvider.System;
        connectionString = new SqliteConnectionStringBuilder { DataSource = this.path, Pooling = false, ForeignKeys = true, DefaultTimeout = 30 }.ToString();
        dummyHash = hasher.Hash(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)));
    }

    private async Task<SqliteConnection> OpenAsync(CancellationToken ct)
    {
        var connection = new SqliteConnection(connectionString);
        try { await connection.OpenAsync(ct); return connection; }
        catch { await connection.DisposeAsync(); throw; }
    }

    private static SqliteCommand Command(SqliteConnection c, SqliteTransaction? tx, string sql, params (string Name, object Value)[] parameters)
    {
        var cmd = c.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = sql;
        foreach (var (name, value) in parameters) cmd.Parameters.AddWithValue(name, value);
        return cmd;
    }

    private static async Task<int> ExecuteAsync(SqliteConnection c, SqliteTransaction? tx, string sql, CancellationToken ct, params (string Name, object Value)[] parameters)
    {
        await using var cmd = Command(c, tx, sql, parameters);
        return await cmd.ExecuteNonQueryAsync(ct);
    }

    /// <inheritdoc/>
    public async Task InitializeAsync(CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var c = await OpenAsync(ct);
        await using (var wal = Command(c, null, "PRAGMA journal_mode=WAL;"))
            if (!string.Equals(await wal.ExecuteScalarAsync(ct) as string, "wal", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Identity database did not enable WAL.");
        using var tx = c.BeginTransaction(deferred: false);
        await using var version = Command(c, tx, "PRAGMA user_version;");
        var current = Convert.ToInt32(await version.ExecuteScalarAsync(ct));
        if (current == 0)
        {
            await ExecuteAsync(c, tx, """
                CREATE TABLE Installation (
                    Id INTEGER PRIMARY KEY CHECK(Id = 1),
                    TenantId TEXT NOT NULL, BranchId TEXT NOT NULL, DeviceId TEXT NOT NULL,
                    Company TEXT NOT NULL, Branch TEXT NOT NULL
                );
                CREATE TABLE LocalUsers (
                    UserId TEXT PRIMARY KEY, Username TEXT NOT NULL, NormalizedName TEXT NOT NULL UNIQUE,
                    PasswordHash TEXT NOT NULL, Role INTEGER NOT NULL CHECK(Role BETWEEN 1 AND 3),
                    Enabled INTEGER NOT NULL CHECK(Enabled IN (0, 1)),
                    FailedAttempts INTEGER NOT NULL DEFAULT 0, LockedUntil INTEGER NOT NULL DEFAULT 0
                );
                CREATE UNIQUE INDEX UX_LocalUsers_OnlyOwner ON LocalUsers(Role) WHERE Role = 1;
                CREATE TABLE IdentityAudit (
                    Sequence INTEGER PRIMARY KEY AUTOINCREMENT, Event TEXT NOT NULL,
                    ActorId TEXT NOT NULL, SubjectId TEXT NOT NULL, AtUtc INTEGER NOT NULL
                );
                PRAGMA user_version=1;
                """, ct);
        }
        else if (current is not (1 or 2 or 3)) throw new InvalidOperationException("Unsupported identity schema version.");
        if (current < 2)
        {
            await ExecuteAsync(c, tx, """
                CREATE TABLE LocalRegisters (
                    RegisterId TEXT PRIMARY KEY, Code TEXT NOT NULL UNIQUE, Name TEXT NOT NULL
                );
                INSERT INTO LocalRegisters(RegisterId, Code, Name)
                    SELECT DeviceId, 'CAJA-01', 'Caja principal' FROM Installation WHERE Id=1;
                PRAGMA user_version=2;
                """, ct);
        }
        if (current < 3)
        {
            await ExecuteAsync(c, tx, """
                CREATE TABLE TerminalPairings (
                    CodeHash BLOB PRIMARY KEY, RegisterId TEXT NOT NULL, TerminalName TEXT NOT NULL,
                    ExpiresAt INTEGER NOT NULL, CreatedBy TEXT NOT NULL,
                    FOREIGN KEY(RegisterId) REFERENCES LocalRegisters(RegisterId) ON DELETE RESTRICT
                );
                CREATE TABLE LocalTerminals (
                    TerminalId TEXT PRIMARY KEY, RegisterId TEXT NOT NULL, Name TEXT NOT NULL,
                    SecretHash BLOB NOT NULL, Enabled INTEGER NOT NULL CHECK(Enabled IN (0,1)),
                    CreatedAt INTEGER NOT NULL,
                    FOREIGN KEY(RegisterId) REFERENCES LocalRegisters(RegisterId) ON DELETE RESTRICT
                );
                CREATE INDEX IX_LocalTerminals_Register ON LocalTerminals(RegisterId);
                PRAGMA user_version=3;
                """, ct);
        }
        await tx.CommitAsync(ct);
    }

    /// <inheritdoc/>
    public async Task<InstallationInfo?> GetInstallationAsync(CancellationToken ct = default)
    {
        await using var c = await OpenAsync(ct);
        return await ReadInstallationAsync(c, null, ct);
    }

    private static async Task<InstallationInfo?> ReadInstallationAsync(SqliteConnection c, SqliteTransaction? tx, CancellationToken ct)
    {
        await using var cmd = Command(c, tx, "SELECT TenantId, BranchId, DeviceId, Company, Branch FROM Installation WHERE Id=1;");
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        return new(new BranchScope(Guid.Parse(reader.GetString(0)), Guid.Parse(reader.GetString(1)), Guid.Parse(reader.GetString(2))), reader.GetString(3), reader.GetString(4));
    }

    private static string RequiredName(string value, string label)
    {
        if (string.IsNullOrWhiteSpace(value) || value.Trim().Length > 100)
            throw new ArgumentException("Enter a name from 1 to 100 characters.", label);
        return value.Trim();
    }

    private static string NormalizeUsername(string? username)
    {
        var name = username?.Trim() ?? "";
        if (name.Length is < 3 or > 64 || name.Any(ch => !(char.IsAsciiLetterOrDigit(ch) || ch is '.' or '_' or '-')))
            throw new ArgumentException("Usernames require 3–64 letters, digits, dots, hyphens or underscores.", nameof(username));
        return name.ToUpperInvariant();
    }

    /// <inheritdoc/>
    public async Task<bool> ProvisionAsync(ProvisionRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        var company = RequiredName(request.Company, nameof(request.Company));
        var branch = RequiredName(request.Branch, nameof(request.Branch));
        var normalized = NormalizeUsername(request.Username);
        var hash = hasher.Hash(request.Password);
        await using var c = await OpenAsync(ct);
        using var tx = c.BeginTransaction(deferred: false);
        if (await ReadInstallationAsync(c, tx, ct) is not null) return false;
        var scope = new BranchScope(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        await ExecuteAsync(c, tx, "INSERT INTO Installation VALUES(1, $tenant, $branchId, $device, $company, $branch);", ct,
            ("$tenant", scope.TenantId.ToString()), ("$branchId", scope.BranchId.ToString()), ("$device", scope.DeviceId.ToString()), ("$company", company), ("$branch", branch));
        await ExecuteAsync(c, tx, "INSERT INTO LocalRegisters VALUES($id,'CAJA-01','Caja principal');", ct, ("$id", scope.DeviceId.ToString()));
        var ownerId = Guid.NewGuid();
        await InsertUserAsync(c, tx, ownerId, request.Username.Trim(), normalized, hash, LocalRole.Owner, ct);
        await AuditAsync(c, tx, "provision", ownerId, ownerId, ct);
        await tx.CommitAsync(ct);
        return true;
    }

    private static Task<int> InsertUserAsync(SqliteConnection c, SqliteTransaction tx, Guid id, string name, string normalized, string hash, LocalRole role, CancellationToken ct) =>
        ExecuteAsync(c, tx, "INSERT INTO LocalUsers(UserId,Username,NormalizedName,PasswordHash,Role,Enabled) VALUES($id,$name,$norm,$hash,$role,1);", ct,
            ("$id", id.ToString()), ("$name", name), ("$norm", normalized), ("$hash", hash), ("$role", (int)role));

    private Task<int> AuditAsync(SqliteConnection c, SqliteTransaction tx, string kind, Guid actor, Guid subject, CancellationToken ct) =>
        ExecuteAsync(c, tx, "INSERT INTO IdentityAudit(Event,ActorId,SubjectId,AtUtc) VALUES($event,$actor,$subject,$at);", ct,
            ("$event", kind), ("$actor", actor.ToString()), ("$subject", subject.ToString()), ("$at", clock.GetUtcNow().ToUnixTimeSeconds()));

    private sealed record UserRow(Guid Id, string Name, string Hash, LocalRole Role, bool Enabled, int Attempts, long LockedUntil);
    private static async Task<UserRow?> ReadUserAsync(SqliteConnection c, SqliteTransaction? tx, string value, bool byId, CancellationToken ct)
    {
        var predicate = byId ? "UserId=$value" : "NormalizedName=$value";
        await using var cmd = Command(c, tx, "SELECT UserId,Username,PasswordHash,Role,Enabled,FailedAttempts,LockedUntil FROM LocalUsers WHERE " + predicate, ("$value", value));
        await using var row = await cmd.ExecuteReaderAsync(ct);
        if (!await row.ReadAsync(ct)) return null;
        return new(Guid.Parse(row.GetString(0)), row.GetString(1), row.GetString(2), (LocalRole)row.GetInt32(3), row.GetBoolean(4), row.GetInt32(5), row.GetInt64(6));
    }

    /// <inheritdoc/>
    public Task<LoginResult> LoginAsync(string username, string password, CancellationToken ct = default)
        => LoginCoreAsync(username, password, null, ct);

    /// <inheritdoc/>
    public Task<LoginResult> LoginAtRegisterAsync(string username, string password, string registerCode, CancellationToken ct = default)
    {
        string code;
        try { code = NormalizeUsername(registerCode); }
        catch (ArgumentException) { return Task.FromResult(new LoginResult(LoginStatus.Rejected, null)); }
        return LoginCoreAsync(username, password, code, ct);
    }

    private async Task<LoginResult> LoginCoreAsync(string username, string password, string? registerCode, CancellationToken ct)
    {
        string normalized;
        try { normalized = NormalizeUsername(username); }
        catch (ArgumentException) { return new(LoginStatus.Rejected, null); }
        await using var c = await OpenAsync(ct);
        using var tx = c.BeginTransaction(deferred: false);
        var installation = await ReadInstallationAsync(c, tx, ct);
        if (installation is null) return new(LoginStatus.NotProvisioned, null);
        var user = await ReadUserAsync(c, tx, normalized, false, ct);
        if (user is null || !user.Enabled)
        {
            _ = hasher.Verify(dummyHash, password);
            return new(LoginStatus.Rejected, null);
        }
        var now = clock.GetUtcNow();
        if (user.LockedUntil > now.ToUnixTimeSeconds()) return new(LoginStatus.Locked, null);
        if (!hasher.Verify(user.Hash, password))
        {
            var attempts = user.LockedUntil != 0 ? 1 : Math.Min(user.Attempts + 1, 5);
            var until = attempts >= 5 ? now.AddMinutes(15).ToUnixTimeSeconds() : 0L;
            await ExecuteAsync(c, tx, "UPDATE LocalUsers SET FailedAttempts=$attempts, LockedUntil=$until WHERE UserId=$id;", ct,
                ("$attempts", attempts), ("$until", until), ("$id", user.Id.ToString()));
            await AuditAsync(c, tx, until == 0 ? "login-rejected" : "login-locked", user.Id, user.Id, ct);
            await tx.CommitAsync(ct);
            return new(until == 0 ? LoginStatus.Rejected : LoginStatus.Locked, null);
        }
        if (!Enum.IsDefined(user.Role)) return new(LoginStatus.Rejected, null);
        if (registerCode is not null)
        {
            await using var register = Command(c, tx, "SELECT RegisterId FROM LocalRegisters WHERE Code=$code;", ("$code", registerCode));
            if (await register.ExecuteScalarAsync(ct) is not string id) return new(LoginStatus.Rejected, null);
            installation = installation with { Scope = installation.Scope with { DeviceId = Guid.Parse(id) } };
        }
        await ExecuteAsync(c, tx, "UPDATE LocalUsers SET FailedAttempts=0, LockedUntil=0 WHERE UserId=$id;", ct, ("$id", user.Id.ToString()));
        await AuditAsync(c, tx, "login", user.Id, user.Id, ct);
        await tx.CommitAsync(ct);
        foreach (var pair in sessions)
            if (pair.Value.ExpiresAt <= now || (pair.Value.UserId == user.Id && pair.Value.Installation.Scope.DeviceId == installation.Scope.DeviceId)) sessions.TryRemove(pair.Key, out _);
        var session = new AuthenticatedSession(Convert.ToHexString(RandomNumberGenerator.GetBytes(32)), user.Id, user.Name, user.Role, installation, now.AddHours(8));
        sessions[session.Token] = session;
        return new(LoginStatus.Success, session);
    }

    private async Task<AuthenticatedSession?> AuthorizeCoreAsync(SqliteConnection c, SqliteTransaction? tx, string? token, LocalPermission permission, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token) || !sessions.TryGetValue(token, out var session)) return null;
        if (session.ExpiresAt <= clock.GetUtcNow()) { Logout(token); return null; }
        var user = await ReadUserAsync(c, tx, session.UserId.ToString(), true, ct);
        if (user is null || !user.Enabled || user.Role != session.Role)
        { Logout(token); return null; }
        var installation = await ReadInstallationAsync(c, tx, ct);
        if (installation is null || (installation with { Scope = installation.Scope with { DeviceId = session.Installation.Scope.DeviceId } }) != session.Installation)
        { Logout(token); return null; }
        await using var register = Command(c, tx, "SELECT 1 FROM LocalRegisters WHERE RegisterId=$id;", ("$id", session.Installation.Scope.DeviceId.ToString()));
        if (await register.ExecuteScalarAsync(ct) is null) { Logout(token); return null; }
        return LocalPermissions.Allows(user.Role, permission) ? session : null;
    }

    /// <inheritdoc/>
    public async Task<AuthenticatedSession?> AuthorizeAsync(string? token, LocalPermission permission, CancellationToken ct = default)
    {
        await using var c = await OpenAsync(ct);
        return await AuthorizeCoreAsync(c, null, token, permission, ct);
    }

    /// <inheritdoc/>
    public async Task<bool> CreateUserAsync(string token, CreateUserRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Role is not (LocalRole.Manager or LocalRole.Cashier)) return false;
        var name = NormalizeUsername(request.Username);
        await using var c = await OpenAsync(ct);
        using var tx = c.BeginTransaction(deferred: false);
        var actor = await AuthorizeCoreAsync(c, tx, token, LocalPermission.ManageIdentity, ct);
        if (actor is null || await ReadUserAsync(c, tx, name, false, ct) is not null) return false;
        var hash = hasher.Hash(request.Password);
        var id = Guid.NewGuid();
        await InsertUserAsync(c, tx, id, request.Username.Trim(), name, hash, request.Role, ct);
        await AuditAsync(c, tx, "user-created", actor.UserId, id, ct);
        await tx.CommitAsync(ct);
        return true;
    }

    /// <inheritdoc/>
    public async Task<bool> DisableUserAsync(string token, string username, CancellationToken ct = default)
    {
        var normalized = NormalizeUsername(username);
        await using var c = await OpenAsync(ct);
        using var tx = c.BeginTransaction(deferred: false);
        var actor = await AuthorizeCoreAsync(c, tx, token, LocalPermission.ManageIdentity, ct);
        if (actor is null) return false;
        var subject = await ReadUserAsync(c, tx, normalized, false, ct);
        if (subject is null || !subject.Enabled || subject.Role == LocalRole.Owner) return false;
        await ExecuteAsync(c, tx, "UPDATE LocalUsers SET Enabled=0 WHERE UserId=$id;", ct, ("$id", subject.Id.ToString()));
        await AuditAsync(c, tx, "user-disabled", actor.UserId, subject.Id, ct);
        await tx.CommitAsync(ct);
        foreach (var pair in sessions)
            if (pair.Value.UserId == subject.Id) sessions.TryRemove(pair.Key, out _);
        return true;
    }

    /// <inheritdoc/>
    public void Logout(string? token)
    {
        if (!string.IsNullOrEmpty(token)) sessions.TryRemove(token, out _);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<LocalRegister>> ListRegistersAsync(string token, CancellationToken ct = default)
    {
        await using var c = await OpenAsync(ct);
        if (await AuthorizeCoreAsync(c, null, token, LocalPermission.OpenRegister, ct) is null) return [];
        await using var cmd = Command(c, null, "SELECT RegisterId,Code,Name FROM LocalRegisters ORDER BY Code;");
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var result = new List<LocalRegister>();
        while (await reader.ReadAsync(ct)) result.Add(new(Guid.Parse(reader.GetString(0)), reader.GetString(1), reader.GetString(2)));
        return result.AsReadOnly();
    }

    /// <inheritdoc/>
    public async Task<LocalRegister?> CreateRegisterAsync(string token, string code, string name, CancellationToken ct = default)
    {
        await using var c = await OpenAsync(ct);
        using var tx = c.BeginTransaction(deferred: false);
        var actor = await AuthorizeCoreAsync(c, tx, token, LocalPermission.ConfigureBranch, ct);
        if (actor is null) return null;
        var normalized = NormalizeUsername(code);
        var label = RequiredName(name, nameof(name));
        var id = Guid.NewGuid();
        var changed = await ExecuteAsync(c, tx, "INSERT INTO LocalRegisters(RegisterId,Code,Name) VALUES($id,$code,$name) ON CONFLICT(Code) DO NOTHING;", ct,
            ("$id", id.ToString()), ("$code", normalized), ("$name", label));
        if (changed != 1) return null;
        await AuditAsync(c, tx, "register-created", actor.UserId, id, ct);
        await tx.CommitAsync(ct);
        return new(id, normalized, label);
    }

    private static byte[] HashSecret(string value) =>
        SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(value));

    private static string PairingCode() => Convert.ToHexString(RandomNumberGenerator.GetBytes(10));

    /// <inheritdoc/>
    public async Task<TerminalPairingOffer?> CreateTerminalPairingAsync(string token, string registerCode, string terminalName, CancellationToken ct = default)
    {
        var code = NormalizeUsername(registerCode);
        var name = RequiredName(terminalName, nameof(terminalName));
        await using var c = await OpenAsync(ct);
        using var tx = c.BeginTransaction(deferred: false);
        var actor = await AuthorizeCoreAsync(c, tx, token, LocalPermission.ConfigureBranch, ct);
        if (actor is null) return null;
        await using var register = Command(c, tx, "SELECT RegisterId FROM LocalRegisters WHERE Code=$code;", ("$code", code));
        if (await register.ExecuteScalarAsync(ct) is not string idText) return null;
        var registerId = Guid.Parse(idText);
        var plain = PairingCode();
        var expires = clock.GetUtcNow().AddMinutes(10);
        await ExecuteAsync(c, tx, "DELETE FROM TerminalPairings WHERE ExpiresAt <= $now;", ct,
            ("$now", clock.GetUtcNow().ToUnixTimeSeconds()));
        await ExecuteAsync(c, tx, "INSERT INTO TerminalPairings(CodeHash,RegisterId,TerminalName,ExpiresAt,CreatedBy) VALUES($hash,$register,$name,$expires,$actor);", ct,
            ("$hash", HashSecret(plain)), ("$register", registerId.ToString()), ("$name", name),
            ("$expires", expires.ToUnixTimeSeconds()), ("$actor", actor.UserId.ToString()));
        await AuditAsync(c, tx, "terminal-pairing-created", actor.UserId, registerId, ct);
        await tx.CommitAsync(ct);
        return new(plain, registerId, code, name, expires);
    }

    /// <inheritdoc/>
    public async Task<TerminalCredential?> RedeemTerminalPairingAsync(string code, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(code) || code.Trim().Length != 20 || code.Trim().Any(ch => !Uri.IsHexDigit(ch))) return null;
        var hash = HashSecret(code.Trim().ToUpperInvariant());
        await using var c = await OpenAsync(ct);
        using var tx = c.BeginTransaction(deferred: false);
        await using var cmd = Command(c, tx, "SELECT RegisterId,TerminalName,ExpiresAt,CreatedBy FROM TerminalPairings WHERE CodeHash=$hash;", ("$hash", hash));
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        var registerId = Guid.Parse(reader.GetString(0));
        var name = reader.GetString(1);
        var expires = reader.GetInt64(2);
        var createdBy = Guid.Parse(reader.GetString(3));
        await reader.DisposeAsync();
        await cmd.DisposeAsync();
        if (expires <= clock.GetUtcNow().ToUnixTimeSeconds())
        {
            await ExecuteAsync(c, tx, "DELETE FROM TerminalPairings WHERE CodeHash=$hash;", ct, ("$hash", hash));
            await tx.CommitAsync(ct);
            return null;
        }
        var terminalId = Guid.NewGuid();
        var secret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        var created = clock.GetUtcNow();
        await ExecuteAsync(c, tx, "INSERT INTO LocalTerminals(TerminalId,RegisterId,Name,SecretHash,Enabled,CreatedAt) VALUES($id,$register,$name,$secret,1,$created);", ct,
            ("$id", terminalId.ToString()), ("$register", registerId.ToString()), ("$name", name),
            ("$secret", HashSecret(secret)), ("$created", created.ToUnixTimeSeconds()));
        await ExecuteAsync(c, tx, "DELETE FROM TerminalPairings WHERE CodeHash=$hash;", ct, ("$hash", hash));
        await AuditAsync(c, tx, "terminal-paired", createdBy, terminalId, ct);
        await tx.CommitAsync(ct);
        return new(terminalId, registerId, secret);
    }

    /// <inheritdoc/>
    public async Task<TerminalAuthorization?> AuthenticateTerminalAsync(Guid terminalId, string secret, CancellationToken ct = default)
    {
        if (terminalId == Guid.Empty || string.IsNullOrEmpty(secret) || secret.Length != 64) return null;
        byte[] supplied;
        try { supplied = HashSecret(secret); } catch (ArgumentException) { return null; }
        await using var c = await OpenAsync(ct);
        await using var cmd = Command(c, null, """
            SELECT t.RegisterId,t.Name,t.SecretHash,r.Code,r.Name
            FROM LocalTerminals t JOIN LocalRegisters r ON r.RegisterId=t.RegisterId
            WHERE t.TerminalId=$id AND t.Enabled=1;
            """, ("$id", terminalId.ToString()));
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct)) return null;
        var expected = (byte[])reader["SecretHash"];
        if (!CryptographicOperations.FixedTimeEquals(expected, supplied)) return null;
        var registerId = Guid.Parse(reader.GetString(0));
        return new(terminalId, new(registerId, reader.GetString(3), reader.GetString(4)), reader.GetString(1));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<LocalTerminal>> ListTerminalsAsync(string token, CancellationToken ct = default)
    {
        await using var c = await OpenAsync(ct);
        if (await AuthorizeCoreAsync(c, null, token, LocalPermission.ConfigureBranch, ct) is null) return [];
        await using var cmd = Command(c, null, "SELECT TerminalId,RegisterId,Name,Enabled,CreatedAt FROM LocalTerminals ORDER BY CreatedAt,TerminalId;");
        await using var reader = await cmd.ExecuteReaderAsync(ct);
        var result = new List<LocalTerminal>();
        while (await reader.ReadAsync(ct))
            result.Add(new(Guid.Parse(reader.GetString(0)), Guid.Parse(reader.GetString(1)), reader.GetString(2),
                reader.GetBoolean(3), DateTimeOffset.FromUnixTimeSeconds(reader.GetInt64(4))));
        return result.AsReadOnly();
    }

    /// <inheritdoc/>
    public async Task<bool> RevokeTerminalAsync(string token, Guid terminalId, CancellationToken ct = default)
    {
        if (terminalId == Guid.Empty) return false;
        await using var c = await OpenAsync(ct);
        using var tx = c.BeginTransaction(deferred: false);
        var actor = await AuthorizeCoreAsync(c, tx, token, LocalPermission.ConfigureBranch, ct);
        if (actor is null) return false;
        var changed = await ExecuteAsync(c, tx, "UPDATE LocalTerminals SET Enabled=0 WHERE TerminalId=$id AND Enabled=1;", ct,
            ("$id", terminalId.ToString()));
        if (changed != 1) return false;
        await AuditAsync(c, tx, "terminal-revoked", actor.UserId, terminalId, ct);
        await tx.CommitAsync(ct);
        return true;
    }
}
