# FRA Installer and role-based UX

## Product direction

Replace the current technical configuration form with a role-driven Windows installer and a minimal role-specific application experience. The ordinary user must never see bearer tokens or copy technical credentials.

## Installer roles

The installer offers two mutually understandable choices:

1. **Рабочая станция (Host)** — this computer can receive support requests. Default server for the current pilot: `http://192.168.110.118:8091`.
2. **Консоль специалиста (Administrator)** — opens the authorized computer directory and allows the specialist to initiate a support session.
3. Optionally allow both roles on the same machine only as an explicit advanced choice, not as the confusing default.

The selected role is stored in per-machine installation configuration and passed to the application. The app should open directly into the selected experience; it must not show a generic role-selection dashboard on every launch.

## Host installation and enrollment

- The installer detects the configured pilot server and checks its health endpoint.
- It registers the workstation with a stable installation/device ID and a friendly computer name.
- The server issues a unique device credential; the installer/app stores it using Windows DPAPI or Windows Credential Manager.
- Host starts automatically with Windows only if the user/admin opts in, displays a clear "Этот компьютер доступен для поддержки" state, and accepts sessions only after local user consent by default.
- Host settings include "Сменить сервер", which starts a re-pairing flow. The server address is not a prominent ordinary-user setting.
- Existing device IDs cannot be silently overwritten by an unauthenticated registration request. Reinstallation/replacement must use an authenticated recovery or administrator approval flow.

## Administrator installation and unlock

- The installer can show the Administrator option, but selecting it does not grant administrator privileges.
- The user must enter an administrator bootstrap password that is configured on the server by the organization's administrator.
- The server stores only a password hash (Argon2id preferred; PBKDF2-SHA256 acceptable with a strong random salt and calibrated work factor). Never embed a reusable admin password or shared admin token in the client binary.
- The password is sent only over a trusted encrypted channel. The server verifies it and issues an individual, revocable operator credential for this installation/user.
- The operator credential is stored with Windows DPAPI/Credential Manager and renewed/revoked by the server.
- Failed attempts are rate-limited and audited. Bootstrap password can be rotated or disabled after enrollment.
- Administrator console shows the authorized host directory, online/offline state, search/filter, and "Запросить подключение".
- A remote session starts with the host's consent prompt by default. After consent, the specialist receives the permissions explicitly granted by host policy (screen, keyboard/mouse, clipboard, file transfer, reboot, etc.). "Full control" is a set of scoped session permissions, not a way to bypass host consent.
- Unattended access, if ever supported, is a separate opt-in policy configured by an authorized administrator and visibly disclosed on the host.

## Server discovery and addresses

- Pilot server address is currently fixed in the installer to `http://192.168.110.118:8091`.
- Do not use the public reverse-proxy endpoint for this LAN pilot.
- The installer checks `/health` before enrollment.
- Later, support LAN discovery and multiple server selection without changing the role-specific UI.

## Application UI

### Host
- Main status: "Готов к работе" / "Нет связи с сервером" / "Ожидается разрешение".
- Friendly computer name and organization.
- Incoming request card with specialist identity and requested permissions.
- Clear "Разрешить" / "Отклонить" controls.
- Settings: "Сменить сервер", "Имя компьютера", "Запускать вместе с Windows", theme.
- No host/client tokens, raw bearer credentials, or operator directory.

### Administrator console
- Device list with search, online/offline indicator, organization/name.
- Refresh/presence updates and clear connection status.
- Select a host and request a support session.
- Show request state and session permissions.
- Theme selector: System (default), Light, Dark.

## Themes

Persist `System` as the default. `Light` and `Dark` are explicit overrides. System follows Windows app theme and reacts to WM_SETTINGCHANGE / registry preference changes where supported. All controls, dialogs, lists, and installer pages must be legible in all modes.

## Current implementation gap

The current prototype still has manual Host and Operator token fields, uses shared environment tokens, and only queues/approves support requests. It does not yet stream the screen or forward keyboard/mouse input. This document describes the target, not completed functionality.

## Acceptance criteria

- Installer has clear Host and Administrator role choices.
- Host install can enroll against the pilot server without user-visible tokens.
- Administrator access requires a server-verified bootstrap password; no reusable password/token is embedded in the EXE.
- Each Host and Operator credential is unique, revocable, stored protected, and never written to logs.
- Host and Administrator launch into separate role-specific screens.
- Host consent remains required for interactive sessions unless a separately configured unattended policy explicitly applies.
- System/Light/Dark themes work consistently across the app.
- CI builds installer and app artifacts and runs unit/integration tests.
