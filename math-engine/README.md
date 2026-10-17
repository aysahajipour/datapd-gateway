# Local mathematics, first delivery

This is a calculator/symbolic solver, **not educational-source RAG**. No external
AI API receives expressions. Gateway exposes the tool to the local model in the
existing web-search decision pass. A selected math call runs once and its structured
result is passed to the final model answer; the request quota middleware runs once.

## Supported contract

POST `/calculate` accepts JSON with `operation` and operation-specific fields:

- `calculate`, `simplify`, `expand`, `factor`: `expression`
- `solve`: `expression` (equation or expression equal to zero), `variable`
- `differentiate`: `expression`, `variable`, optional `order` (1–5)
- `integrate`: `expression`, `variable`, optional paired `lower` and `upper`
- `limit`: `expression`, `variable`, `point`, `direction` (`both`, `+`, `-`)
- `matrix_determinant`, `matrix_inverse`: square `matrix`, max 6×6
- `statistics`: `values`, max 100; mean, population variance, sample variance

All numeric/expression inputs are strings, including matrix cells and observations.
Supported symbols: x,y,z,t,a,b,c,n (real). Constants: pi,E,oo. Decimal literals are
exact rationals; Persian/Arabic digits supported. Trigonometric angles are radians.
Use explicit multiplication. Functions: sin,cos,tan,asin,acos,atan,sinh,cosh,tanh,
exp,log,sqrt,Abs. No arbitrary functions, attributes, imports, comprehensions or code.

Responses separate exact expressions/LaTeX, numerical approximation, restrictions,
assumptions, and verification. `exact` identifies symbolic output, not a proof that
the user's natural-language problem was interpreted correctly. `verification` names
only a performed check (substitution, differentiation of an antiderivative, matrix
product). Model-written teaching steps are not independently verified.

Unresolved, undefined, nonfinite, timeout, unavailable and clarification results
must remain explicit. Infinite/undefined results are not finite numerical answers.

## Isolation and deployment

Internal Docker network only, no published math port, no credentials/host mounts.
Non-root uid 65534, read-only filesystem, no capabilities, no-new-privileges,
512 MiB container memory, 1 CPU, 64 PIDs, 2 concurrent workers. Every worker has
5-second CPU/7-second wall limit and 384 MiB address-space limit on Linux.
Workers have no API to access files/network or execute source code; the internal
network has no external route. The HTTP parent accepts at most 16 KiB input.

Gateway feature flags: `Math__Enabled=true`, `Math__Url=http://vitmeet-math:8080`.
Absent/false flag keeps previous behavior. To pause, disable flag and recreate
Gateway. Keep the image/compose backup for a full release rollback.

Tests: `python -m unittest discover -s math-engine -v` and Gateway `MathToolTests`
and `MathOrchestrationTests`. Existing legacy `WebSearchTests` contain a
`NoOpWebSearchOrchestrator` which throws on search requests; 35 failures there
pre-exist this integration contract and are not reported as passing.

## Still pending

Multiple sequential calculations per answer, equation systems/inequalities/ODEs,
units, probability, geometry, plots, OCR/files, source ingestion/retrieval/citations,
persisting structured calculation provenance independently of the model prose,
and broader mathematical/language evaluation. Existing file-processing claims
must be verified before connecting them. No universal solver or verified proof claim.

Reference: https://docs.sympy.org/latest/modules/parsing.html (untrusted expressions
must not go through eval-based parsers); https://docs.sympy.org/latest/modules/solvers/solveset.html.
