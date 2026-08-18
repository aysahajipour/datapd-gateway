# DataPdAI Gateway — Frontend Integration Guide

**Audience:** frontend developers integrating with DataPdAI.Gateway  
**Source of truth for this document:** Gateway source at `7cf8a979d8c631f41ce4348b8155cd6c59658a04` plus unit tests.  
**Production runtime:** **NOT VERIFIED** from this workstation.

```text
PRODUCTION STATE: NOT VERIFIED

DEPLOYED COMMIT: UNKNOWN
SOURCE COMMIT: 7cf8a979d8c631f41ce4348b8155cd6c59658a04
PRODUCTION/SOURCE MATCH: NO
PRODUCTION CONFIG VERIFIED: NO
PRODUCTION DB SCHEMA VERIFIED: NO
PRODUCTION RUNTIME VERIFIED: NO
```

SSH to the Production host (`192.168.1.29:22`) timed out. HTTP `http://192.168.1.29:5064/health` timed out. Local `http://127.0.0.1:5064/health` was not listening. Do not treat this Git commit as proof of what is currently serving users.

Required Production observations before treating this guide as a deploy contract are listed in `FRONTEND_INTEGRATION_AUDIT.md`.

---

## 1. Overview

DataPdAI Gateway is an ASP.NET Core 8 OpenAI-compatible proxy in front of vLLM inference nodes.

Frontend work typically uses three credential types:

| Credential | Header | Used for |
| ---------- | ------ | -------- |
| API key | `Authorization: Bearer <API_KEY>` or `X-API-Key: <API_KEY>` | `/v1/models`, `/v1/chat/completions`, `/v1/embeddings` |
| User JWT | `Authorization: Bearer <JWT_TOKEN>` | `/api/nodes`, `/api/load-balancer/*`, `/admin/usage`, `/admin/metrics` |
| Admin JWT | `Authorization: Bearer <JWT_TOKEN>` with role `Admin` | `/api/admin/*` |

A JWT is **not** an API key. Sending a JWT to `/v1/*` is treated as an invalid API key (`401`).

There is **no** logout endpoint and **no** refresh-token endpoint.

---

## 2. Environments

| Environment | How it is selected | Notes from source |
| ----------- | ------------------ | ----------------- |
| Development | `ASPNETCORE_ENVIRONMENT=Development` | OTP delivery is always the in-memory Development provider. Swagger is allowed only if `Swagger:Enabled=true`. CORS allows localhost:3000/5173 when `Cors:AllowedOrigins` is empty. Dev OTP inspect endpoint is available. |
| Production / non-Development | any other environment name | OTP delivery **must** be `Otp:DeliveryProvider=SmsIr` or the process fails at startup. Swagger is **disabled even if** `Swagger:Enabled=true`. CORS with empty `Cors:AllowedOrigins` denies all browser origins. |

Secrets belong in environment variables, `appsettings.Local.json` (gitignored), or user secrets. They are not documented by value.

---

## 3. Base URLs

Use an environment-specific base URL. Do not hardcode a LAN IP.

| Role | Configured default in source | Verified on Production |
| ---- | ---------------------------- | ---------------------- |
| Gateway HTTP (launch profile `http`) | `http://localhost:5064` | **NOT VERIFIED** |
| Historical LAN example | `http://192.168.1.29:5064` | **NOT VERIFIED** (timeout) |
| Docker image | `http://<host>:8080` (`ASPNETCORE_URLS=http://+:8080`) | **NOT VERIFIED** |
| vLLM | `Gateway:InferenceNodeUrl` default `http://localhost:8000` | **NOT VERIFIED** |

Frontend should read `VITE_GATEWAY_URL` / `NEXT_PUBLIC_GATEWAY_URL` (or equivalent). Trailing slashes are not required; paths below are absolute from the Gateway origin.

---

## 4. Authentication Overview

### Two planes

1. **Inference plane (`/v1/*`)** — API key middleware. JWT Bearer scheme is ignored unless the token looks like a JWT (exactly two `.` characters). API keys do not look like JWTs, so they skip JWT validation and must match a hashed key in the database.
2. **Control plane (`/api/*`, `/admin/*`)** — API key middleware **skips** these paths. `[Authorize]` then requires a JWT.

Public (no API key, no JWT), still subject to global rate limiting as `anonymous`:

- `/health`, `/health/live`, `/health/ready`
- `/api/auth/*` (register, login, OTP, Google)
- `/swagger*` (only when Swagger middleware is enabled)
- `/metrics` Prometheus path is skipped by API-key middleware; the scrape endpoint is mapped only if `Gateway:EnableMetrics=true`

### FRONTEND FLOW — choose a credential

Step 1. If the UI is a chat client talking to models: store an API key issued by an admin.  
Step 2. If the UI is login/register/OTP/Google: no credential until a JWT is returned. Store the JWT.  
Step 3. If the UI is an admin console: the JWT must belong to `system@gateway.local` (the only account that receives role `Admin`).  
Step 4. Never put the API key and the JWT in the same `Authorization` header for the wrong plane.

Status: **IMPLEMENTED + unit-tested** for JWT/API-key/admin-role rules. **Production runtime NOT VERIFIED.**

---

## 5. Register

`POST /api/auth/register`  
Auth: Anonymous  
Controller: `AuthController`

