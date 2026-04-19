using Microsoft.Data.Sqlite;
using SecureShareHubAspNet.Models.Entities;

namespace SecureShareHubAspNet.Services;

public class AppDataStore(IWebHostEnvironment environment)
{
    private readonly object _sync = new();
    private string DatabasePath => Path.Combine(environment.ContentRootPath, "App_Data", "secure-share.db");
    public string PrivateStoragePath => Path.Combine(environment.ContentRootPath, "PrivateStorage");
    public string ConnectionString => $"Data Source={DatabasePath}";

    public void Initialize()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        Directory.CreateDirectory(PrivateStoragePath);

        lock (_sync)
        {
            using var connection = OpenConnection();
            using var pragma = connection.CreateCommand();
            pragma.CommandText = "PRAGMA foreign_keys = ON;";
            pragma.ExecuteNonQuery();

            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS Users (
                    Id TEXT PRIMARY KEY,
                    Username TEXT NOT NULL UNIQUE,
                    Email TEXT NOT NULL UNIQUE,
                    PasswordHash TEXT NOT NULL,
                    PasswordSalt TEXT NOT NULL,
                    IsAdmin INTEGER NOT NULL,
                    FailedLoginCount INTEGER NOT NULL,
                    LockoutEndUtc TEXT NULL,
                    CreatedUtc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Files (
                    Id TEXT PRIMARY KEY,
                    OwnerUserId TEXT NOT NULL,
                    OriginalName TEXT NOT NULL,
                    StoredName TEXT NOT NULL UNIQUE,
                    ContentType TEXT NOT NULL,
                    SizeBytes INTEGER NOT NULL,
                    CreatedUtc TEXT NOT NULL,
                    FOREIGN KEY (OwnerUserId) REFERENCES Users(Id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS ShareLinks (
                    Id TEXT PRIMARY KEY,
                    FileId TEXT NOT NULL,
                    CreatedByUserId TEXT NOT NULL,
                    Token TEXT NOT NULL UNIQUE,
                    ExpiresUtc TEXT NOT NULL,
                    PasswordHash TEXT NOT NULL,
                    PasswordSalt TEXT NOT NULL,
                    CanDownload INTEGER NOT NULL,
                    RevokedUtc TEXT NULL,
                    AccessGrantToken TEXT NOT NULL DEFAULT '',
                    AccessGrantExpiresUtc TEXT NULL,
                    FOREIGN KEY (FileId) REFERENCES Files(Id) ON DELETE CASCADE,
                    FOREIGN KEY (CreatedByUserId) REFERENCES Users(Id) ON DELETE CASCADE
                );

                CREATE TABLE IF NOT EXISTS AuditLogs (
                    Id TEXT PRIMARY KEY,
                    UserId TEXT NULL,
                    Username TEXT NOT NULL,
                    Action TEXT NOT NULL,
                    IpAddress TEXT NOT NULL,
                    Target TEXT NOT NULL,
                    Details TEXT NOT NULL,
                    TimestampUtc TEXT NOT NULL
                );

                CREATE TABLE IF NOT EXISTS Sessions (
                    Id TEXT PRIMARY KEY,
                    UserId TEXT NOT NULL,
                    ExpiresUtc TEXT NOT NULL,
                    LastSeenUtc TEXT NOT NULL,
                    FOREIGN KEY (UserId) REFERENCES Users(Id) ON DELETE CASCADE
                );
                """;
            command.ExecuteNonQuery();
        }
    }

    public IReadOnlyList<AppUser> Users()
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT Id, Username, Email, PasswordHash, PasswordSalt, IsAdmin, FailedLoginCount, LockoutEndUtc, CreatedUtc
                FROM Users
                ORDER BY CreatedUtc ASC;
                """;
            using var reader = command.ExecuteReader();
            return ReadUsers(reader);
        }
    }

    public IReadOnlyList<StoredFile> Files()
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT Id, OwnerUserId, OriginalName, StoredName, ContentType, SizeBytes, CreatedUtc
                FROM Files
                ORDER BY CreatedUtc DESC;
                """;
            using var reader = command.ExecuteReader();
            return ReadFiles(reader);
        }
    }

    public IReadOnlyList<StoredFile> SearchFiles(Guid? ownerUserId, string searchTerm)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();

            if (ownerUserId.HasValue)
            {
                command.CommandText = """
                    SELECT Id, OwnerUserId, OriginalName, StoredName, ContentType, SizeBytes, CreatedUtc
                    FROM Files
                    WHERE OwnerUserId = $ownerUserId
                      AND lower(OriginalName) LIKE lower($searchPattern) ESCAPE '\'
                    ORDER BY CreatedUtc DESC;
                    """;
                command.Parameters.AddWithValue("$ownerUserId", ownerUserId.Value.ToString());
            }
            else
            {
                command.CommandText = """
                    SELECT Id, OwnerUserId, OriginalName, StoredName, ContentType, SizeBytes, CreatedUtc
                    FROM Files
                    WHERE lower(OriginalName) LIKE lower($searchPattern) ESCAPE '\'
                    ORDER BY CreatedUtc DESC;
                    """;
            }

            command.Parameters.AddWithValue("$searchPattern", $"%{EscapeLikePattern(searchTerm)}%");
            using var reader = command.ExecuteReader();
            return ReadFiles(reader);
        }
    }

    public IReadOnlyList<ShareLink> ShareLinks()
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT Id, FileId, CreatedByUserId, Token, ExpiresUtc, PasswordHash, PasswordSalt, CanDownload, RevokedUtc, AccessGrantToken, AccessGrantExpiresUtc
                FROM ShareLinks
                ORDER BY ExpiresUtc DESC;
                """;
            using var reader = command.ExecuteReader();
            return ReadShareLinks(reader);
        }
    }

