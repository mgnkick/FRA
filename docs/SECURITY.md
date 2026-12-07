# FRA Security Baseline

- Explicit local consent is required for ordinary support sessions.
- Host must visibly show active sessions and provide a clear disconnect action.
- View screen, control input, clipboard, upload, download and reboot are independent permissions.
- Never treat public FRA ID as an authentication secret.
- Authenticate and encrypt both control and media channels.
- Prefer direct Host-Client networking; relay only encrypted opaque packets.
- Use proven TLS/AEAD implementations, never custom cryptography.
- The current shared-token prototype is not production-ready and must not be exposed to untrusted networks.