### Request JSON

```json
{
  "email": "user@example.com",
  "name": "Ada Lovelace",
  "password": "at-least-8-chars",
  "phoneNumber": "09121234567"
}
```

| Field | Type | Required | Rules |
| ----- | ---- | -------- | ----- |
| `email` | string | YES | trimmed, lowercased; empty → `400` `"Email is required."` |
| `name` | string | YES | trimmed; empty → `400` `"Name is required."` |
| `password` | string | YES | empty → `400`; length `< 8` → `400` `"Password must be at least 8 characters."` |
| `phoneNumber` | string or omitted | NO | if present, must normalize to Iranian `09#########`; duplicate phone → `409` |

### Success

`200`

```json
{ "token": "<JWT_TOKEN>" }
```

Frontend stores the JWT (memory or httpOnly cookie of **your** app — Gateway does not set an auth cookie for register/login).

### Errors

| Status | Body | Cause |
| ------ | ---- | ----- |
| 400 | `{ "error": "<message>" }` | validation |
| 409 | `{ "error": "A user with this email already exists." }` | duplicate email |
| 409 | `{ "error": "This phone number is already registered." }` | duplicate phone |

Verified in source (`AuthService`). Duplicate / invalid-input paths are implemented. **HTTP E2E NOT VERIFIED.**

---

## 6. Login

`POST /api/auth/login`  
Auth: Anonymous

```json
{
  "email": "user@example.com",
  "password": "<PASSWORD>"
}
```

| Field | Required | Rules |
| ----- | -------- | ----- |
| `email` | YES | trimmed, lowercased |
| `password` | YES | verified with BCrypt against `PasswordHash` |

Success: `200` `{ "token": "<JWT_TOKEN>" }` and `LastLogin` is updated.

| Status | Body | Cause |
| ------ | ---- | ----- |
| 400 | `{ "error": "Email is required." }` or `"Password is required."` | empty fields |
| 401 | `{ "error": "Invalid email or password." }` | missing user, inactive user, or wrong password (same message) |

No lockout is implemented.

---

## 7. JWT Usage

### Lifetime

`Jwt:DurationInMinutes` in configuration, default **15**. Values `<= 0` are forced to 15.

### Claims issued (`JwtService`)

| Claim type | Value |
| ---------- | ----- |
| `ClaimTypes.NameIdentifier` | user `Id` (GUID) |
| `ClaimTypes.Name` | email |
| `ClaimTypes.Email` | email |
| `ClaimTypes.Role` = `Admin` | **only** if email equals `system@gateway.local` (case-insensitive) |

Ordinary register/login JWTs have **no** admin role.

### How to send

```http
Authorization: Bearer <JWT_TOKEN>
```

Issuer `Jwt:Issuer` (default `DataPdAI.Gateway`), audience `Jwt:Audience` (default `DataPdAI.Gateway.Admin`). Clock skew 30 seconds.

### Endpoints that require JWT

| Path prefix | Role required |
| ----------- | ------------- |
| `/api/admin/*` | `Admin` |
| `/api/nodes`, `/api/nodes/{name}` | any authenticated JWT |
| `/api/load-balancer/*` | any authenticated JWT |
| `/admin/usage`, `/admin/metrics` | any authenticated JWT (**not** Admin role) |

Missing/invalid JWT → ASP.NET `401`. Wrong role on `/api/admin/*` → `403`. `CreateApiKey` also returns `401` if `NameIdentifier` is not a GUID.

Logout: **NOT IMPLEMENTED**. Frontend discards the token locally.  
Refresh: **NOT IMPLEMENTED**. Re-login, OTP, or Google.

---

## 8. API Key Usage

Required for `/v1/chat/completions`, `/v1/models`, `/v1/embeddings` when `ApiKey:Enabled` is true (default true).

### Headers (first match wins)

1. `Authorization: Bearer <API_KEY>`
2. else `X-API-Key: <API_KEY>`

### Behavior

- Missing → `401` `{ "error": { "message": "Missing API Key", "type": "authentication_error", "code": "invalid_api_key" } }`
- Unknown hash → `401` `"Invalid API Key"`
- Inactive key → `401` `"API Key disabled"`
- Valid key is stored on `HttpContext.Items["ApiClient"]` as `ApiKey` (`Id`, `Name`, `AllowedModels`, …). Raw key is not kept.

Keys are SHA-256 hashed in SQL (`ApiKeys.KeyHash`). The raw value is returned **once** from `POST /api/admin/api-keys`. Frontend must persist it securely; Gateway will not show it again.

Model allow-list: `ModelAuthorizationMiddleware` runs only on `/v1/chat/completions`. If `model` is missing, the request continues. If `model` is present and not in `ApiKey:DefaultAllowedModels`, response is `403`:

```json
{
  "error": {
    "message": "Model access denied",
    "type": "authorization_error",
    "code": "model_not_allowed"
  }
}
```

DB-backed keys currently receive **global** `ApiKey:DefaultAllowedModels`, not a per-key list.

Rate-limit identity: `client:{guid}` for authenticated API keys; otherwise `anonymous`. JWT-only calls share the anonymous bucket.

---

## 9. Models API

