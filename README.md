# DataPD Gateway

Part of the DataPD project. See [architecture](docs/ARCHITECTURE.md).

Local development branch: `codex/stage-02-local`. No server deployment is configured by this change.

# DataPdAI.Gateway

Production ASP.NET Core 8 **inference gateway**: OpenAI-compatible `/v1/chat/completions` in front of vLLM (or other OpenAI-compatible) nodes.

This service authenticates callers (API keys / JWT), routes, rate-limits, retries, and records inference usage. Product chat history and user quotas belong in **DataPdAI.Api**, not here.

---

## Features

- OpenAI-compatible chat completions (including streaming)
- API key store (database), model allow-lists, admin APIs
- Node load balancing, health, circuit breaker, retries
- Rate limiting, Serilog, Prometheus metrics
- Optional Google / JWT admin auth

---

## Architecture

```mermaid
flowchart TD
  Api[DataPdAI.Api or SDK client] --> Gw[DataPdAI.Gateway]
  Gw --> Auth[API key / JWT]
  Gw --> RL[Rate limit]
  Gw --> LB[Load balancer]
  LB --> N1[vLLM node]
  LB --> N2[vLLM node]
```

1. Caller sends `POST /v1/chat/completions` with an API key or JWT.
2. Gateway validates the key, model, and rate limits.
3. Request is routed to a healthy inference node.
4. Response is returned in OpenAI format; usage is stored in the Gateway database.

---

## Configuration

Copy `appsettings.Local.Example.json` to gitignored `appsettings.Local.json`, or use `.env.example`.

Required:

| Setting | Notes |
|---|---|
| `ConnectionStrings:GatewayDatabase` | SQL Server |
| `Jwt:Key` | ≥ 32 characters (admin / user JWT) |
| `ApiKey:Enabled` | Enable in production and issue keys via admin APIs |
| `Cors:AllowedOrigins` | Production frontends; empty disables CORS outside Development |
| `Swagger:Enabled` | `false` in production |

Do not commit `appsettings.Local.json` (it may contain DB passwords and OAuth secrets).

Optional local vLLM stubs: `Tests/MockNodes/node1.py` and `node2.py`.

---

## Database

Startup runs `Database.Migrate()` plus seed of a local GPU node and default Qwen models. For explicit updates:

```
dotnet ef database update --project DataPdAI.Gateway.csproj
```

---

## Run and test

```
dotnet run --project DataPdAI.Gateway.csproj
dotnet test DataPdAI.Gateway.Tests/DataPdAI.Gateway.Tests.csproj
```

Chat:

```http
POST /v1/chat/completions
```

```json
{
  "model": "Qwen/Qwen2.5-3B-Instruct-AWQ",
  "messages": [{ "role": "user", "content": "Hello" }]
}
```

---

## Author

**Aysa Hajipour**
