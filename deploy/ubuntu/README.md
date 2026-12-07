# FRA Server on Ubuntu 24.04

Development deployment target: `192.168.110.118`.
Public endpoint planned: `https://fdm.freedom1.ru:8091`.

## Network layout

- LAN clients: `https://192.168.110.118:8091` (certificate must be trusted and valid for this address, or use the DNS name internally).
- Internet clients: `https://fdm.freedom1.ru:8091`.
- Nginx terminates TLS on TCP port `8091`.
- Docker publishes the FRA API only on `127.0.0.1:18091`, forwarded to container port `8080`.
- Existing FDM website listeners/routes on ports 80/443 are not changed.

Do not expose container port 8080 or host port 18091 to the LAN/Internet. Do not send bearer tokens over plain HTTP.

## Important prototype limitations

- Authentication still uses shared Host and Operator environment tokens. Per-device pairing and user accounts are not implemented yet.
- The API has no production RBAC/ACL, rate limiting or remote-screen transport.
- Do not use this prototype for unattended access or expose it without a trusted TLS reverse proxy.

## Prepare / update on the Ubuntu host

Use the canonical FRA repository (not the older RDP shortcut utility repository):

```bash
sudo mkdir -p /opt/fra-server
sudo chown "$USER":"$USER" /opt/fra-server
git clone https://github.com/mgnkick/FRA.git /opt/fra-server/app
cd /opt/fra-server/app
```

For an existing checkout, update it with `git pull` after confirming its remote is `https://github.com/mgnkick/FRA.git`.

Create deployment secrets if this is a fresh deployment. The legacy shared-token variables are accepted only while `/data/tokens.json` is absent or empty; after the first individual token is created they are disabled automatically:



```bash
cp deploy/ubuntu/.env.example deploy/ubuntu/.env
openssl rand -hex 32
openssl rand -hex 32
chmod 600 deploy/ubuntu/.env
```

Put two different generated values in `deploy/ubuntu/.env`. Never commit or share the real values.

## Build and start

```bash
docker compose -f deploy/ubuntu/docker-compose.yml --env-file deploy/ubuntu/.env up -d --build
docker compose -f deploy/ubuntu/docker-compose.yml ps
curl -fsS http://127.0.0.1:18091/health
```

The health check is local-only and does not validate TLS or remote support functionality.

## Nginx

A reference server block is provided in `nginx-fra-8091.conf.example`. Before enabling it:

1. Install/obtain a valid TLS certificate for `fdm.freedom1.ru`; the private key must remain on the server.
2. Set `ssl_certificate` and `ssl_certificate_key` to the actual certificate paths.
3. Ensure TCP 8091 is allowed by the host firewall and forwarded by the edge router to this server.
4. Validate the config with `sudo nginx -t`, then reload Nginx.
5. Verify from outside the LAN that `https://fdm.freedom1.ru:8091/health` responds with a healthy status.

For LAN clients, internal DNS should resolve `fdm.freedom1.ru` to `192.168.110.118` (split DNS). This lets the same TLS certificate work both inside and outside the office. If internal DNS is unavailable, use a certificate that also covers the LAN name/address; do not disable certificate validation.

## Individual token administration

The server now authenticates individual tokens stored as SHA-256 hashes in `deploy/ubuntu/data/tokens.json`. The directory is mounted at `/data`; keep it root-owned and private.

Install the token helper without replacing the existing `fra` operations command:

```bash
sudo install -m 0755 deploy/ubuntu/fra-token /usr/local/bin/fra-token
sudo install -d -m 0700 deploy/ubuntu/data
```

Commands:

```bash
sudo fra-token tokens
sudo fra-token token add admin "Имя администратора"
sudo fra-token token add host "Рабочая станция KICK-HUNTER" KICK-HUNTER
sudo fra-token token add user "Имя пользователя"
sudo fra-token token revoke TOKEN_ID
sudo fra-token token rotate TOKEN_ID
```

A new secret is printed once only. Copy it into the relevant client/host secure configuration immediately. Never paste it into tickets, chat, shell history, or Git.

- `admin`: may list devices and initiate support requests.
- `host`: may register/heartbeat/poll only the specified Device ID.
- `user`: currently has identity-only access to `/api/me`; it cannot administer or initiate support sessions.

The first individual token switches authentication from the temporary shared environment credentials to the individual token store. Existing Host/Client builds still configured with shared tokens must be updated with their new individual credentials before this bootstrap step. Do not create the first token until you have a safe maintenance window and a way to update both sides.

The existing `fra` command installed locally is not overwritten. To expose these commands as `fra token ...`, its current shell wrapper must be inspected and patched on the server; use `fra-token` until that integration is done.

## Operations

```bash
docker compose -f deploy/ubuntu/docker-compose.yml logs -f fra-server
docker compose -f deploy/ubuntu/docker-compose.yml restart fra-server
docker compose -f deploy/ubuntu/docker-compose.yml down
```
