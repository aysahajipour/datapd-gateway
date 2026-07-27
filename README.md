# DataPdAI Gateway

Production-grade AI inference gateway built with **ASP.NET Core 8**.

DataPdAI Gateway provides an **OpenAI-compatible API layer** between client applications and Large Language Model (LLM) inference servers such as **vLLM**.

The goal is to provide a scalable, observable, and reliable gateway layer for serving AI models in production environments.

---

## 🚀 Features

- OpenAI-compatible API endpoints
- LLM request routing
- vLLM inference backend integration
- API Key authentication
- Request validation and tracking
- Rate limiting
- Structured logging with Serilog
- Retry policies
- Circuit breaker pattern
- Prometheus metrics
- Health monitoring
- Extensible provider architecture

---

## 🏗 Architecture

```mermaid
flowchart TD

A[Client Application] --> B[DataPdAI Gateway]

B --> C[Authentication Middleware]
B --> D[Rate Limiting]
B --> E[Request Pipeline]

E --> F[vLLM Node 1]
E --> G[vLLM Node 2]

F --> H[Qwen Models]
G --> I[LLM Models]