`GET /v1/models`  
Auth: **API Key**  
Depends on: vLLM nodes (`NodeManager` + HTTP `GET {node.BaseUrl}/v1/models`)

Success `200`:

```json
{
  "object": "list",
  "data": [
    {
      "id": "<MODEL_ID>",
      "object": "model",
      "created": 1710000000,
      "owned_by": "DataPdAI",
      "backend": "vLLM",
      "node": "Local-GPU",
      "status": "available",
      "capabilities": ["chat", "streaming"],
      "permission": []
    }
  ]
}
```

If every node `/v1/models` call fails, Gateway falls back to configured `CurrentModel` with `backend: "configured"` and `status: "configured"` or `"unavailable"`.

**Do not hardcode the model id.** Populate a selector from `data[].id`. Default configured name in `appsettings.json` is `Qwen/Qwen3-4B-AWQ` — that is a config default, not a guaranteed live model.

Status: **IMPLEMENTED**. Runtime against live vLLM: **NOT VERIFIED**.

---

## 10. Chat Completions

`POST /v1/chat/completions`  
Auth: **API Key**  
Controller: `OpenAIController`  
Depends on: healthy vLLM node

### Swagger vs runtime (discrepancy)

There is **no** Swagger schema filter in `Program.cs`. OpenAPI will expose public properties of `OpenAIChatRequest`, not a five-field subset.

The five fields listed in older frontend notes still exist:

| Field | Type | Required in C# model | Gateway validation | Forwarded to vLLM |
| ----- | ---- | -------------------- | ------------------ | ----------------- |
| `model` | string | defaults to `""` | used for routing and allow-list | rewritten to the routed node's `CurrentModel` when ModelRouter supplies an override |
| `messages` | array | defaults to `[]` | none in Gateway | yes |
| `max_tokens` | number \| null | optional | none | yes |
| `temperature` | number \| null | optional | none | yes |
| `stream` | boolean | default `false` | none | yes |

Additional **modeled and forwarded** fields (not “hidden”; they serialize into the rebuilt body):

- `max_completion_tokens`, `top_p`, `stop`, `presence_penalty`, `frequency_penalty`, `tools`, `tool_choice`, `response_format`, `stream_options`, `chat_template_kwargs`
- `messages[].role`, `messages[].content`
- any extra JSON via `[JsonExtensionData]` on request and message (`user`, `logit_bias`, `name`, …)

Gateway does **not** reject unknown OpenAI fields. It also does **not** validate role enums or non-empty content.

Qwen-only rewrite: if the routed model name contains `"qwen"` (case-insensitive), Gateway **overwrites** `chat_template_kwargs` to `{ "enable_thinking": false }`.

### Messages

Multiple messages are forwarded as-is. `system` / `assistant` / `user` are not filtered. Empty `content` is allowed by the DTO (`string?`). Whether vLLM accepts them is **NOT VERIFIED**.

### Success / errors

Gateway copies upstream status and body. Additional Gateway statuses:

| Status | When |
| ------ | ---- |
| 403 | model not in allow-list |
| 401 | missing/invalid API key |
| 429 | rate limit or (via unhandled `QueueCapacityExceededException` currently mapped as **500** — see Known Limitations) |
| 503 | no healthy node (`type: server_error`, `code: model_unavailable`) |
| 500 | unhandled Gateway exception (`type: gateway_error`) |

Non-stream example (sanitized; extra vLLM fields may appear):

```json
{
  "id": "cmpl-example",
  "object": "chat.completion",
  "created": 1710000000,
  "model": "Qwen/Qwen3-4B-AWQ",
  "choices": [
    {
      "index": 0,
      "message": { "role": "assistant", "content": "Hello." },
      "finish_reason": "stop"
    }
  ],
  "usage": {
    "prompt_tokens": 12,
    "completion_tokens": 4,
    "total_tokens": 16
  }
}
```

Gateway does not normalize the JSON schema of a successful vLLM body; it proxies bytes (via `SseStreamProcessor` even for non-SSE — it copies the stream).

Status: **IMPLEMENTED**. Chat E2E (non-stream): **NOT VERIFIED**.

---

## 11. Chat Streaming

`POST /v1/chat/completions` with `"stream": true`

- Request: same JSON as non-stream, `stream: true`.
- Do **not** use browser `EventSource` (GET-only, no `Authorization` header).
- Use `fetch` + `ReadableStream` + `AbortController`.

When upstream `Content-Type` contains `text/event-stream`, Gateway sets `Cache-Control: no-cache` and `X-Accel-Buffering: no`, then copies bytes and flushes.

Typical vLLM SSE (sanitized):

```text
data: {"id":"cmpl-example","object":"chat.completion.chunk","choices":[{"index":0,"delta":{"role":"assistant"},"finish_reason":null}]}

data: {"id":"cmpl-example","object":"chat.completion.chunk","choices":[{"index":0,"delta":{"content":"Hel"},"finish_reason":null}]}

data: {"id":"cmpl-example","object":"chat.completion.chunk","choices":[{"index":0,"delta":{"content":"lo"},"finish_reason":null}]}

data: {"id":"cmpl-example","object":"chat.completion.chunk","choices":[{"index":0,"delta":{},"finish_reason":"stop"}]}

data: [DONE]

```

