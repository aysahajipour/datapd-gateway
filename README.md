<<<<<<< HEAD
ش# DataPdAI Gateway
=======
# DataPdAI Gateway
>>>>>>> ead7144 (docs: update gateway README)

Production-grade AI inference gateway built with **ASP.NET Core 8**.

DataPdAI Gateway provides an **OpenAI-compatible API layer** between client applications and Large Language Model (LLM) inference servers such as **vLLM**.

The goal of this project is to build a scalable, reliable, and observable infrastructure layer for serving AI models in production environments.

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
```

---

## 🔄 Request Flow

1. Client sends an OpenAI-compatible API request.
2. Gateway validates authentication and request parameters.
3. Middleware applies security, rate limiting, logging, and monitoring.
4. Gateway routes requests to available inference backends.
5. LLM responses are returned in OpenAI-compatible format.

---

## 🛠 Tech Stack

- ASP.NET Core 8
- C#
- Clean Architecture
- Dependency Injection
- HttpClientFactory
- Serilog
- Prometheus
- OpenAI API Specification
- vLLM
- Large Language Models (LLMs)

---

## 📡 API Usage

The gateway exposes OpenAI-compatible endpoints.

### Chat Completion

Endpoint:

```http
POST /v1/chat/completions
```

Example request:

```json
{
  "model": "Qwen",
  "messages": [
    {
      "role": "user",
      "content": "Hello"
    }
  ]
}
```

Compatible with OpenAI SDK clients.

---

## 📊 Observability

The gateway provides monitoring capabilities including:

- Request metrics
- Request latency tracking
- Error monitoring
- Inference performance metrics

---

## ⚙️ Configuration

Gateway configuration includes:

- AI provider endpoints
- Authentication settings
- Rate limiting configuration
- Logging configuration
- Model routing configuration

---

## 📂 Project Structure

```
DataPdAI.Gateway
│
├── Controllers
├── Middleware
├── Services
├── Interfaces
├── Models
├── Configuration
├── Metrics
└── Extensions
```

---

## 🔮 Future Improvements

- Kubernetes deployment
- Distributed rate limiting
- Advanced authentication service integration
- Automatic GPU node discovery
- Grafana monitoring dashboard
- Dynamic model management
- Streaming response optimization

---

## 👤 Author

**Aysa Hajipour**

<<<<<<< HEAD
Backend Developer | AI Infrastructure Engineer
=======
Backend Developer | AI Infrastructure Engineer
>>>>>>> ead7144 (docs: update gateway README)
