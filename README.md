# DataPdAI Gateway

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

### Web Search (opt-in)

Add `"web_search": {"enabled": true}` to a chat completion request to ground the answer in
live web results. The gateway queries the internal WebSearch service once (using only the
configured `WebSearch:BaseUrl`), injects a delimited `<web_search_results>` block with source
titles and URLs into the system prompt, and then proxies the request as usual (streaming included).
Responses carry `X-Web-Search: used|no_results` and `X-Web-Search-Results: <n>`. With `no_results`
the model is told to answer normally from its own knowledge without citing or inventing sources.

Requests without the field (or with `enabled: false`) never contact WebSearch and are forwarded
unchanged. If search was requested but cannot run, the gateway returns a structured error and does
not call the model: `503 web_search_disabled|web_search_timeout|web_search_unavailable` or
`502 web_search_auth_failed|web_search_upstream_error|web_search_invalid_response`.

Add `"fallback": true` (`"web_search": {"enabled": true, "fallback": true}`) to answer anyway when
search cannot run: the model is told no web results are available and must not cite any, and the
response carries `X-Web-Search: unavailable`, `X-Web-Search-Results: 0` and
`X-Web-Search-Error: <one of the codes above>`. Request errors (`invalid_web_search`,
`web_search_query_missing`) still return 400.

Configuration (`WebSearch` section, env `WebSearch__*`): `Enabled` (default `false`), `BaseUrl`,
`InternalSecret`, `AuthHeaderName` (default `X-Internal-Secret`), `TimeoutSeconds`, `MaxResults`,
`MaxSnippetChars`, `MaxContextChars`, `MaxQueryChars`. See `deploy/websearch.gateway.env.example`.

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

Backend Developer | AI Infrastructure Engineer