Frontend: accumulate `choices[0].delta.content`. Stop on `[DONE]` or connection close. Aborting the fetch cancels the HTTP request (`OperationCanceledException` → empty result if headers already started).

No Gateway-level reconnect. Frontend should not auto-retry a partial stream without user intent.

Status: **IMPLEMENTED** (byte copy). Live SSE E2E: **NOT VERIFIED**.

---

## 12. Embeddings

`POST /v1/embeddings`  
Auth: **API Key**  
Controller: `EmbeddingsController`

The Gateway **does not bind a DTO**. It forwards the raw HTTP request to a routed node (`GatewayService.ForwardAsync`) and copies status/headers/body.

There is no embeddings unit test and no vLLM embeddings E2E from this audit.

```text
EMBEDDINGS: IMPLEMENTED BUT NOT VERIFIED
```

Frontend impact: treat as optional. If vLLM has no embedding model, expect upstream 4xx/5xx or Gateway `503` / `500`.

---

## 13. OTP Authentication

Phone numbers accepted: Iranian mobile, normalized to `09#########` (`+98…`, `98…`, `9…` with 10 digits after optional country code). Invalid → `400` `{ "error": "Invalid phone number." }`.

Defaults (`Otp` section): length 6, expire 2 minutes, resend cooldown 60s, max attempts 5, daily limit 10 per phone.

### Request

`POST /api/auth/otp/request`

```json
{ "phoneNumber": "<PHONE_NUMBER>" }
```

Success `200`:

```json
{ "message": "If the phone number is registered, an OTP has been sent." }
```

The message is **always generic**. It does not confirm that the phone exists. OTP is stored as hash only.

| Status | Body | Frontend action |
| ------ | ---- | --------------- |
| 400 | `{ "error": "Invalid phone number." }` | fix input |
| 429 | `{ "error": "Too many OTP requests. Try again later." }` | daily limit |
| 429 | `{ "error": "Please wait before requesting another code." }` | cooldown; wait `ResendCooldownSeconds` |
| 503 | `{ "error": "Unable to send verification code. Please try again later." }` | SMS/provider failure |

### Verify

`POST /api/auth/otp/verify`

```json
{ "phoneNumber": "<PHONE_NUMBER>", "code": "123456" }
```

Success `200` `{ "token": "<JWT_TOKEN>" }` (marks `PhoneVerified=true`).

| Status | Meaning |
| ------ | ------- |
| 400 | invalid phone or empty code (`"Invalid or expired code."` for empty code) |
| 401 | no challenge, expired, wrong code, used, or **no matching active user** (same generic `"Invalid or expired code."`) |
| 429 | `"Too many attempts. Request a new code."` after `MaxAttempts` |

OTP is for **existing users with that phone**. Register first with `phoneNumber`, then request OTP.

### DEVELOPMENT

`GET /api/auth/otp/dev/latest?phoneNumber=<PHONE_NUMBER>`

- Non-Development → `404` (empty)
- Invalid phone → `400`
- No in-memory code / mismatch / expired → `404`
- Success `200` `{ "phoneNumber": "09*****4567", "code": "<digits>" }` — **dev only**. Never call this from a production frontend.

Development OTP provider does not send SMS. Codes exist in memory + hashed DB row.

### PRODUCTION

Non-Development requires `Otp:DeliveryProvider=SmsIr`. SMS.ir is used when `Sms:Enabled=true` and `Sms:ApiKey` is present; otherwise send throws and the user sees `503`.

```text
OTP SMS E2E: BLOCKED / NOT VERIFIED on Production
```

---

## 14. Google OAuth

| Item | Behavior |
| ---- | -------- |
| Start | `GET /api/auth/google` |
| Callback | `GET /api/auth/google/callback` |
| Disabled / missing ClientId or ClientSecret | `404` |
| Browser | `Challenge` → Google → callback |
| `email_verified` required | yes; otherwise `401` `{ "error": "Google authentication failed." }` |
| Existing `GoogleSubjectId` | login, update `LastLogin` |
| Existing email **without** Google subject | `409` `{ "error": "Google sign-in is not linked to this account." }` — **no auto-link** |
| New email | creates user with random unusable password hash |
| Frontend redirect | if `GoogleAuthentication:FrontendRedirectUrl` is absolute `http`/`https` without fragment/userinfo, `302` to `{url}#token=<JWT_TOKEN>` |
| Else | `200` `{ "token": "<JWT_TOKEN>" }` |

Google access tokens are not persisted (`SaveTokens = false`).

```text
GOOGLE E2E STATUS: BLOCKED
```

Reason: Production Google credentials were not inspected; local Google ClientId/Secret are empty in committed `appsettings.json` (`Enabled: false`). Unit tests cover disabled 404, challenge, linking conflict, unverified email.

Frontend: open `GET /api/auth/google` in the **browser** (full navigation), then read `#token=` or JSON.

---

## 15. Admin APIs

All under `[Authorize(Roles = "Admin")]` + `/api/admin`. Use **Admin JWT**, not a normal user JWT, not an API key.

