# FRA Server on Ubuntu 24.04

This deployment recipe is for the **development control-plane prototype**, not production remote access.

## Target

The intended host selected for the first internal deployment is `192.168.110.118`.
The container listens on `127.0.0.1:8091` on the host and port `8080` inside Docker.
It does not publish a LAN-facing port. Put an HTTPS reverse proxy in front of it before any client sends bearer tokens.

## Important limitations

- Device directory, requests and decisions are in-memory and disappear on restart.
- Host and operator authentication use shared environment tokens, not individual accounts.
- There is no RBAC/ACL, session ticket, Host/Client GUI, screen stream, input channel, or relay.
- The current Host polling endpoint can return the same unanswered request repeatedly.
- Do not use this prototype for unattended access or expose it directly to a network.

## Prepare on the Ubuntu host

Install Docker Engine and the Compose plugin if they are not already installed. Then:

```bash
sudo mkdir -p /opt/fra-server
sudo chown "$USER":"$USER" /opt/fra-server
git clone --branch fra/product https://github.com/mgnkick/freedom_rdp_app.git /opt/fra-server/app
cd /opt/fra-server/app
cp deploy/ubuntu/.env.example deploy/ubuntu/.env
```

Generate two different secrets and place them in `deploy/ubuntu/.env`:

```bash
openssl rand -hex 32
openssl rand -hex 32
chmod 600 deploy/ubuntu/.env
```

Do not paste real tokens into chat, Git, screenshots, or shell history. Keep the two generated values separate and replace the example placeholders.

## Build and start

```bash
docker compose -f deploy/ubuntu/docker-compose.yml --env-file deploy/ubuntu/.env up -d --build
docker compose -f deploy/ubuntu/docker-compose.yml ps
curl -fsS http://127.0.0.1:8091/health
```

Expected health response includes `"status":"ok"`.

## Reverse proxy

Configure the existing Nginx instance with a dedicated internal hostname and a valid TLS certificate trusted by the workstations. Proxy HTTPS traffic to `http://127.0.0.1:8091`. Do not reuse the FDM hostname or its existing application route. Do not configure plain HTTP access for API clients.

After configuring Nginx, validate the certificate chain and confirm that the API is reachable only over HTTPS from the intended LAN/VPN. The app itself currently has no TLS listener.

## Operations

```bash
docker compose -f deploy/ubuntu/docker-compose.yml logs -f fra-server
docker compose -f deploy/ubuntu/docker-compose.yml restart fra-server
docker compose -f deploy/ubuntu/docker-compose.yml down
```

Do not treat a successful `/health` response as proof that remote support is functional. The Host and Client applications and secure session transport are still to be implemented.
