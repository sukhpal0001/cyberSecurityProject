# INFO 8373 Final Project Solution

## Stack

- Language/Runtime: C# / .NET 10
- Web Framework: ASP.NET Core MVC
- Database: SQLite via `Microsoft.Data.Sqlite`
- File Storage: Private filesystem storage outside the web root

## Security Justification

- ASP.NET Core MVC provides anti-forgery protection, Razor auto-encoding, secure cookie authentication, request validation, and centralized middleware for HTTPS and security headers.
- SQLite gives the project a real database for users, files, share links, audit logs, and session records while allowing parameterized SQL instead of string-built queries.
- Files are stored outside `wwwroot` so they cannot be retrieved directly by URL.
- Uploaded content is encrypted with AES-256-GCM before it is written to disk.
- Server-side authorization checks enforce RBAC and prevent IDOR.

## Implemented Requirements

### Phase 1

- STRIDE threat model and architecture documentation are included under `docs/`.
- Security controls include HTTPS redirection, HSTS in non-development, CSP, `X-Content-Type-Options`, `X-Frame-Options`, and `Referrer-Policy`.

### Phase 2

- Registration with username/email validation and duplicate prevention.
- Password policy: 8+ characters with uppercase, lowercase, digit, and special character.
- Passwords are hashed with bcrypt before storage.
- Cookie authentication with `HttpOnly`, `Secure`, `SameSite=Lax`, 30-minute inactivity expiry, and server-side logout invalidation.
- Brute-force protection: account lockout for 15 minutes after 5 failed login attempts.

### Phase 3

- Upload allowlist for `.pdf`, `.docx`, `.png`, `.jpg`, `.jpeg`, `.txt`.
- MIME type and extension validation.
- 10 MB maximum upload size.
- Server-generated UUID storage names.
- Private storage isolation outside the web root.
- Razor output encoding prevents stored XSS when filenames are rendered.
- SQLite queries are parameterized.

### Phase 4

- Roles: regular user and admin.
- Regular users can access only their own files.
- Admin can review all files, review the audit log, unlock users, and manage admin roles.
- Server-side ownership checks prevent direct object reference attacks.
- Share links use 256-bit random tokens, expiry time, optional password protection, inline view, and download permission control.

### Phase 5

- AES-256-GCM encryption at rest with a separate configuration key.
- Decryption occurs only during authorized view/download flows.
- HTTPS redirection enabled.
- HSTS enabled outside development.
- Encryption key is expected through `Security__FileEncryptionKey`.
- `.env.example` is included and `.env` is ignored.

### Phase 6

- Audit logging for registration, login success/failure, lockouts, uploads, downloads, share creation, failed share-password attempts, share views, logout, account deletion, and admin actions.
- Each audit entry records who, what, when, target, details, and IP address.
- Delete-account flow requires password confirmation and removes the user’s files plus associated share links.
- Privacy and retention policy documentation is included under `docs/`.

### Phase 7

- Deployment hardening and backup/recovery documentation are included under `docs/`.
- Dependency audit completed with `dotnet list package --vulnerable --include-transitive`.

## Run Instructions

1. Set `Security__FileEncryptionKey` to a Base64-encoded 32-byte key.
2. Run `dotnet build SecureShareHubAspNet\SecureShareHubAspNet.csproj`
3. Run `dotnet run --project SecureShareHubAspNet\SecureShareHubAspNet.csproj`
4. Open the HTTPS URL shown in the terminal.

## Demo Notes

- The first registered user becomes the admin for the presentation/demo.
- Encrypted files are stored in `SecureShareHubAspNet/PrivateStorage/`.
- SQLite data and audit logs are stored in `SecureShareHubAspNet/App_Data/secure-share.db`.
- Admin audit log page: `/Admin/AuditLog`
- Admin user-management page: `/Admin/Users`