| Method | Route | Query | Success body (camelCase JSON) |
| ------ | ----- | ----- | ----------------------------- |
| GET | `/api/admin/usage/summary` | — | `totalRequests`, `successfulRequests`, `failedRequests`, `totalTokens`, `averageLatencyMs` |
| GET | `/api/admin/usage/recent` | `limit` default 10 | array of usage records |
| GET | `/api/admin/usage/models` | — | `model`, `requests`, `totalTokens`, `averageLatencyMs` |
| GET | `/api/admin/usage/nodes` | — | `node`, `requests`, `successful`, `failed`, `averageLatencyMs` |
| GET | `/api/admin/usage/daily` | — | `date`, `requests`, `tokens` |
| GET | `/api/admin/nodes` | — | `NodeStatusDto[]` |
| GET | `/api/admin/nodes/healthy` | — | `NodeStatusDto[]` |
| GET | `/api/admin/nodes/{name}` | path `name` | one DTO or `404` `{ "message": "Node not found" }` |
| GET | `/api/admin/metrics` | — | `totalRequests`, `successfulRequests`, `failedRequests`, `activeRequests`, `averageLatencyMs`, `successRate` |
| POST | `/api/admin/api-keys` | body `{ "name": "optional" }` | `{ "name", "apiKey": "<API_KEY>", "message": "Store this API key securely. It will not be shown again." }` |

`NodeStatusDto`: `name`, `baseUrl`, `isHealthy`, `circuitState` (string), `activeRequests`, `maxConcurrentRequests`, `averageLatencyMs`, `consecutiveFailures`, `consecutiveSuccesses`, `lastHealthCheck`.

Usage record fields: `id`, `timestamp`, `apiKey` (may be empty in stored model), `clientName`, `model`, `endpoint`, `node`, `promptTokens`, `completionTokens`, `totalTokens`, `latencyMs`, `statusCode`, `isStreaming`, `requestId`, `errorMessage`.

`401` unauthenticated; `403` authenticated without `Admin`.

---

## 16. Node / Load Balancer APIs

These require **any JWT**. They are **not** Admin-role gated. They are skipped by API-key middleware.

Prefer `/api/admin/nodes*` for admin UI (role-gated). These routes look internal.

| Method | Route | Response |
| ------ | ----- | -------- |
| GET | `/api/nodes` | array of `GpuNode` (see caveats) |
| GET | `/api/nodes/{name}` | one node or `404` `{ "Message": "Node '{name}' not found." }` (**PascalCase `Message`** in anonymous object — ASP.NET still camelCases to `message`) |
| GET | `/api/load-balancer/nodes` | healthy `GpuNode[]` |
| GET | `/api/load-balancer/select` | one node or `404` `{ "message": "No available GPU node" }` |

`GpuNode` JSON includes `name`, `baseUrl`, `priority`, `weight`, `currentModel`, `isHealthy`, `lastHealthCheck`, `currentLoad`, `maxConcurrentRequests`, `activeRequests`, `queueLength`, `gpuMemoryUsage`, `averageLatency`, `circuitState` (**numeric enum** unless a converter is added — none is registered), `consecutiveFailures`, `consecutiveSuccesses`, `circuitOpenedAt`.

Do not use load-balancer `select` from a public chat UI.

### Duplicate / weaker admin surfaces

| Method | Route | Auth | Notes |
| ------ | ----- | ---- | ----- |
| GET | `/admin/usage` | any JWT | full usage dump |
| DELETE | `/admin/usage` | any JWT | clears usage — **destructive** |
| GET | `/admin/metrics` | any JWT | in-memory `GatewayMetrics` including `nodes`, `startedAt`, `uptimeSeconds` |
| DELETE | `/admin/metrics` | any JWT | resets in-memory metrics |

Frontend admin pages should use `/api/admin/*` only.

---

## 17. Health APIs

Anonymous. Useful for ops; optional for the chat UI.

| Route | Meaning | Body |
| ----- | ------- | ---- |
| `GET /health` | always 200 | `{ "status": "healthy", "service": "DataPdAI.Gateway", "timestamp": "<utc>" }` |
| `GET /health/live` | process up | `{ "status": "ok", "timestamp": "<utc>" }` |
| `GET /health/ready` | DB connectable **and** at least one healthy node | `200` `{ "status": "ready", "database": "ok", "healthyNodes": <n>, "timestamp": "<utc>" }` |

Ready `503` variants:

- `{ "status": "not_ready", "database": "unreachable", "timestamp": "..." }`
- `{ "status": "not_ready", "database": "ok", "nodes": "none_healthy", "timestamp": "..." }`
- `{ "status": "not_ready", "database": "error", "timestamp": "..." }`

Frontend: if chat fails, `/health/ready` distinguishes “Gateway up but vLLM down” (`503` + `nodes`) from total outage.

---

## 18. Rate Limits

Configured in `RateLimit` (defaults): `Enabled=true`, `RequestsPerMinute=60`, `MaxConcurrentRequests=5`. Sliding **1-minute** window. In-memory per process (not Redis).

Identity:

- API key present → `client:{ApiClient.Id:N}`
- else → `anonymous` (this includes health, auth, JWT admin)

Headers on every request that hits the middleware:

- `X-RateLimit-Limit`
- `X-RateLimit-Remaining`

On block: `429`, `Retry-After: <seconds>`,

```json
{
  "error": {
    "message": "Rate limit exceeded.",
    "type": "rate_limit_error",
    "retry_after": 1
  }
}
```

Frontend: back off using `Retry-After` or `retry_after`. Concurrent cap also returns `429` with `retry_after` 1.

