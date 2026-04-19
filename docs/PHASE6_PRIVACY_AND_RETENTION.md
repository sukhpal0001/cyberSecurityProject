# Phase 6: Privacy, Audit Logging, and Compliance

## Audit Logging

The application logs:

- Login attempts, including successful logins, failed logins, and lockouts
- File uploads and downloads
- Share-link creation, failed share-password attempts, inline shared views, and shared downloads
- Account deletion
- Administrative user-management actions

Each entry contains:

- Who: username and optional user ID
- What: action name
- When: UTC timestamp
- From where: IP address
- Target/details: the affected file, user, or token plus a short description

Sensitive data is not logged. Passwords, file contents, and encryption keys never appear in audit records.

## Why Audit Logging Matters

Audit logging supports security investigations, incident response, and accountability. It directly addresses the STRIDE repudiation threat because the application can demonstrate that a specific user account or anonymous share token performed a sensitive action at a specific time from a specific IP address.

## Right to Delete / Right to Erasure

The `Delete My Account` feature:

- Requires the current password for confirmation
- Deletes the user record
- Deletes the user’s encrypted files from private storage
- Deletes related database records
- Removes active sessions
- Deletes or revokes share links tied to the user’s files

## Privacy Regulations

- GDPR (European Union): includes the “right to erasure,” allowing people to request deletion of personal data when the data is no longer necessary, consent is withdrawn, or processing is unlawful.
- PIPEDA (Canada): requires organizations to protect personal information, limit retention to what is necessary, and delete information when it is no longer required for the identified purpose.

## Data Retention Policy

- Inactive account files: retained for 180 days after the last successful login, then eligible for deletion during maintenance review.
- Audit logs: retained for 365 days to support incident response and course-demo evidence.
- Expired share links and metadata: retained for 30 days, then eligible for purge.

## Data-Minimization Rationale

- PIPEDA alignment: retention is limited to what is necessary for the purpose of secure file-sharing and incident review.
- GDPR alignment: expired share metadata and inactive-user files are not retained indefinitely, which reduces unnecessary exposure.

## Operational Notes

- The current demo build enforces account deletion immediately.
- The scheduled retention purge described above is a documented production policy; it would be implemented as a background maintenance job in a production deployment.
