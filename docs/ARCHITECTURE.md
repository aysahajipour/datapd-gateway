# DataPD Gateway

This repository belongs to the DataPD AI chat system. Internal .NET assembly names remain stable for compatibility; repository names use the shared `datapd-` prefix.

## Service boundaries

- `datapd-frontend`: browser presentation and same-origin BFF. Refresh secrets are held in HttpOnly cookies. Browser code does not receive the gateway service key.
- `datapd-platform`: authoritative user identity, sessions, profile, verified phone, conversations and application usage.
- `datapd-gateway`: service API-key validation, inference model routing, node health and gateway usage. Platform user JWTs are not gateway API keys.
- `datapd-benchmark`: independent measurement tool; not part of the request/response path and never started by the local chat launcher.

## Folder rules

- Frontend: `public/js/core` for transport-independent session lifecycle; `public/js/features/account` for account forms; `server/auth` for cookie/session BFF endpoints. `main.js` wires modules; it must not own database or model logic.
- Platform: `Controller` for HTTP endpoints, `DTOs` for public contracts, `Services` for use cases, `Entities` for persisted models, `Data`/`Repositories`/`Migrations` for persistence, `Infrastructure/Messaging` for provider adapters. Tests live in `DataPdAI.Api.Tests`.
- Gateway: `Controllers`, `Services`, `Interfaces`, `Persistence`, `Middleware`, `Streaming`, `Metrics` and `Configuration` retain separate responsibilities. Tests live in `DataPdAI.Gateway.Tests`.
- Benchmark: `Engine`, `Interfaces`, `Models`, `Services`, `Dataset` and `Reporting` separate evaluation from providers and output.

Do not mix business logic into HTML or controllers. Add new behavior to its owning service/module with tests. Keep external credentials in ignored local configuration. Production deployment requires a separate review and is not part of these branches.

## Related repositories

- https://github.com/aysahajipour/datapd-frontend
- https://github.com/aysahajipour/datapd-platform
- https://github.com/aysahajipour/datapd-gateway
- https://github.com/aysahajipour/datapd-benchmark


## Stage 3 conversation lifecycle

See [STAGE-03.md](STAGE-03.md) for transport, application and SQL infrastructure boundaries, retry contracts, cancellation and responsive checks.
