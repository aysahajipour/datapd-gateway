# DataPdAI Gateway — Frontend Integration Audit (backend)

```text
PRODUCTION STATE: NOT VERIFIED

DEPLOYED COMMIT: UNKNOWN
SOURCE COMMIT: 7cf8a979d8c631f41ce4348b8155cd6c59658a04
PRODUCTION/SOURCE MATCH: NO
PRODUCTION CONFIG VERIFIED: NO
PRODUCTION DB SCHEMA VERIFIED: NO
PRODUCTION RUNTIME VERIFIED: NO
```

Mismatch is prominent: this workstation could not inspect `/var/www/DataPdAI-Gateway`, systemd, Docker, Swagger, vLLM, or SQL on Production. SSH `192.168.1.29:22` timed out. HTTP `http://192.168.1.29:5064/health` timed out. Local Gateway on `:5064` was not running.

Do not equate Git HEAD with the live service.

---

## Production observations still required

Run read-only on the Production server. Never print secret values.

```text
[ ] hostname, uname, os-release, uptime, df, free
[ ] nvidia-smi (driver, GPU, VRAM)
[ ] docker version / compose / systemctl status docker
[ ] docker ps -a
[ ] ss -lntp (5064, 5080, 5083, 8000, 1433, 80, 443)
[ ] systemctl status <gateway-unit>  (exact unit name)
[ ] WorkingDirectory and ExecStart from the unit file (no env values)
[ ] Presence-only: /etc/datapdai.env keys exist? (Jwt__Key, ConnectionStrings__GatewayDatabase, ApiKey__BootstrapKey, Sms__ApiKey, GoogleAuthentication__ClientSecret) — names only
[ ] cd /var/www/DataPdAI-Gateway && git rev-parse HEAD && git status && git log -3 --oneline
[ ] git cat-file -t 7cf8a979d8c631f41ce4348b8155cd6c59658a04
[ ] Compare file mtimes of published DataPdAI.Gateway.dll vs git HEAD
[ ] curl -i http://127.0.0.1:<PORT>/health
[ ] curl -i http://127.0.0.1:<PORT>/health/ready
[ ] curl -i http://127.0.0.1:8000/v1/models
[ ] curl -i http://127.0.0.1:<PORT>/swagger/index.html
[ ] curl -i http://127.0.0.1:<PORT>/swagger/v1/swagger.json  (check schema vs OpenAIChatRequest)
[ ] Read-only: SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId
[ ] Chat non-stream and stream against Production with a non-production test key if ops provide one (do not log the key)
```

Expected Git migrations in source (not proof they are applied on Production):

- `20260808184345_InitialCreate_SqlServer`
- `20260810101528_AddUserAuthentication`
- `20260817133751_AddPhoneOtpAuthentication`
- `20260817145038_AddGoogleAuthentication`

---

## Counts

| Metric | Count |
| ------ | ----- |
| Public controller endpoints | 31 |
| Optional Prometheus `MapMetrics` | 1 if `Gateway:EnableMetrics=true` |
| PASS (runtime verified this audit) | 0 |
| PARTIAL (source + unit tests, no HTTP/Production) | 24 |
| BLOCKED (external creds / E2E) | 2 (`/api/auth/google`, `/api/auth/google/callback`) |
| NOT IMPLEMENTED | 2 (logout, token refresh) |
| NOT VERIFIED (implemented, no live call) | 7 (`/v1/*` ×3, `/health` ×3, embeddings already in the 7) |

Endpoint list is in `FRONTEND_INTEGRATION_GUIDE.md` section 30.

Google is implemented in code; E2E is BLOCKED. Dev OTP is implemented; Production SMS is BLOCKED for E2E.

---

## What was inspected (source)

Controllers, `Program.cs` pipeline, API-key / model-auth / rate-limit middleware, JWT, Google, OTP, `OpenAIChatRequest`, `GatewayService`, `RequestBuilder`, `SseStreamProcessor`, `ModelRegistry`, usage/admin DTOs, `appsettings.json` / examples, Dockerfile, 76 unit tests.

No backend code was modified for this audit.

---

## Frontend blockers

### ISSUE: Production CORS default denies all origins
WHY: `Cors:AllowedOrigins` empty + non-Development → `SetIsOriginAllowed(_ => false)`.  
SEVERITY: HIGH for a separate-origin SPA.  
FRONTEND IMPACT: browser `fetch` fails CORS.  
BACKEND FIX REQUIRED? YES (ops must set origins) or frontend same-origin.  
WORKAROUND: reverse-proxy the UI onto the Gateway origin.  
STATUS: source-confirmed; Production config unknown.

### ISSUE: Wrong credential on `/v1` vs `/api/admin`
WHY: API-key middleware treats JWT Bearer as an API key.  
SEVERITY: HIGH (confused clients).  
FRONTEND IMPACT: 401 `invalid_api_key` if JWT sent to chat.  
BACKEND FIX REQUIRED? NO.  
WORKAROUND: document two headers/planes (done).  
STATUS: source-confirmed.

### ISSUE: Admin role is a single hardcoded email
WHY: `JwtService` adds `Admin` only for `system@gateway.local`.  
SEVERITY: HIGH for admin UI.  
FRONTEND IMPACT: registered users cannot call `/api/admin`.  
BACKEND FIX REQUIRED? If product wants more admins, YES.  
WORKAROUND: use the system account JWT.  
STATUS: source-confirmed; unit tests exist.

