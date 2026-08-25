# DataPdAI.Gateway — Integration Contract (OpenAI-compatible)

For **BFF / server-side clients** (DataPdAI.Api, backend services, trusted tools).  
**Browser frontends must NOT call Gateway with a shared production API key.** Prefer: Browser → DataPdAI.Api → Gateway.

**[CODE VERIFIED]** against current working tree. Live host behavior: **[REQUIRES SERVER]** / historically smoke-tested separately.

---

## Base URL

| Environment | Example |
|-------------|---------|
| Host local (Docker published port) | `http://127.0.0.1:5065` |
| Inside Docker network | `http://datapdai-gateway:5064` (name may vary; prod historically `datapdai-gateway-test`) |
| Public production | Behind HTTPS reverse proxy only **[OPS ONLY]** |

OpenAI SDK `base_url` must end with `/v1` (e.g. `http://127.0.0.1:5065/v1`).

Swagger (only when `Swagger__Enabled=true`): `http://<host>:<port>/swagger`

---

## Authentication (exact behavior)

| Surface | API key middleware | ASP.NET auth |
|---------|-------------------|--------------|
| `/v1/*` | **Required** (`Bearer sk_live_…` or `X-API-Key`) | N/A |
| `/api/admin/*`, `/api/nodes`, `/api/load-balancer`, `/admin/metrics`, `/admin/usage` | **Skipped** (JWT must not be treated as API key) | **`[Authorize(Roles=Admin)]`** |
| `/health`, `/health/live`, `/health/ready` | Skipped | Anonymous |
| `/api/auth/*` | Skipped | Login/register public; Google optional |
| `/metrics` | Skipped | Anonymous (restrict via network **[OPS ONLY]**) |
| `/swagger` | Skipped | Anonymous when enabled |

### Inference

| Header | Format |
|--------|--------|
| `Authorization` | `Bearer sk_live_...` |
| or `X-API-Key` | `sk_live_...` |

Keys hashed SHA-256 in SQL. Plaintext shown **once** at creation.

### Admin JWT

| Header | Format |
|--------|--------|
| `Authorization` | `Bearer <JWT>` |

From `POST /api/auth/login`. Role `Admin` only if email ∈ `Security:AdminEmails`.

---

## Health

| Endpoint | Meaning | Depends on vLLM? | Depends on SQL? |
|----------|---------|------------------|-----------------|
| `GET /health/live` | Process up | No | No |
| `GET /health` | ≥1 healthy GPU node (probes nodes) | Yes (indirect) | No |
| `GET /health/ready` | SQL connectable **and** ≥1 healthy node | Yes (node health) | Yes |

---

## Models / chat

```http
GET /v1/models
Authorization: Bearer sk_live_...
```

Production model id: **`Qwen/Qwen3-4B-AWQ`**.

```http
POST /v1/chat/completions
Authorization: Bearer sk_live_...
Content-Type: application/json
```

### Supported request fields (forwarded)

| Field | Status |
|-------|--------|
| `model` | Supported |
| `messages` (`role`, `content`) | Supported |
| `stream` | Supported |
| `max_tokens` | Supported |
| `temperature` | Supported |
| `top_p` | Supported |
| `stop` | Supported |
| `presence_penalty` | Supported |
| `frequency_penalty` | Supported |
| `tools` | Supported (JSON passthrough) |
| `tool_choice` | Supported (JSON passthrough) |
| `response_format` | Supported (JSON passthrough) |
| `seed` | Supported |
| `user` | Supported |
| `chat_template_kwargs` | Supported (Gateway may force `enable_thinking=false`) |

Unknown undeclared JSON properties are **not** preserved (DTO rebuild).

### Streaming

- `stream: true` → `text/event-stream`
- SSE chunks from upstream; terminal `data: [DONE]`
- Client disconnect cancels via `CancellationToken`

---

## Rate limiting

Per authenticated API key id (`key:{guid}`); else per IP.  
Headers: `X-RateLimit-Limit`, `X-RateLimit-Remaining`, `Retry-After` on 429.

---

## Docker networking

Inside `datapdai-network`, Gateway must call vLLM at:

`http://datapdai-vllm:8000`

**not** `http://localhost:8000`.

New seed default for Local-GPU uses the Docker DNS name. Existing DB rows are **not** overwritten by seed — update manually if needed **[REQUIRES SERVER]**.

Reference files: `Dockerfile`, `docker-compose.reference.yml` (template — not a blind prod replace).

---

## Admin API keys

```http
POST /api/admin/api-keys
Authorization: Bearer <admin-jwt>
```

Requires Admin role. See Swagger when enabled.

---

## Security reminders

- Browser must not embed `sk_live_`, Gateway URL, or port `5065` for product chat.
- Product path: Browser → **DataPdAI.Api** → Gateway.
- Restrict `/metrics` and Swagger at the edge **[OPS ONLY]**.