    public IReadOnlyList<AuditLogEntry> AuditLogs()
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT Id, UserId, Username, Action, IpAddress, Target, Details, TimestampUtc
                FROM AuditLogs
                ORDER BY TimestampUtc DESC
                LIMIT 1000;
                """;
            using var reader = command.ExecuteReader();
            return ReadAuditLogs(reader);
        }
    }

    public AppUser? FindUserByUsername(string username)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT Id, Username, Email, PasswordHash, PasswordSalt, IsAdmin, FailedLoginCount, LockoutEndUtc, CreatedUtc
                FROM Users
                WHERE lower(Username) = lower($username)
                LIMIT 1;
                """;
            command.Parameters.AddWithValue("$username", username);
            using var reader = command.ExecuteReader();
            return reader.Read() ? ReadUser(reader) : null;
        }
    }

    public AppUser? FindUserById(Guid userId)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT Id, Username, Email, PasswordHash, PasswordSalt, IsAdmin, FailedLoginCount, LockoutEndUtc, CreatedUtc
                FROM Users
                WHERE Id = $id
                LIMIT 1;
                """;
            command.Parameters.AddWithValue("$id", userId.ToString());
            using var reader = command.ExecuteReader();
            return reader.Read() ? ReadUser(reader) : null;
        }
    }

    public AppUser CreateUser(string username, string email, string passwordHash, string passwordSalt)
    {
        lock (_sync)
        {
            var firstUser = !Users().Any();
            var user = new AppUser
            {
                Username = username,
                Email = email,
                PasswordHash = passwordHash,
                PasswordSalt = passwordSalt,
                IsAdmin = firstUser
            };

            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO Users (Id, Username, Email, PasswordHash, PasswordSalt, IsAdmin, FailedLoginCount, LockoutEndUtc, CreatedUtc)
                VALUES ($id, $username, $email, $passwordHash, $passwordSalt, $isAdmin, $failedLoginCount, $lockoutEndUtc, $createdUtc);
                """;
            BindUser(command, user);
            command.ExecuteNonQuery();
            return user;
        }
    }

    public void UpdateUser(AppUser user)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE Users
                SET Username = $username,
                    Email = $email,
                    PasswordHash = $passwordHash,
                    PasswordSalt = $passwordSalt,
                    IsAdmin = $isAdmin,
                    FailedLoginCount = $failedLoginCount,
                    LockoutEndUtc = $lockoutEndUtc
                WHERE Id = $id;
                """;
            BindUser(command, user);
            command.ExecuteNonQuery();
        }
    }

    public StoredFile AddFile(StoredFile file)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO Files (Id, OwnerUserId, OriginalName, StoredName, ContentType, SizeBytes, CreatedUtc)
                VALUES ($id, $ownerUserId, $originalName, $storedName, $contentType, $sizeBytes, $createdUtc);
                """;
            command.Parameters.AddWithValue("$id", file.Id.ToString());
            command.Parameters.AddWithValue("$ownerUserId", file.OwnerUserId.ToString());
            command.Parameters.AddWithValue("$originalName", file.OriginalName);
            command.Parameters.AddWithValue("$storedName", file.StoredName);
            command.Parameters.AddWithValue("$contentType", file.ContentType);
            command.Parameters.AddWithValue("$sizeBytes", file.SizeBytes);
            command.Parameters.AddWithValue("$createdUtc", file.CreatedUtc.UtcDateTime.ToString("O"));
            command.ExecuteNonQuery();
            return file;
        }
    }

    public StoredFile? FindFile(Guid fileId)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT Id, OwnerUserId, OriginalName, StoredName, ContentType, SizeBytes, CreatedUtc
                FROM Files
                WHERE Id = $id
                LIMIT 1;
                """;
            command.Parameters.AddWithValue("$id", fileId.ToString());
            using var reader = command.ExecuteReader();
            return reader.Read() ? ReadFile(reader) : null;
        }
    }

    public ShareLink AddShareLink(ShareLink shareLink)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO ShareLinks (Id, FileId, CreatedByUserId, Token, ExpiresUtc, PasswordHash, PasswordSalt, CanDownload, RevokedUtc, AccessGrantToken, AccessGrantExpiresUtc)
                VALUES ($id, $fileId, $createdByUserId, $token, $expiresUtc, $passwordHash, $passwordSalt, $canDownload, $revokedUtc, $accessGrantToken, $accessGrantExpiresUtc);
                """;
            BindShareLink(command, shareLink);
            command.ExecuteNonQuery();
            return shareLink;
        }
    }

    public void UpdateShareLink(ShareLink shareLink)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE ShareLinks
                SET ExpiresUtc = $expiresUtc,
                    PasswordHash = $passwordHash,
                    PasswordSalt = $passwordSalt,
                    CanDownload = $canDownload,
                    RevokedUtc = $revokedUtc,
                    AccessGrantToken = $accessGrantToken,
                    AccessGrantExpiresUtc = $accessGrantExpiresUtc
                WHERE Id = $id;
                """;
            BindShareLink(command, shareLink);
            command.ExecuteNonQuery();
        }
    }

    public ShareLink? FindShareLinkByToken(string token)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT Id, FileId, CreatedByUserId, Token, ExpiresUtc, PasswordHash, PasswordSalt, CanDownload, RevokedUtc, AccessGrantToken, AccessGrantExpiresUtc
                FROM ShareLinks
                WHERE Token = $token
                LIMIT 1;
                """;
            command.Parameters.AddWithValue("$token", token);
            using var reader = command.ExecuteReader();
            return reader.Read() ? ReadShareLink(reader) : null;
        }
    }

    public void RevokeUserShareLinks(Guid userId)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                UPDATE ShareLinks
                SET RevokedUtc = $revokedUtc
                WHERE CreatedByUserId = $userId
                  AND RevokedUtc IS NULL;
                """;
            command.Parameters.AddWithValue("$revokedUtc", DateTimeOffset.UtcNow.UtcDateTime.ToString("O"));
            command.Parameters.AddWithValue("$userId", userId.ToString());
            command.ExecuteNonQuery();
        }
    }

    public AppSession CreateSession(Guid userId, TimeSpan inactivityWindow)
    {
        lock (_sync)
        {
            var session = new AppSession
            {
                UserId = userId,
                ExpiresUtc = DateTimeOffset.UtcNow.Add(inactivityWindow)
            };

            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = """
                INSERT INTO Sessions (Id, UserId, ExpiresUtc, LastSeenUtc)
                VALUES ($id, $userId, $expiresUtc, $lastSeenUtc);
                """;
            command.Parameters.AddWithValue("$id", session.Id.ToString());
            command.Parameters.AddWithValue("$userId", session.UserId.ToString());
            command.Parameters.AddWithValue("$expiresUtc", session.ExpiresUtc.UtcDateTime.ToString("O"));
            command.Parameters.AddWithValue("$lastSeenUtc", session.LastSeenUtc.UtcDateTime.ToString("O"));
            command.ExecuteNonQuery();
            return session;
        }
    }

    public bool ValidateAndRefreshSession(Guid sessionId, Guid userId, TimeSpan inactivityWindow)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var getCommand = connection.CreateCommand();
            getCommand.CommandText = """
                SELECT ExpiresUtc
                FROM Sessions
                WHERE Id = $id AND UserId = $userId
                LIMIT 1;
                """;
            getCommand.Parameters.AddWithValue("$id", sessionId.ToString());
            getCommand.Parameters.AddWithValue("$userId", userId.ToString());
            var raw = getCommand.ExecuteScalar() as string;
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            var expiresUtc = ParseDateTimeOffset(raw);
            if (expiresUtc <= DateTimeOffset.UtcNow)
            {
                DeleteSession(sessionId);
                return false;
            }

            using var updateCommand = connection.CreateCommand();
            updateCommand.CommandText = """
                UPDATE Sessions
                SET LastSeenUtc = $lastSeenUtc,
                    ExpiresUtc = $expiresUtc
                WHERE Id = $id;
                """;
            updateCommand.Parameters.AddWithValue("$id", sessionId.ToString());
            updateCommand.Parameters.AddWithValue("$lastSeenUtc", DateTimeOffset.UtcNow.UtcDateTime.ToString("O"));
            updateCommand.Parameters.AddWithValue("$expiresUtc", DateTimeOffset.UtcNow.Add(inactivityWindow).UtcDateTime.ToString("O"));
            updateCommand.ExecuteNonQuery();
            return true;
        }
    }

    public void DeleteSession(Guid sessionId)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Sessions WHERE Id = $id;";
            command.Parameters.AddWithValue("$id", sessionId.ToString());
            command.ExecuteNonQuery();
        }
    }

    public void DeleteSessionsForUser(Guid userId)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var command = connection.CreateCommand();
            command.CommandText = "DELETE FROM Sessions WHERE UserId = $userId;";
            command.Parameters.AddWithValue("$userId", userId.ToString());
            command.ExecuteNonQuery();
        }
    }

    public void DeleteUser(Guid userId)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var selectFiles = connection.CreateCommand();
            selectFiles.CommandText = "SELECT StoredName FROM Files WHERE OwnerUserId = $userId;";
            selectFiles.Parameters.AddWithValue("$userId", userId.ToString());
            using var reader = selectFiles.ExecuteReader();
            var storedNames = new List<string>();
            while (reader.Read())
            {
                storedNames.Add(reader.GetString(0));
            }
            reader.Close();

            foreach (var storedName in storedNames)
            {
                var path = Path.Combine(PrivateStoragePath, storedName);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }

            using var transaction = connection.BeginTransaction();

            using var deleteShares = connection.CreateCommand();
            deleteShares.Transaction = transaction;
            deleteShares.CommandText = """
                DELETE FROM ShareLinks
                WHERE CreatedByUserId = $userId
                   OR FileId IN (SELECT Id FROM Files WHERE OwnerUserId = $userId);
                """;
            deleteShares.Parameters.AddWithValue("$userId", userId.ToString());
            deleteShares.ExecuteNonQuery();

            using var deleteFiles = connection.CreateCommand();
            deleteFiles.Transaction = transaction;
            deleteFiles.CommandText = "DELETE FROM Files WHERE OwnerUserId = $userId;";
            deleteFiles.Parameters.AddWithValue("$userId", userId.ToString());
            deleteFiles.ExecuteNonQuery();

            using var deleteSessions = connection.CreateCommand();
            deleteSessions.Transaction = transaction;
            deleteSessions.CommandText = "DELETE FROM Sessions WHERE UserId = $userId;";
            deleteSessions.Parameters.AddWithValue("$userId", userId.ToString());
            deleteSessions.ExecuteNonQuery();

            using var deleteUser = connection.CreateCommand();
            deleteUser.Transaction = transaction;
            deleteUser.CommandText = "DELETE FROM Users WHERE Id = $userId;";
            deleteUser.Parameters.AddWithValue("$userId", userId.ToString());
            deleteUser.ExecuteNonQuery();

            transaction.Commit();
        }
    }

    public void AddAudit(AuditLogEntry entry)
    {
        lock (_sync)
        {
            using var connection = OpenConnection();
            using var transaction = connection.BeginTransaction();

            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = """
                INSERT INTO AuditLogs (Id, UserId, Username, Action, IpAddress, Target, Details, TimestampUtc)
                VALUES ($id, $userId, $username, $action, $ipAddress, $target, $details, $timestampUtc);
                """;
            insert.Parameters.AddWithValue("$id", entry.Id.ToString());
            insert.Parameters.AddWithValue("$userId", entry.UserId?.ToString() ?? (object)DBNull.Value);
            insert.Parameters.AddWithValue("$username", entry.Username);
            insert.Parameters.AddWithValue("$action", entry.Action);
            insert.Parameters.AddWithValue("$ipAddress", entry.IpAddress);
            insert.Parameters.AddWithValue("$target", entry.Target);
            insert.Parameters.AddWithValue("$details", entry.Details);
            insert.Parameters.AddWithValue("$timestampUtc", entry.TimestampUtc.UtcDateTime.ToString("O"));
            insert.ExecuteNonQuery();

            using var trim = connection.CreateCommand();
            trim.Transaction = transaction;
            trim.CommandText = """
                DELETE FROM AuditLogs
                WHERE Id IN (
                    SELECT Id
                    FROM AuditLogs
                    ORDER BY TimestampUtc DESC
                    LIMIT -1 OFFSET 1000
                );
                """;
            trim.ExecuteNonQuery();

            transaction.Commit();
        }
    }

    public static string NewToken() => Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
    public static string NewStoredName(string originalName) => $"{Guid.NewGuid()}{Path.GetExtension(originalName).ToLowerInvariant()}";

    private static string EscapeLikePattern(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("%", "\\%", StringComparison.Ordinal)
            .Replace("_", "\\_", StringComparison.Ordinal);
    }

    private SqliteConnection OpenConnection()
    {
        var connection = new SqliteConnection(ConnectionString);
        connection.Open();
        return connection;
    }

    private static void BindUser(SqliteCommand command, AppUser user)
    {
        command.Parameters.AddWithValue("$id", user.Id.ToString());
        command.Parameters.AddWithValue("$username", user.Username);
        command.Parameters.AddWithValue("$email", user.Email);
        command.Parameters.AddWithValue("$passwordHash", user.PasswordHash);
        command.Parameters.AddWithValue("$passwordSalt", user.PasswordSalt);
        command.Parameters.AddWithValue("$isAdmin", user.IsAdmin ? 1 : 0);
        command.Parameters.AddWithValue("$failedLoginCount", user.FailedLoginCount);
        command.Parameters.AddWithValue("$lockoutEndUtc", user.LockoutEndUtc?.UtcDateTime.ToString("O") ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$createdUtc", user.CreatedUtc.UtcDateTime.ToString("O"));
    }

    private static void BindShareLink(SqliteCommand command, ShareLink shareLink)
    {
        command.Parameters.AddWithValue("$id", shareLink.Id.ToString());
        command.Parameters.AddWithValue("$fileId", shareLink.FileId.ToString());
        command.Parameters.AddWithValue("$createdByUserId", shareLink.CreatedByUserId.ToString());
        command.Parameters.AddWithValue("$token", shareLink.Token);
        command.Parameters.AddWithValue("$expiresUtc", shareLink.ExpiresUtc.UtcDateTime.ToString("O"));
        command.Parameters.AddWithValue("$passwordHash", shareLink.PasswordHash);
        command.Parameters.AddWithValue("$passwordSalt", shareLink.PasswordSalt);
        command.Parameters.AddWithValue("$canDownload", shareLink.CanDownload ? 1 : 0);
        command.Parameters.AddWithValue("$revokedUtc", shareLink.RevokedUtc?.UtcDateTime.ToString("O") ?? (object)DBNull.Value);
        command.Parameters.AddWithValue("$accessGrantToken", shareLink.AccessGrantToken);
        command.Parameters.AddWithValue("$accessGrantExpiresUtc", shareLink.AccessGrantExpiresUtc?.UtcDateTime.ToString("O") ?? (object)DBNull.Value);
    }

    private static IReadOnlyList<AppUser> ReadUsers(SqliteDataReader reader)
    {
        var users = new List<AppUser>();
        while (reader.Read())
        {
            users.Add(ReadUser(reader));
        }
        return users;
    }

    private static AppUser ReadUser(SqliteDataReader reader)
    {
        return new AppUser
        {
            Id = ParseGuid(reader.GetString(0)),
            Username = reader.GetString(1),
            Email = reader.GetString(2),
            PasswordHash = reader.GetString(3),
            PasswordSalt = reader.GetString(4),
            IsAdmin = reader.GetInt32(5) == 1,
            FailedLoginCount = reader.GetInt32(6),
            LockoutEndUtc = reader.IsDBNull(7) ? null : ParseDateTimeOffset(reader.GetString(7)),
            CreatedUtc = ParseDateTimeOffset(reader.GetString(8))
        };
    }

    private static IReadOnlyList<StoredFile> ReadFiles(SqliteDataReader reader)
    {
        var files = new List<StoredFile>();
        while (reader.Read())
        {
            files.Add(ReadFile(reader));
        }
        return files;
    }

    private static StoredFile ReadFile(SqliteDataReader reader)
    {
        return new StoredFile
        {
            Id = ParseGuid(reader.GetString(0)),
            OwnerUserId = ParseGuid(reader.GetString(1)),
            OriginalName = reader.GetString(2),
            StoredName = reader.GetString(3),
            ContentType = reader.GetString(4),
            SizeBytes = reader.GetInt64(5),
            CreatedUtc = ParseDateTimeOffset(reader.GetString(6))
        };
    }

    private static IReadOnlyList<ShareLink> ReadShareLinks(SqliteDataReader reader)
    {
        var shareLinks = new List<ShareLink>();
        while (reader.Read())
        {
            shareLinks.Add(ReadShareLink(reader));
        }
        return shareLinks;
    }

    private static ShareLink ReadShareLink(SqliteDataReader reader)
    {
        return new ShareLink
        {
            Id = ParseGuid(reader.GetString(0)),
            FileId = ParseGuid(reader.GetString(1)),
            CreatedByUserId = ParseGuid(reader.GetString(2)),
            Token = reader.GetString(3),
            ExpiresUtc = ParseDateTimeOffset(reader.GetString(4)),
            PasswordHash = reader.GetString(5),
            PasswordSalt = reader.GetString(6),
            CanDownload = reader.GetInt32(7) == 1,
            RevokedUtc = reader.IsDBNull(8) ? null : ParseDateTimeOffset(reader.GetString(8)),
            AccessGrantToken = reader.GetString(9),
            AccessGrantExpiresUtc = reader.IsDBNull(10) ? null : ParseDateTimeOffset(reader.GetString(10))
        };
    }

    private static IReadOnlyList<AuditLogEntry> ReadAuditLogs(SqliteDataReader reader)
    {
        var logs = new List<AuditLogEntry>();
        while (reader.Read())
        {
            logs.Add(new AuditLogEntry
            {
                Id = ParseGuid(reader.GetString(0)),
                UserId = reader.IsDBNull(1) ? null : ParseGuid(reader.GetString(1)),
                Username = reader.GetString(2),
                Action = reader.GetString(3),
                IpAddress = reader.GetString(4),
                Target = reader.GetString(5),
                Details = reader.GetString(6),
                TimestampUtc = ParseDateTimeOffset(reader.GetString(7))
            });
        }
        return logs;
    }

    private static Guid ParseGuid(string raw) => Guid.Parse(raw);
    private static DateTimeOffset ParseDateTimeOffset(string raw) => DateTimeOffset.Parse(raw, null, System.Globalization.DateTimeStyles.RoundtripKind);
}
