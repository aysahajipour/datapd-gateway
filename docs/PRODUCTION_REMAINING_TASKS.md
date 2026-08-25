# DataPdAI.Gateway — Production Remaining Tasks

Statuses reflect **repository code after current working-tree fixes**.  
Live deployment verification: **[REQUIRES SERVER]** · SPA: **[REQUIRES FRONTEND REPOSITORY]** · Edge/TLS/firewall/backup: **[OPS ONLY]**

---

## CODE checklist

- [x] Circuit breaker HalfOpen recovery fixed + state-machine test
- [x] Admin JWT routes skip API-key middleware (consistent path rules)
- [x] Rate-limit bucket uses `ApiClient` id
- [x] Qwen3 not aliased to Qwen2.5; defaults aligned
- [x] OpenAI optional fields forwarded (DTO + null-omit serialize)
- [x] `/health/ready` implemented
- [x] Swagger ApiKey + JWT schemes + per-operation requirements
- [x] Dockerfile (multi-stage, non-root, expose 5064)
- [x] `docker-compose.reference.yml` (no secrets baked in)
- [x] Configuration audited (Production guards for Jwt/ApiKey/DB)
- [x] Tests green (105 passed Release)
- [ ] **Working tree committed** (awaiting explicit approval)
- [ ] **Pushed to remote** (awaiting approval)

---

## SERVER checklist **[REQUIRES SERVER]**

- [ ] Latest image built from approved commit SHA
- [ ] Container healthy (`datapdai-gateway*` / preferred rename off `-test`)
- [ ] Gateway → vLLM on `datapdai-network`
- [ ] DB connectivity
- [ ] `GpuNodes.BaseUrl` = `http://datapdai-vllm:8000` (already verified historically; re-check after redeploy)
- [ ] `GET /health/live` → 200
- [ ] `GET /health` → healthy
- [ ] `GET /health/ready` → ready
- [ ] `GET /v1/models` → includes `Qwen/Qwen3-4B-AWQ`
- [ ] Non-stream chat → 200
- [ ] Stream chat → SSE + `[DONE]`
- [ ] DataPdAI.Api → Gateway E2E (`AI__ApiKey`, `AI__GatewayUrl`)
- [ ] Frontend E2E via Api only **[REQUIRES FRONTEND REPOSITORY]**

---

## OPS checklist **[OPS ONLY]**

- [ ] HTTPS / domain / reverse proxy
- [ ] Firewall: SQL **1433** not public
- [ ] Firewall: vLLM **8000** not public
- [ ] Gateway exposure correct (private or TLS-terminated)
- [ ] `/metrics` restricted (network / proxy ACL)
- [ ] Swagger access policy (`Swagger__Enabled` + ACL)
- [ ] Database backup scheduled
- [ ] Restore test performed
- [ ] `Security__AdminEmails` set
- [ ] Restart policies / resource limits reviewed

---

## P0 — before claiming production complete

| TASK | WHY | APPROVAL |
|------|-----|----------|
| Commit + push current code | HEAD lacks rate-limit/alias/CB/admin fixes | YES |
| Redeploy Gateway image from new SHA | Server must run fixed code | YES |
| Re-smoke models/chat/stream/ready | Confirm deploy | NO |
| Confirm Api `AI__ApiKey` | Product chat | YES (secrets) |

## P1

| TASK | WHY |
|------|-----|
| AdminEmails + create key via API if needed | Key lifecycle |
| Frontend against Api contract | Product UX |
| Metrics/Swagger ACL | Attack surface |

## P2 / P3

| TASK | WHY |
|------|-----|
| Rename container off `-test` | Clarity |
| Distributed rate limiting | Multi-replica |
| Broader message content types (multimodal) | Future OpenAI parity |

---

## Explicit non-goals / do not invent

- Do not claim BootstrapKey exists (not implemented)
- Do not put Gateway keys in browser
- Do not replace production compose blindly — use `docker-compose.reference.yml` as a template
