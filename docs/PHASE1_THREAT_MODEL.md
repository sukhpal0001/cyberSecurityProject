# Phase 1: Project Setup and Threat Modeling

## Technology Stack Selection

- Language/Runtime: C# on .NET 10
- Web Framework: ASP.NET Core MVC
- Database: SQLite via `Microsoft.Data.Sqlite`
- File Storage: Private filesystem storage outside `wwwroot`

## Security Justification

- ASP.NET Core MVC provides anti-forgery validation, Razor output encoding, cookie-auth middleware, centralized authorization policies, and HTTPS middleware.
- SQLite gives the project a real database for user, file, share-link, audit-log, and session records while still being easy to demo locally.
- `Microsoft.Data.Sqlite` commands in `AppDataStore` use parameterized SQL such as `WHERE lower(Username) = lower($username)` so user input is never concatenated into SQL.
- Files are stored in `SecureShareHubAspNet/PrivateStorage/`, which is outside the web root and therefore cannot be fetched directly by URL.
- AES-256-GCM protects uploaded file contents at rest, and the encryption key is read from `Security__FileEncryptionKey` rather than being stored alongside encrypted data.

## STRIDE Threat Model

### Upload and Download Flow

| STRIDE Category | Example Threat | Mitigation in This Project |
| --- | --- | --- |
| Spoofing | An attacker tries to log in as another user or reuse a stolen cookie. | bcrypt password hashes, 30-minute server-side session records, secure cookies, and login lockout after 5 failed attempts. |
| Tampering | An attacker modifies file metadata or uploads a disguised executable. | Extension and MIME allowlists, size limits, server-generated UUID storage names, and AES-GCM integrity protection on encrypted blobs. |
| Repudiation | A user denies uploading, sharing, deleting, or downloading a file. | Audit logs record who, what, when, target, and IP address for security-relevant actions. |
| Information Disclosure | Uploaded files, passwords, or shared data leak through direct URLs or storage exposure. | Files are stored outside the web root, encrypted at rest, served only through authorization checks, and protected by HTTPS. |
| Denial of Service | An attacker floods login attempts or uploads very large files to exhaust storage. | Account lockout, 10 MB upload limit, and authenticated upload endpoints reduce abuse. |
| Elevation of Privilege | A regular user guesses another file ID or calls an admin endpoint directly. | Server-side ownership checks, admin policy enforcement, and `Forbid()` responses block access. |

### Share-Link Generation and Access Flow

| STRIDE Category | Example Threat | Mitigation in This Project |
| --- | --- | --- |
| Spoofing | An attacker guesses a share token. | Share links use 256-bit cryptographically random tokens. |
| Tampering | An attacker alters query values or tries to keep using an expired link. | Link metadata is validated server-side on each request, including expiry and revocation state. |
| Repudiation | A user denies creating a share link or using one. | Audit logs record share creation, password failures, inline views, and downloads. |
| Information Disclosure | A protected share is downloaded without entering the password. | Password-protected shares issue a short-lived HttpOnly access cookie only after successful password verification, and download/view requests require it. |
| Denial of Service | Attackers repeatedly submit wrong share passwords. | Failed share-password attempts are logged for investigation and monitoring. |
| Elevation of Privilege | A view-only share is abused like a full download share. | Each shared request checks the stored `CanDownload` permission before allowing file download. |

## Architecture Diagram

```mermaid
flowchart LR
    Browser["Client Browser"]
    App["ASP.NET Core MVC App"]
    Db[("SQLite Database\nUsers / Files / Sessions / Shares / Audit")]
    Storage["Private Encrypted Storage\nAES-256-GCM blobs"]
    Env["Environment Variables\nSecurity__FileEncryptionKey"]

    Browser -->|"HTTPS + Secure Cookie Auth + CSRF Tokens"| App
    App -->|"Parameterized SQL + RBAC + Session Validation"| Db
    App -->|"Encrypt on upload / decrypt on authorized access"| Storage
    Env -->|"Separate encryption key"| App
```

## Security Controls Labeled on the Diagram

- HTTPS: protects credentials, cookies, and file-transfer traffic in transit.
- Secure cookie authentication: stores only signed auth data in an `HttpOnly`, `Secure`, `SameSite=Lax` cookie.
- CSRF tokens: protect state-changing form posts such as registration, login, share creation, and account deletion.
- Parameterized SQL: prevents SQL injection in the SQLite-backed persistence layer.
- RBAC and ownership checks: enforce admin-only features and stop IDOR on file access.
- AES-256-GCM: encrypts file contents and provides tamper detection.
- Separate key storage: keeps the encryption key out of the database and out of committed source code.
