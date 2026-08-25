# DataPdAI — Frontend Integration & Production Handover

**Audience:** frontend engineers  
**Product API:** DataPdAI.Api only  
**Gateway:** private inference — **never** call from browser in production product UX  

Labels: `[CODE VERIFIED]` · `[REQUIRES SERVER]` · `[REQUIRES FRONTEND REPOSITORY]` · `[OPS ONLY]`

---

## 1–3. Overview & architecture

```text
Browser  →  DataPdAI.Api (user JWT)  →  Gateway (sk_live_ server-side)  →  vLLM → Qwen/Qwen3-4B-AWQ
```

**Must NOT appear in browser bundles / `NEXT_PUBLIC_*` / `VITE_*`:**

- `GATEWAY_API_KEY`, `AI__ApiKey`, `sk_live_…`, `X-API-Key`
- Gateway admin JWT
- Gateway host / port `5065` for product chat
- Direct `/v1/models` or `/v1/chat/completions` on Gateway

---

## 4–8. Auth / session / conversation / chat / streaming

Use DataPdAI.Api:

| Action | Typical path |
|--------|----------------|
| Register / login / refresh / logout | `/api/auth/*` |
| Conversations CRUD | `/api/conversations*` |
| Messages JSON | `POST .../messages` |
| Messages SSE | `POST .../messages/stream` |

Gateway OpenAI contract is for **Api/BFF only** — see `docs/GATEWAY_API.md`.

Streaming UI: consume **Api** SSE; handle deltas, completion, errors, AbortController cancel.

---

## 9–13. Contracts / models / errors

- Model id for production AI: **`Qwen/Qwen3-4B-AWQ`** (prefer Api defaults / responses)  
- Api detailed field docs: `ai-chatbot-platform/docs/FRONTEND_API.md` if present  
- Handle 401 (re-auth), 429 (backoff), 503 (AI unavailable)

---

## 14–19. UX requirements

Loading, streaming append, cancellation, careful retry on POST, rate-limit messaging, Gateway failure → friendly 503 from Api.

---

## 20–24. Env / security / CORS / cookies / Swagger

Frontend env → **Api origin only**.  
CORS on Api. Gateway Swagger is ops/backend only.  
HTTPS for public SPA **[OPS ONLY]**.

---

## 25–28. Checklists & security audit

**Dev/prod frontend checklists:** Api-only base URL; auth; conversations; stream; no Gateway secrets in bundle.

### Browser security audit

**FRONTEND REPOSITORY NOT AVAILABLE FOR CODE-LEVEL AUDIT** in this workspace.  
No SPA sources to scan. Re-audit when SPA repo is provided.

---

## 29–31. Limitations / remaining / DoD

SPA implementation **FRONTEND PENDING**.  
DoD: E2E chat via Api, zero Gateway secrets in client, error states covered, signed off against Api FRONTEND_API + this doc.
