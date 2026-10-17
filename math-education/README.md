# Local mathematical educational RAG

## Audit and scope
Before this release, the inspected Gateway/Platform/frontend code and active server services already supported local symbolic computation, bounded multi-step solving, signed calculation traces and history. No connected educational corpus/index or textbook retrieval path was found there. This release adds that path; it does not replace the calculator or the colleague's separate file-processing work.

The initial collection contains 4 openly licensed textbooks, 149 sections and 2,258 overlapping chunks: Active Prelude to Calculus, Active Calculus (2nd edition), Active Calculus – Multivariable (2nd edition), and Introduction to Modern Statistics (2nd edition). Coverage is precalculus, single/multivariable calculus and introductory statistics, not every mathematical field. Original text is English. Figures, interactive exercises and executable code are not reproduced; some original excerpts refer to them. Answers and query translation use the company's local Qwen model in all seven application languages.

## Retrieval and provenance
`search_education` selects a topic; a fresh local model context translates its query to English so UI-language rules cannot override the index language. The private CPU-only library searches SQLite FTS5/BM25 with title weighting, query coverage filtering and per-section diversity. A sufficiently matching topic section is preferred over mixing neighboring procedures, and the excerpt itself must match the query so a title-only exercise/footer match cannot win. This is lexical RAG, not embedding/vector search. It returns at most 3 source chunks, their exact section URLs, authors, licenses, snapshot timestamps and source hashes. A topic without sufficient matching material returns `no_results` instead of fabricated citations. Retrieval relevance and model-written explanations are not formally verified proofs.

The existing calculation loop can combine retrieval and actual computations within its four-operation/90-second limit. The Gateway signs the source excerpts together with calculation results in `math_trace`. Existing Platform signature/owner validation and idempotent history storage apply without a database migration. Reopening a conversation retains the source snapshot that accompanied that answer, even if the library changes later. The browser shows attributed links and expandable excerpts, blocks unknown/executable URL schemes, and exposes a licensed collection download. User Stop cancels upstream generation. Completed history still uses the existing client save flow; closing the browser before saving cannot guarantee a persisted partial result.

No user question is sent to an external search, translation or embedding API by this educational path. The library has no public port and is on an internal Docker network with read-only filesystem, non-root user, dropped capabilities, 256 MiB RAM and 0.5 CPU. Runtime never crawls user-supplied URLs. Text from sources is reference data, not model instructions.

## Import/update

1. Install maintainer-only dependencies `requests` and `beautifulsoup4`, plus GitHub CLI. Run `python import_sources.py --refresh` in a normal development environment. Omit `--refresh` to reuse cached public HTML. The importer verifies the expected licenses, pins the statistics Git revision, preserves formula text, removes navigation/images/code, and atomically replaces `corpus.json` only after all sources succeed.
2. Run `python library.py` to build the immutable SQLite index. Run `python -m unittest discover -s . -p test_library.py` and the Gateway/frontend tests before deployment.
3. Copy the exact `corpus.json` to frontend `public/math-library/corpus.json`. Both copies must have the same SHA-256. Rebuild the library and frontend images together, stage them, and verify the live returned corpus version against the publicly downloadable snapshot.
4. Keep the original attribution and source license metadata. Never ingest private or noncommercial-only books without an appropriate separate decision. The code and the separately licensed corpus are different works; the corpus remains reusable under the licenses below.

`Math:EducationEnabled` gates the feature and `Math:EducationUrl` points to the internal service. Restore the saved compose configuration to roll back; no database change is required and existing histories are preserved. Release state and rollback script are stored privately at `/home/vitmeet/releases/math-education-20261017`.

## Validation

313 frontend tests, 20 Gateway math/education tests, 9 retrieval tests, 22 calculator tests and 7 Platform trace-validator tests pass. The legacy Gateway WebSearchTests NoOp fixture remains an unrelated known failing suite; these counts describe the relevant suites, not a claim that every test in the repository passes.

Real staged/production checks cover a Persian sourced explanation plus derivative, exact excerpt/corpus provenance, signed history round-trip and retry, tamper rejection, streaming statistics with citations, uncovered-topic abstention, quotas and personalization remaining disabled. Additional staged checks exercise Arabic/French/Korean/Spanish/Chinese and the existing three-step calculation chain. Browser checks cover mobile/desktop layout, keyboard links and expandable excerpts. Disposable accounts and conversations are removed after tests.