---

## 19. Error Handling

ASP.NET Core JSON is camelCase for controller results.

Recurring shapes:

**A. Auth `{ error: string }`** — register/login/OTP/Google JSON errors.

**B. OpenAI `{ error: { message, type, code } }`** — API key, model allow-list, chat 503/500.

**C. ProblemDetails** — `app.UseExceptionHandler()` is registered; `ExceptionHandlingMiddleware` is **not** wired in `Program.cs`. Unhandled exceptions outside controllers may be RFC7807 ProblemDetails, not OpenAI errors.

| HTTP | Meaning | Typical cause | Frontend action |
| ---- | ------- | ------------- | --------------- |
| 400 | Bad request | validation, invalid phone | show `error` |
| 401 | Unauthorized | bad JWT, bad/missing API key, OTP mismatch | re-auth or check key |
| 403 | Forbidden | non-admin on `/api/admin`, model not allowed | show permission error |
| 404 | Not found | Google disabled, node name, OTP dev | hide Google or treat as missing |
| 409 | Conflict | duplicate email/phone, Google not linked | ask user to login with password |
| 429 | Rate / OTP cooldown / OTP attempts | see body | wait / new OTP |
| 500 | Gateway error | proxy failure | retry later |
| 503 | Not ready / no node / SMS fail | vLLM or SMS | show “model unavailable” |

---

## 20. Swagger

**Source at `7cf8a97`:** Swagger UI/JSON are mounted only when `IsDevelopment && Swagger:Enabled`.

Production cannot turn Swagger on via `Swagger:Enabled=true`. If a live host still serves `/swagger/index.html`, that host is **not** running this commit’s policy.

When enabled (Development):

- UI: `{BASE_URL}/swagger/index.html`
- Spec: `{BASE_URL}/swagger/v1/swagger.json`
- Authorize: scheme named `Bearer` (HTTP bearer). For `/v1` paste an **API key**, not a user JWT. For `/api/admin` paste an **Admin JWT**.

Do not publish real keys in screenshots.

---

## 21. CORS

`Cors:AllowedOrigins` from configuration.

| Condition | Policy |
| --------- | ------ |
| Non-empty list | those origins, any header, any method |
| Empty + Development | `http://localhost:3000`, `http://localhost:5173`, `http://127.0.0.1:3000`, `http://127.0.0.1:5173` |
| Empty + Production | `SetIsOriginAllowed(_ => false)` — **browser calls from other origins fail** |

`AllowCredentials()` is **not** set. Do not rely on cookies to the Gateway.

**FRONTEND ACTION REQUIRED:** Production must set `Cors:AllowedOrigins` to the real frontend origin(s), or the UI must be same-origin (reverse proxy).

---

## 22. Frontend State Management Recommendations

Suggested modules (framework-neutral):

- `apiClient.ts` — base URL, JSON, error normalize
- `authApi.ts` — register, login, OTP, Google start URL
- `chatApi.ts` — completions + streaming helper
- `modelsApi.ts` — `GET /v1/models`
- `adminApi.ts` — `/api/admin/*` with Admin JWT
- `otpApi.ts` — request/verify (no production call to `/otp/dev/latest`)

Store:

- `apiKey` for inference (secret)
- `jwt` for user session
- `selectedModel` from `/v1/models`
- `messages[]` for multi-turn (send full history each request; Gateway is stateless)

---

## 23. TypeScript Interfaces

These match **Gateway-owned** JSON. vLLM may add extra fields.

```ts
export interface RegisterRequest {
  email: string;
  name: string;
  password: string;
  phoneNumber?: string | null;
}

export interface LoginRequest {
  email: string;
  password: string;
}

export interface OtpRequest {
  phoneNumber: string;
}

export interface OtpVerifyRequest {
  phoneNumber: string;
  code: string;
}

export interface UserAuthResponse {
  token: string;
}

export interface AuthErrorResponse {
  error: string;
}

export interface Model {
  id: string;
  object: "model";
  created: number;
  owned_by: string;
  backend: string;
  node: string;
  status: string;
  capabilities: string[];
  permission: unknown[];
}

export interface ModelsResponse {
  object: "list";
  data: Model[];
}

export interface ChatMessage {
  role: string;
  content?: string | null;
}

export interface ChatRequest {
  model: string;
  messages: ChatMessage[];
  max_tokens?: number | null;
  temperature?: number | null;
  stream?: boolean;
  max_completion_tokens?: number | null;
  top_p?: number | null;
  [key: string]: unknown;
}

export interface Usage {
  prompt_tokens: number;
  completion_tokens: number;
  total_tokens: number;
}

export interface ChatChoice {
  index: number;
  message?: ChatMessage | null;
  finish_reason?: string | null;
}

export interface ChatResponse {
  id?: string | null;
  object?: string | null;
  created: number;
  model?: string | null;
  choices: ChatChoice[];
  usage?: Usage | null;
}

export interface ApiError {
  error: {
    message: string;
    type?: string;
    code?: string;
    retry_after?: number;
  };
}

export interface HealthResponse {
  status: string;
  service?: string;
  timestamp: string;
}

export interface ReadyResponse {
  status: "ready" | "not_ready";
  database?: string;
  nodes?: string;
  healthyNodes?: number;
  timestamp: string;
}
```

