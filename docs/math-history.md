# Multi-step calculations and history (2026-10-17)

A chat request can run up to four local calculation operations. Each next operation is selected through the structured math_next_step tool; completed exact results are supplied to the next model call. A finish operation ends planning without calling the engine. Repeated calls, malformed plans, unavailable tools and the step/deadline limits stop further calculations. The final explanation identifies unfinished work. This is calculation evidence, not a verified proof of the model explanation.

The Gateway returns a signed math_trace in JSON or a separate SSE event. It contains the run ID, owner, inputs, outputs, statuses and stop reason. The signature uses the shared JWT key with a separate domain prefix. The Platform validates the signature and account ownership before saving assistant traces. A unique topic/run index makes repeated and concurrent saves idempotent. Guest traces can be claimed with a guest conversation. No proof is accepted on user messages.

The browser saves the trace with the assistant reply and restores a collapsible, localized calculation panel from history. Inputs/results are rendered as text or safe local KaTeX; traces are never added to the model's conversation text. Saving failures offer a retry. Completed results require the client to submit the assistant message; closing the browser or stopping generation before completion does not persist a partial calculation run.

## Deployment

Deploy Gateway, Platform and frontend together. Apply Platform migration 20261017110115_AddMathTrace after a database backup; it adds nullable columns and a unique (TopicId, MathRunId) index. Existing messages remain compatible. For application rollback keep the additive schema to preserve calculation records. Keep the shared JWT key and existing internal math-engine network unchanged. Personalized suggestions stay disabled.

Release on server: /home/vitmeet/releases/math-history-20261017. The private state/backup files must not be committed. Rollback uses remote_math_history_deploy.py rollback. No API secrets or user conversations are logged by the new calculation path.

## Validation

311 frontend tests, 17 Gateway math tests, 7 Platform trace-validator tests and 22 local engine tests pass. Real candidate and production smoke checks cover dependent derivative/integral calculations, streaming, database round-trip, concurrent/repeated saves, cross-account denial, tamper rejection, ordinary message compatibility, guest claim, and one quota charge per user request. Temporary test accounts and topics are removed. Browser preview checks cover mobile/desktop panel rendering and RTL mathematical values.

The legacy Gateway WebSearchTests NoOp test fixture is outside this change and remains a known unrelated failing suite; the Gateway test count above is the math suite, not the whole repository.
