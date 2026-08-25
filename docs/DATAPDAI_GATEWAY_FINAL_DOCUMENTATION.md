# DataPdAI.Gateway — Final Technical Documentation

**Audience:** engineers / ops / handover  
**Code basis:** current working tree on `main` (ahead of pushed `33c2dd6`)  
**Labels:** `[CODE VERIFIED]` · `[REQUIRES SERVER]` · `[REQUIRES FRONTEND REPOSITORY]` · `[OPS ONLY]`

---

## 1. Executive Summary

DataPdAI.Gateway is an ASP.NET Core **.NET 8** OpenAI-compatible inference proxy between **DataPdAI.Api** and **vLLM** (`Qwen/Qwen3-4B-AWQ`).

Working-tree status: **CODE COMPLETE** for core Gateway concerns (auth, routing, CB, rate limit, streaming, Docker packaging, Swagger, health/ready, tests).  
Live production redeploy and edge/ops: **SERVER PENDING** / **OPS PENDING**.  
SPA: **FRONTEND PENDING**.

---

## 2. Project Purpose

- Authenticate machine clients with hashed `sk_live_` API keys  
- Route chat/embeddings to healthy GPU nodes  
- Enforce rate limits, circuit breaking, usage recording  
- Expose admin JWT APIs for keys/nodes/metrics  
- Remain **server-to-server only** (not browser-facing for product UX)

---

## 3–6. Architecture

```text
Browser
   ↓  user JWT
DataPdAI.Api / BFF     ← AI__ApiKey lives here (server env)
   ↓  Bearer sk_live_
DataPdAI.Gateway       ← SQL Server (Gateway DB)
   ↓  http://datapdai-vllm:8000   (Docker DNS — NOT localhost inside containers)
vLLM
   ↓
Qwen/Qwen3-4B-AWQ
```

| Concern | Where |
|---------|--------|
| User auth | DataPdAI.Api |
| Gateway API key | Api server env → Gateway validates hash |
| Model routing / node health / CB / rate limit | Gateway |
| Persistence | Gateway SQL (`GatewayDatabase`) |
| Streaming | Gateway ↔ vLLM SSE pass-through; Api may re-SSE to browser |

**Reference Docker:** `Dockerfile` + `docker-compose.reference.yml` on `datapdai-network`.  
**Historical prod layout [REQUIRES SERVER]:** `datapdai-gateway-test` `:5065→5064`, `datapdai-vllm`:8000, `datapdai-sql`:1433.

---

## 7. Database

EF Core SQL Server; `MigrateAsync` + seed on startup.  
Tables include ApiKeys (hash, expiry, allowed models), GpuNodes, Models, usage.  
**Seed:** creates Local-GPU with `http://datapdai-vllm:8000` only if missing; **does not overwrite** existing BaseUrl.  
Backup/restore: **[OPS ONLY]**

---

## 8–11. Authentication / API keys / Admin JWT / Authorization

| Path class | API key | JWT Admin |
|------------|---------|-----------|
| `/v1/*` | Required | — |
| `/api/admin/*`, `/api/nodes`, `/api/load-balancer`, `/admin/*` | Skipped | Required |
| `/health*`, `/api/auth*`, `/metrics`, `/swagger` | Skipped | Public (swagger if enabled) |

API key create: `POST /api/admin/api-keys` (Admin JWT). Plaintext once; SHA-256 stored.  
`BootstrapKey`: **not implemented**.  
Admin role from `Security:AdminEmails`.

---

## 12. Rate Limiting

In-memory per `key:{apiKeyId}` or `ip:…`. RPM + concurrency from config. 429 + headers.  
Not distributed across replicas.

---

## 13–17. Models / routing / nodes / health / CB

- Default / production model: **`Qwen/Qwen3-4B-AWQ`**  
- `ModelRouting:Aliases` empty (no Qwen3→Qwen2.5)  
- Health worker updates node health  
- `/health/live` process only; `/health` probes nodes; `/health/ready` = SQL + ≥1 healthy node  
- Circuit breaker: Closed → Open → HalfOpen → N successes via **CanExecute between probes** → Closed

---

## 18–19. Streaming & OpenAI compatibility

SSE pass-through; `[DONE]`; disconnect cancellation.  

Supported forwarded fields: model, messages, stream, max_tokens, temperature, top_p, stop, presence_penalty, frequency_penalty, tools, tool_choice, response_format, seed, user, chat_template_kwargs.  
Undeclared properties are dropped on DTO rebuild.

---

## 20–24. Endpoints / examples / errors / Swagger

See `docs/GATEWAY_API.md`.  
Swagger default **off**; enable with `Swagger__Enabled=true`. Schemes: **ApiKey** (`sk_live_`) and **Bearer** (JWT) attached per operation.

---

## 25–27. Logging / Metrics / Observability

Serilog console + request logging.  
Prometheus `GET /metrics` **unauthenticated** — restrict via Docker network / firewall / reverse proxy **[OPS ONLY]**.

---

## 28–30. Configuration / env / secrets

Required in Production: `ConnectionStrings__GatewayDatabase`, `Jwt__Key` (≥32, not `CHANGE_ME`), `ApiKey:Enabled=true`.  
Also set: `Security__AdminEmails__0`, optional CORS origins, `Swagger__Enabled`.  
Never commit `appsettings.Local.json`. Use `.env.example` / compose env.

---

## 31–34. Migrations / seed / Docker / networking

Migrations applied at boot.  
Dockerfile: multi-stage .NET 8, non-root, port **5064**, healthcheck `/health/live`.  
Compose reference demonstrates SQL + vLLM + Gateway + `datapdai-network`. **Not** a blind production replace.

---

## 35–36. Security / performance

No AllowAnyOrigin in Production when CORS empty. Keys hashed. Credentials not forwarded to vLLM.  
Single-node rate limiter; horizontal scale needs sticky or external limiter.

---

## 37–38. Testing / E2E

**[CODE VERIFIED]** `dotnet test -c Release` → **105 passed / 0 failed**.  
Historical live smoke (models/chat/stream/SDK): treat as prior evidence; **re-verify after redeploy [REQUIRES SERVER]**.

---

## 39. Bugs fixed (selected)

| Issue | Fix |
|-------|-----|
| Rate limit used `Items["ApiKey"]` | Use `ApiClient` id |
| Qwen3 aliased to Qwen2.5 | Empty aliases; Qwen3 defaults |
| HalfOpen stuck after first success | Allow probes while successes &lt; threshold |
| JWT admin blocked by API-key middleware | Skip API key on admin surfaces |
| Seed localhost for Docker | Default `datapdai-vllm:8000` for new nodes |
| Limited OpenAI fields | Extended DTO + null-omit serialize |

---

## 40–42. Deploy / rollback / backup

Build image from git SHA → run with env secrets → smoke. Rollback = previous image tag. Backup SQL **[OPS ONLY]**.

---

## 43–45. Limitations / unsupported / remaining

- No BootstrapKey  
- In-memory rate limit  
- Message `content` is string-oriented (not full multimodal schema)  
- Remaining: commit, redeploy, Api E2E, frontend, ops edge — see `PRODUCTION_REMAINING_TASKS.md`

---

## 46–48. DoD / readiness / handover

Gateway **code** DoD met for this release candidate.  
Production complete only after SERVER + FRONTEND + OPS checklists.  
Handover: this doc + `GATEWAY_API.md` + frontend integration doc + remaining tasks.