---

## 24. Example API Calls

```ts
const BASE_URL = process.env.GATEWAY_BASE_URL!; // e.g. http://localhost:5064
const API_KEY = process.env.GATEWAY_API_KEY!;   // <API_KEY>
const JWT_TOKEN = sessionStorage.getItem("jwt")!; // <JWT_TOKEN>

const models = await fetch(`${BASE_URL}/v1/models`, {
  headers: { Authorization: `Bearer ${API_KEY}` },
});

const login = await fetch(`${BASE_URL}/api/auth/login`, {
  method: "POST",
  headers: { "Content-Type": "application/json" },
  body: JSON.stringify({ email: "user@example.com", password: "<PASSWORD>" }),
});

const chat = await fetch(`${BASE_URL}/v1/chat/completions`, {
  method: "POST",
  headers: {
    Authorization: `Bearer ${API_KEY}`,
    "Content-Type": "application/json",
  },
  body: JSON.stringify({
    model: selectedModelId,
    stream: false,
    messages: [{ role: "user", content: "Hello" }],
  }),
});
```

---

## 25. Streaming Example

```ts
export async function streamChat(params: {
  baseUrl: string;
  apiKey: string;
  model: string;
  messages: ChatMessage[];
  onDelta: (text: string) => void;
  signal?: AbortSignal;
}): Promise<void> {
  const response = await fetch(`${params.baseUrl}/v1/chat/completions`, {
    method: "POST",
    headers: {
      Authorization: `Bearer ${params.apiKey}`,
      "Content-Type": "application/json",
    },
    signal: params.signal,
    body: JSON.stringify({
      model: params.model,
      stream: true,
      messages: params.messages,
    }),
  });

  if (!response.ok || !response.body) {
    throw new Error(`HTTP ${response.status}`);
  }

  const reader = response.body.getReader();
  const decoder = new TextDecoder();
  let buffer = "";

  while (true) {
    const { value, done } = await reader.read();
    if (done) break;
    buffer += decoder.decode(value, { stream: true });
    const parts = buffer.split("\n\n");
    buffer = parts.pop() ?? "";
    for (const part of parts) {
      const line = part.split("\n").find((l) => l.startsWith("data:"));
      if (!line) continue;
      const data = line.slice(5).trim();
      if (data === "[DONE]") return;
      const json = JSON.parse(data);
      const piece = json?.choices?.[0]?.delta?.content;
      if (typeof piece === "string") params.onDelta(piece);
    }
  }
}

const controller = new AbortController();
// controller.abort() on Stop
```

---

## 26. Frontend QA Checklist

AUTH

- [ ] Register
- [ ] Login
- [ ] Wrong password → 401 same message as unknown user
- [ ] Logout locally (no Gateway endpoint)
- [ ] JWT persistence
- [ ] Expired JWT (~15 min) → 401 on JWT routes

MODELS

- [ ] Fetch models with API key
- [ ] Invalid API key → 401
- [ ] Missing API key → 401
- [ ] Display `data[].id`
- [ ] Select model dynamically

CHAT

- [ ] Non-stream chat
- [ ] Stream chat via fetch
- [ ] Multi-turn (send full `messages`)
- [ ] Loading state
- [ ] Cancel via AbortController
- [ ] 401 / 429 / 503 handling
- [ ] vLLM unavailable (`/health/ready` 503 `nodes`)
- [ ] Empty assistant content

OTP

- [ ] Request OTP
- [ ] Cooldown 429
- [ ] Verify OTP
- [ ] Wrong OTP 401
- [ ] Expired OTP 401
- [ ] SMS failure 503
- [ ] Do not call `/otp/dev/latest` in production

GOOGLE

- [ ] Login redirect when enabled
- [ ] Callback `#token=` or JSON
- [ ] Disabled → 404
- [ ] Unlinked email → 409

ADMIN

- [ ] Normal user JWT blocked on `/api/admin` (403)
- [ ] Admin JWT (`system@gateway.local`) allowed
- [ ] Usage / nodes / metrics
- [ ] API key creation; store raw key once

SWAGGER

- [ ] Only in Development per this commit
- [ ] Authorize with the correct credential type

---

## 27. Known Limitations

- Production runtime of this commit was **not** observed.
- Chat success JSON is whatever vLLM returns.
- `QueueCapacityExceededException` is a `GatewayException` 429, but `OpenAIController` catches it as generic `Exception` → **500** `gateway_error`.
- `ExceptionHandlingMiddleware` exists but is unused; `UseExceptionHandler()` may emit ProblemDetails.
- Rate limit is per process, not distributed; JWT routes share `anonymous`.
- Only `system@gateway.local` is Admin.
- CORS default in Production blocks browsers until origins are configured.
- Swagger on Production is off in this source; older deploys may still expose it.
- `/admin/usage` DELETE and `/admin/metrics` DELETE are not Admin-role protected.

---

## 28. Not Implemented / Blocked Features

| Feature | Status |
| ------- | ------ |
| Logout API | NOT IMPLEMENTED |
| Token refresh | NOT IMPLEMENTED |
| Google E2E | BLOCKED (credentials / Production not verified) |
| Production SMS OTP E2E | BLOCKED (not verified; requires SmsIr config) |
| Embeddings E2E | IMPLEMENTED BUT NOT VERIFIED |
| Chat/stream E2E vs live vLLM | NOT VERIFIED |
| Per-key model allow-list in DB | NOT IMPLEMENTED (global `DefaultAllowedModels`) |

