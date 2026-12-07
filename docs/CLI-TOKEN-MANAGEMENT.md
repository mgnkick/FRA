# FRA local CLI: token management

## Goal

Extend the existing Ubuntu `fra` command menu with local token administration. This CLI is for the server owner over SSH/root or sudo; it is not an HTTP endpoint and must never print existing token secrets.

## Current backend limitation

The current server has only two shared environment variables:
- `FRA_HOST_TOKEN` — shared Host credential.
- `FRA_OPERATOR_TOKEN` — shared Operator credential.

There is no named user/admin token database, no token IDs, no per-token revocation, and no distinction between multiple administrators. The current CLI must not pretend that these features exist.

## Target command UX

```text
fra tokens                  — list token IDs, names, roles, status, created date (never secrets)
fra token add admin NAME    — create an individual administrator token
fra token add user NAME     — create an individual workstation/user token
fra token revoke TOKEN_ID   — revoke a token immediately
fra token rotate TOKEN_ID   — revoke old token and issue replacement
fra token help              — show token commands
```

On creation/rotation, show the secret exactly once and tell the operator to copy it to a secure password manager. Never show it again in `fra tokens`, logs, status, or diagnostics.

## Required backend behavior

- Store only SHA-256 hashes of high-entropy randomly generated bearer secrets; generate at least 256 bits using a cryptographically secure RNG.
- Each record has opaque ID, display name, role (`admin` or `user`), created timestamp, optional last-used timestamp, and revoked timestamp/status.
- Admin and user scopes must be enforced server-side on every endpoint. A user token must not be able to list all devices, create operator requests, create/revoke tokens, or administer the server.
- Admin token management is local CLI only for the initial pilot; require root/sudo and modify the token store atomically with restrictive file permissions.
- The server must reload token changes without logging secrets; if hot reload is not safe, CLI restarts only the FRA container after successful validation.
- Existing `FRA_HOST_TOKEN` and `FRA_OPERATOR_TOKEN` remain supported only as a documented migration path. Migrate them to individually named records, then remove the shared environment-token fallback.
- Audit create/revoke/rotate events without recording token values or hashes in logs.
- Do not embed reusable admin credentials in the Windows installer or client binary.

## Security and operational constraints

- Token store permissions: `0600`, root-owned; parent directory `0700`.
- Never store plaintext bearer tokens on disk.
- Do not include secrets in shell command arguments, process listings, Git, Docker labels, or terminal history.
- Display new token only once on creation; rotation revokes the old token.
- Revocation must take effect on the next authenticated request.
- Back up token metadata securely before migration; backup must contain hashes only.
- Until per-user authorization is implemented, do not issue `user` tokens that receive the current full Operator privileges.

## Acceptance criteria

- `fra tokens` lists metadata only.
- Create admin/user prints one newly generated secret and records only its hash.
- Revocation immediately invalidates the credential.
- A user credential cannot call administrator-only endpoints.
- Restart/redeploy preserves token metadata.
- Existing Host and Admin workflows continue after a controlled migration.
