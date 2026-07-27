# DataPdAI Gateway

Production-grade AI Gateway built with **ASP.NET Core 8** that provides an OpenAI-compatible API layer for serving Large Language Models (LLMs) through **vLLM**.

The gateway is designed to provide secure, scalable and production-ready AI inference with request routing, rate limiting, health monitoring and streaming support.

---

## Features

- OpenAI Compatible API
- vLLM Integration
- Streaming (Server-Sent Events)
- API Key Authentication
- Rate Limiting
- Circuit Breaker
- Multi-node Load Balancing
- Health Monitoring
- PostgreSQL Persistence
- Entity Framework Core
- Prometheus Metrics
- Swagger / OpenAPI
- Clean Architecture

---

## Tech Stack

| Technology | Usage |
|------------|-------|
| ASP.NET Core 8 | Backend Framework |
| C# | Programming Language |
| PostgreSQL | Database |
| Entity Framework Core | ORM |
| vLLM | AI Inference Backend |
| OpenAI Compatible API | Client Compatibility |
| Prometheus | Metrics |
| Serilog | Logging |
| Swagger | API Documentation |

---

## Architecture

```
Client
    │
    ▼
DataPdAI Gateway
    │
    ├── Authentication
    ├── Rate Limiter
    ├── Load Balancer
    ├── Circuit Breaker
    ├── Health Monitor
    ├── Metrics
    └── Request Proxy
              │
              ▼
         vLLM Server
              │
              ▼
        Large Language Model
```

---

## Current Capabilities

- Chat Completions
- Model Routing
- API Key Validation
- Request Queue
- Streaming Responses
- Health Checks
- Usage Metrics
- Node Management

---

## Project Structure

```
Configuration/
Controllers/
Services/
Interfaces/
Middleware/
Persistence/
Models/
Streaming/
Metrics/
Tests/
```

---

## Getting Started

### Prerequisites

- .NET 8 SDK
- PostgreSQL
- vLLM Server
- Visual Studio 2022 or VS Code

### Run

```bash
dotnet restore
dotnet build
dotnet run
```

Swagger:

```
https://localhost:<port>/swagger
```

---

## Roadmap

- Docker Support
- Kubernetes Deployment
- Redis Cache
- Distributed Rate Limiting
- Multi-region Routing
- Grafana Dashboards
- CI/CD Pipeline

---

## Status

Under active development.

---

## License

This repository is provided for portfolio and educational purposes.