---

## 29. Backend Items That Need Frontend Attention

1. Use API keys for `/v1/*` and JWTs for `/api/admin` and other `[Authorize]` routes.
2. Configure Production CORS before shipping a separate-origin SPA.
3. Do not hardcode model ids.
4. Implement streaming with `fetch`, not `EventSource`.
5. Treat Google as optional; handle 404 when disabled.
6. OTP verify only works for users that already have that phone on the account.
7. Admin UI must authenticate as `system@gateway.local` until a richer admin model exists.
8. Assume Swagger is **off** on Production for this commit unless ops prove otherwise.

---

## 30. Final Integration Status

| Area | Status |
| ---- | ------ |
| Register / login / JWT | IMPLEMENTED + unit-tested; HTTP E2E NOT VERIFIED |
| API key inference | IMPLEMENTED + unit-tested; live chat NOT VERIFIED |
| Models / chat / stream | IMPLEMENTED in source; BLOCKED BY EXTERNAL DEPENDENCY (vLLM) for this audit |
| OTP | IMPLEMENTED + unit-tested; Production SMS NOT VERIFIED |
| Google | IMPLEMENTED + unit-tested; E2E BLOCKED |
| Admin | IMPLEMENTED + unit-tested |
| Production deploy contract | NOT VERIFIED |

```text
FRONTEND READY: PARTIAL
```

Core contracts are implemented in source and covered by 76 unit tests. Optional Google/SMS and live vLLM/Production were not verified. A same-origin or CORS-configured frontend can integrate against Development; do not assume Production matches this SHA until SSH/runtime inspection succeeds.

---

### Endpoint status matrix

| Endpoint | Auth | Status | Verified | Frontend Ready | Notes |
| -------- | ---- | ------ | -------- | -------------- | ----- |
| POST /api/auth/register | Anonymous | PARTIAL | Unit tests / source | YES | HTTP E2E not run |
| POST /api/auth/login | Anonymous | PARTIAL | Unit tests / source | YES | |
| GET /api/auth/google | Anonymous | BLOCKED | Unit (disabled=404) | PARTIAL | Needs Google creds |
| GET /api/auth/google/callback | Google then JWT | BLOCKED | Unit | PARTIAL | |
| POST /api/auth/otp/request | Anonymous | PARTIAL | Unit | YES | SMS 503 in prod if provider down |
| POST /api/auth/otp/verify | Anonymous | PARTIAL | Unit | YES | |
| GET /api/auth/otp/dev/latest | Anonymous | PARTIAL | Source | NO in prod | Dev only |
| GET /v1/models | API Key | NOT VERIFIED | Source | YES (contract) | Needs vLLM |
| POST /v1/chat/completions | API Key | NOT VERIFIED | Source | YES (contract) | Needs vLLM |
| POST /v1/embeddings | API Key | NOT VERIFIED | Source only | OPTIONAL | No tests |
| GET /health | Anonymous | NOT VERIFIED | Source | YES | |
| GET /health/live | Anonymous | NOT VERIFIED | Source | YES | |
| GET /health/ready | Anonymous | NOT VERIFIED | Source | YES | 503 if no healthy node |
| GET /api/admin/usage/summary | Admin JWT | PARTIAL | Source | YES | |
| GET /api/admin/usage/recent | Admin JWT | PARTIAL | Source | YES | |
| GET /api/admin/usage/models | Admin JWT | PARTIAL | Source | YES | |
| GET /api/admin/usage/nodes | Admin JWT | PARTIAL | Source | YES | |
| GET /api/admin/usage/daily | Admin JWT | PARTIAL | Source | YES | |
| GET /api/admin/nodes | Admin JWT | PARTIAL | Source | YES | |
| GET /api/admin/nodes/healthy | Admin JWT | PARTIAL | Source | YES | |
| GET /api/admin/nodes/{name} | Admin JWT | PARTIAL | Source | YES | |
| GET /api/admin/metrics | Admin JWT | PARTIAL | Source | YES | |
| POST /api/admin/api-keys | Admin JWT | PARTIAL | Unit | YES | Raw key once |
| GET /api/nodes | JWT | PARTIAL | Source | OPTIONAL | Not Admin-gated |
| GET /api/nodes/{name} | JWT | PARTIAL | Source | OPTIONAL | |
| GET /api/load-balancer/nodes | JWT | PARTIAL | Source | OPTIONAL | Internal |
| GET /api/load-balancer/select | JWT | PARTIAL | Source | NO for public UI | |
| GET /admin/usage | JWT | PARTIAL | Source | NO prefer /api/admin | |
| DELETE /admin/usage | JWT | PARTIAL | Source | NO | Destructive |
| GET /admin/metrics | JWT | PARTIAL | Source | NO prefer /api/admin | |
| DELETE /admin/metrics | JWT | PARTIAL | Source | NO | Destructive |
| Logout | — | NOT IMPLEMENTED | — | — | Client-side only |
| Token refresh | — | NOT IMPLEMENTED | — | — | |
