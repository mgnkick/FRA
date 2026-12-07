# FRA Architecture

Freedom Remote Assistant is an independent native C#/.NET 8 product. It is not the legacy RDP shortcut/diagnostic utility and does not import FRH/Aspia code.

## Corporate mode
A preinstalled Host registers with a local FRA Server. An authenticated Client browses the authorized directory and requests support. Host displays the operator identity and requested permissions; the user explicitly accepts or rejects. After consent, Host and Client should establish an authenticated direct LAN/VPN data channel. The server is control plane, not a default screen relay.

## Public ID mode
Host exposes a public FRA ID. Client can request a session using rendezvous/signalling. Public ID is not a credential. Direct P2P is attempted first; relay is a fallback for NAT/CGNAT/firewall conditions.

## Security
No hidden sessions. Consent is required by default. Screen, input, clipboard, file transfer and reboot permissions are separate. Use established crypto/TLS libraries; do not invent cryptography. Remote media traffic must be end-to-end encrypted; relay should not hold decryption keys.

## Current status
The first control-plane API and role-selectable desktop UI are prototypes. Screen capture, remote input, file transfer, per-user identity, ACL, TLS deployment and production hardening are not yet complete.
