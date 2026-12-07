# Corporate Server Prototype

Implements device registration, heartbeat, online directory, operator support requests, Host polling and consent decisions. Directory metadata is persisted to a local JSON file mounted in the Docker volume. Requests expire after two minutes.

Not production-ready: shared role tokens, no per-device identities or ACL, no TLS termination, rate limiting or screen transport.
