# Submission Checklist

## Runtime Features Ready in the Repo

- bcrypt password hashing
- Server-side session invalidation with 30-minute inactivity timeout
- Account lockout after 5 failed login attempts
- File upload validation for MIME, extension, and size
- Storage outside the web root with AES-256-GCM encryption at rest
- RBAC, IDOR protection, and secure share links
- Admin audit log and user-management actions
- Delete-account flow with password confirmation and file cleanup
- SQLite-backed persistence with parameterized SQL

## Written Deliverables Added to the Repo

- Threat model and architecture: [PHASE1_THREAT_MODEL.md](./PHASE1_THREAT_MODEL.md)
- Privacy and retention policy: [PHASE6_PRIVACY_AND_RETENTION.md](./PHASE6_PRIVACY_AND_RETENTION.md)
- Deployment hardening and recovery plan: [PHASE7_DEPLOYMENT_RECOVERY.md](./PHASE7_DEPLOYMENT_RECOVERY.md)
- Dependency audit evidence: [DEPENDENCY_AUDIT.md](./DEPENDENCY_AUDIT.md)

## Manual Submission Items Still Needed

- Paste screenshots into the provided PDF
- Record the required 15-20 minute video with live demo
- Zip the source code for submission
