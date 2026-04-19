# Secure Share Hub ASP.NET

## Run

1. Set an environment variable named `Security__FileEncryptionKey` to a Base64-encoded 32-byte key.
2. Open a terminal in the project root.
3. Run `dotnet build SecureShareHubAspNet\SecureShareHubAspNet.csproj`
4. Run `dotnet run --project SecureShareHubAspNet\SecureShareHubAspNet.csproj`
5. Open the HTTPS URL shown in the console.

## Demo Notes

- The first registered account becomes the admin account.
- Uploaded files are stored in `PrivateStorage/` and encrypted before save.
- Application data is stored in `App_Data/secure-share.db`.
- Admin users can open `/Admin/AuditLog`.
- Admin users can open `/Admin/Users` to unlock accounts and manage roles.
- Password policy requires 8+ characters with upper, lower, digit, and special characters.
- Accounts are locked for 15 minutes after 5 failed login attempts.
- Share links use 256-bit random tokens with expiry and optional password protection.
- Password-protected share links require a short-lived HttpOnly access cookie before inline view or download.

## Security Highlights

- bcrypt password hashing
- 30-minute inactivity timeout with server-side session invalidation
- SQLite persistence via parameterized SQL queries
- AES-256-GCM encryption at rest
- HTTPS redirection and HSTS in non-development environments
- CSP, `X-Content-Type-Options`, `X-Frame-Options`, and `Referrer-Policy`
- RBAC, IDOR protection, and audit logging

## Assignment Docs

- [Phase 1 threat model and architecture](../docs/PHASE1_THREAT_MODEL.md)
- [Phase 6 privacy and retention notes](../docs/PHASE6_PRIVACY_AND_RETENTION.md)
- [Phase 7 deployment and recovery plan](../docs/PHASE7_DEPLOYMENT_RECOVERY.md)
- [Dependency audit](../docs/DEPENDENCY_AUDIT.md)
