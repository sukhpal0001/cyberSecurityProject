# Phase 7: Deployment Security and Recovery Plan

## Configuration Hardening

Production hardening for this project includes:

- Debug mode disabled in production via `ASPNETCORE_ENVIRONMENT` and `UseExceptionHandler("/Home/Error")`
- Generic error handling for end users with detailed information logged server-side
- Directory listing disabled by default because static files are served only from `wwwroot`
- No default credentials or sample accounts shipped with the app
- Security headers set in middleware:
  - `X-Content-Type-Options: nosniff`
  - `X-Frame-Options: DENY`
  - `Content-Security-Policy: default-src 'self'; style-src 'self' 'unsafe-inline'; script-src 'self'; img-src 'self' data:;`
  - `Referrer-Policy: strict-origin-when-cross-origin`
- HTTPS redirection enabled for every environment
- HSTS enabled outside development

## Development vs Production Configuration

- Development:
  - uses the local HTTPS profile from `launchSettings.json`
  - keeps HSTS off to avoid sticky browser behavior during local testing
  - still redirects HTTP to HTTPS
- Production:
  - runs with `UseExceptionHandler`
  - enables HSTS
  - uses `CookieSecurePolicy.Always`
  - expects the encryption key from environment variables or another secret store

## Dependency Security Scan

See [DEPENDENCY_AUDIT.md](./DEPENDENCY_AUDIT.md).

## Backup and Disaster Recovery Plan

### Critical Data to Back Up

- SQLite database: `SecureShareHubAspNet/App_Data/secure-share.db`
- Encrypted uploaded files: `SecureShareHubAspNet/PrivateStorage/`
- Data protection keys: `SecureShareHubAspNet/App_Data/DataProtectionKeys/`
- Deployment configuration and environment-variable definitions
- Encryption key material from the secret store

### Backup Frequency

- Database backup: every 6 hours
- Encrypted file backup: every 6 hours
- Data protection keys and deployment config: daily and after each change
- Offsite copy: daily

This follows the 3-2-1 rule:

- 3 copies of data
- 2 different storage media or locations
- 1 copy stored offsite

### Recovery Objectives

- Recovery Time Objective (RTO): 4 hours
- Recovery Point Objective (RPO): 6 hours

These values are appropriate for a student project because some interruption is acceptable, but loss of more than one backup cycle would remove too much audit and sharing history.

### Server-Failure Recovery Steps

1. Provision a replacement host with .NET 10 and HTTPS enabled.
2. Restore the latest verified SQLite database backup.
3. Restore `PrivateStorage/` so encrypted file blobs match the database records.
4. Restore `App_Data/DataProtectionKeys/` so existing auth cookies can still be validated if desired.
5. Reconfigure environment secrets, especially `Security__FileEncryptionKey`.
6. Deploy the application build.
7. Run smoke tests: login, upload, download, share link, admin log review.
8. Review audit logs for the outage window and notify stakeholders if needed.
