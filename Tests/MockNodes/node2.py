from fastapi import FastAPI
import uvicorn

app = FastAPI()


@app.get("/v1/models")
def models():
    return {
        "object": "list",
        "data": [
            {
                "id": "Qwen/Qwen2.5-3B-Instruct"
            }
        ]
    }


@app.post("/v1/chat/completions")
def chat():
    return {
        "id": "node-1-response",
        "object": "chat.completion",
        "choices": [
            {
                "message": {
                    "role": "assistant",
                    "content": "Response from NODE 2"
                }
            }
        ]
    }


uvicorn.run(
    app,
    host="0.0.0.0",
    port=8002
)