### ISSUE: Production Swagger policy vs older deploy / docs
WHY: `SwaggerOptions.IsEnabledForEnvironment` = Development **and** flag. Historical commit `f97d077` enabled Swagger in production. User docs still mention `http://<HOST>:5064/swagger`.  
SEVERITY: MEDIUM.  
FRONTEND IMPACT: Swagger URL may 404 on this SHA, or still work on an older binary.  
BACKEND FIX REQUIRED? Only if product wants Production Swagger.  
WORKAROUND: use Development or confirm live binary.  
STATUS: source vs unknown deploy.

### ISSUE: Chat / models / stream need live vLLM
WHY: `NoHealthyNodeException` → 503.  
SEVERITY: HIGH for chat UI.  
FRONTEND IMPACT: empty model list or 503.  
BACKEND FIX REQUIRED? Infra.  
WORKAROUND: `/health/ready`.  
STATUS: NOT VERIFIED on Production.

### ISSUE: Google and SMS are external
WHY: empty committed secrets; Production values not inspected.  
SEVERITY: MEDIUM.  
FRONTEND IMPACT: Google 404; OTP request 503 if SMS disabled.  
BACKEND FIX REQUIRED? Ops config.  
WORKAROUND: password login.  
STATUS: BLOCKED E2E.

### ISSUE: `/admin/usage` and `/admin/metrics` not Admin-role gated
WHY: `[Authorize]` without `Roles`. DELETE is destructive.  
SEVERITY: HIGH (security).  
FRONTEND IMPACT: any JWT can dump/clear usage.  
BACKEND FIX REQUIRED? YES (align with `/api/admin`).  
WORKAROUND: frontend must not call them; still a backend hole.  
STATUS: source-confirmed.

---

## Backend bugs / contract inconsistencies

| Item | Files | Notes |
| ---- | ----- | ----- |
| Queue full → 500 not 429 | `OpenAIController.cs`, `QueueCapacityExceededException.cs` | Controller generic catch maps to 500 `gateway_error`. |
| Unused exception middleware | `ExceptionHandlingMiddleware.cs`, `Program.cs` | `UseExceptionHandler()` only; OpenAI-shaped errors not guaranteed for unhandled exceptions. |
| Swagger shows full `OpenAIChatRequest` | `Program.cs`, `Models/OpenAIChatRequest.cs` | No schema filter; not a 5-field subset. |
| Two OpenAI error types | `Models/OpenAIErrorResponse.cs` vs `Models/OpenAI/OpenAIErrorResponse.cs` | Different properties (`TraceId` only on unused middleware type). |
| `GpuNode.circuitState` numeric | `Models/GpuNode.cs` | No `JsonStringEnumConverter`. Admin DTO uses string. |
| Rate limit anonymous bucket | `RateLimitMiddleware.cs` | JWT/admin/auth share `anonymous`. |
| Per-key model list unused | `DatabaseApiKeyStore.cs` | Always `DefaultAllowedModels`. |
| `DatabaseApiKeyStore.AddAsync` | same | `NotImplementedException`; creation goes through `ApiKeyService` instead. |
| Startup still seeds | `Program.cs`, `DatabaseSeeder.cs` | `MigrateAsync` removed from seed path; seed still mutates Local-GPU / model / bootstrap key on startup. |

---

## Security concerns (no secret values)

- Committed `appsettings.json` has empty strings for JWT key, DB, bootstrap, SMS, Google — presence of **keys**, not values.
- `JwtService.GenerateToken` calls `JwtKeyValidator.Validate(..., isDevelopment: true)`, so placeholder rejection does **not** apply when issuing tokens even in Production. `Program.cs` startup validation uses the real environment flag.
- Dev OTP logs plaintext code in Development only.
- `/api/auth/otp/dev/latest` is 404 outside Development.

---

## Swagger mismatches

1. Intended “simplified” chat schema is **not** implemented as a filter.
2. Swagger Bearer description says “JWT” but `/v1` needs an API key.
3. Production enable-via-config is **false** in current source.

---

## Recommended fixes (backend)

1. Catch `QueueCapacityExceededException` as 429 in `OpenAIController` / embeddings.
2. Wire `UseGlobalExceptionHandling` or drop dead middleware.
3. Restrict `/admin/usage` and `/admin/metrics` to `Admin` (or remove them).
4. Add OpenAPI document for API-key vs JWT schemes.
5. Optionally schema-filter chat request if the product wants five fields in Swagger.
6. Apply `JsonStringEnumConverter` or always return `NodeStatusDto`.
7. Confirm Production CORS, SmsIr, Google, and `__EFMigrationsHistory` before calling the SHA deployed.

---

## Code changes this audit

None.

---

## Build / tests (local source)

```text
dotnet test DataPdAI.Gateway.sln
Passed: 76  Failed: 0  Skipped: 0
Build: 0 Warning(s) 0 Error(s)  (test host rebuild)
```

`git diff --check` was clean before adding these documentation files.

---

## Files involved in frontend contracts

- `Program.cs`
- `Controllers/*.cs`
- `Middleware/ApiKeyAuthenticationMiddleware.cs`
- `Middleware/ModelAuthorizationMiddleware.cs`
- `Middleware/RateLimitMiddleware.cs`
- `Services/JwtService.cs`, `AuthService.cs`, `OtpService.cs`, `GoogleAuthService.cs`
- `Models/OpenAIChatRequest.cs`
- `Services/GatewayService.cs`, `RequestBuilder.cs`, `ModelRegistry.cs`
- `Streaming/SseStreamProcessor.cs`
- `Configuration/SwaggerOptions.cs`, `SecurityOptions.cs`

---

## Verdict

```text
FRONTEND READY: PARTIAL
BACKEND CODE MODIFIED: NO
COMMIT CREATED: NO
PUSHED: NO
DEPLOYED: NO
PRODUCTION TOUCHED: NO
MIGRATION EXECUTED: NO
```
