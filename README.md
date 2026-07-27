# DataPdAI Gateway

Production-grade AI inference gateway built with **ASP.NET Core 8**.

DataPdAI Gateway provides an **OpenAI-compatible API layer** between client applications and Large Language Model (LLM) inference servers such as **vLLM**.

The gateway is designed to provide a scalable, reliable, and observable infrastructure layer for serving AI models in production environments.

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
- Circuit Breaker pattern
- Prometheus metrics
- Health monitoring
- Extensible provider architecture

---

## 🏗 Architecture

```mermaid
flowchart TD

A[Client Application] --> B[DataPdAI Gateway]

B --> C[Authentication Middleware]
B --> D[Rate Limiting Middleware]
B --> E[Request Pipeline]

E --> F[vLLM Inference Node 1]
E --> G[vLLM Inference Node 2]

F --> H[Qwen Models]
G --> I[LLM Models]
🔄 Request Flow
Client sends an OpenAI-compatible request.
Gateway validates authentication and request parameters.
Middleware applies security, rate limiting, and monitoring rules.
Gateway routes the request to available AI inference nodes.
The generated response is returned in OpenAI-compatible format.
🛠 Tech Stack
ASP.NET Core 8
C#
Clean Architecture
Dependency Injection
HttpClientFactory
Serilog
Prometheus
OpenAI API Specification
vLLM
Large Language Models (LLMs)
📡 API Usage

The gateway exposes OpenAI-compatible endpoints.

Chat Completion
POST /v1/chat/completions

Example request:

{
  "model": "Qwen",
  "messages": [
    {
      "role": "user",
      "content": "Hello"
    }
  ]
}

Compatible with OpenAI SDK clients.

📊 Observability

The gateway provides monitoring capabilities including:

Request metrics
Latency tracking
Error monitoring
Inference performance metrics
⚙️ Configuration

The gateway can be configured through application settings:

AI provider endpoints
Authentication configuration
Rate limiting rules
Logging settings
Model routing configuration
🔮 Future Improvements
Kubernetes deployment
Distributed rate limiting
Advanced authentication service integration
Automatic GPU node discovery
Grafana monitoring dashboard
Dynamic model management
Streaming response optimization
