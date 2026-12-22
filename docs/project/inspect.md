# AnyRAG inspection

## SDK citation boundary

The command line and SDK query the same local index. A citation identifies one chunk at one source revision. The owner can read the whole index, so a saved reference cannot grant access or replace the shared service's permission checks.

## Supported paths

The standalone executable indexes Markdown and text locally. Optional readers add PDF, Word, or Excel. Hybrid search, graph traversal, model answers, MCP and the shared service can be selected independently. [Architecture](../architecture.md) · [Setup](../setup.md)

The synthetic [operator rehearsal](../rehearsal.md) checks ingestion, exact citations, edits, deletions, revocation, and recovery. The [evidence guide](../evidence.md) records each measured scope and the commands to reproduce it.

## Reranker qualification

The local reranking profile uses a pinned cross-encoder, an authorized candidate pool, and bounded inference. Keep it opt-in and compare fully cited answers, evidence coverage and latency on representative queries before changing deployment defaults. [Setup](../setup.md#local-shared-reranking)

## Limits

Scanned tables need a separate OCR worker. The text layer, table association and citation behavior depend on the source and extraction profile. Shared Graph RAG supports bounded paths and requires explicit source and policy configuration. Live deployment behavior depends on the target identity, network, storage and model services.

## Reopening a search result

The [workshop example](../setup.md#try-personal-search-in-the-linux-image) uses a synthetic note. The returned chunk ID and revision identify the passage to reopen. A match alone does not establish that the passage answers a question. The reader can inspect the text before relying on it.

## December 17, 2026

The locked dependency check flagged Calamine 0.38.0 and serde_json 1.0.154. The local dashboard and shared console use separate templates and styles. The public walkthrough needs to show the reader how to find and check a passage before introducing the deployment choices.

## Windows first search

The Windows archive required PowerShell, a state path, and manual copying of two identifiers to reopen a passage. The bundled engine already returns source review, evidence and revision data. Its Windows feature set reads text and Markdown. Test with synthetic folders and keep the graphical session separate from existing indexes.

## Desktop library

The previous Windows app created a temporary index and used only the text readers. The Rust command line already supports bounded document workers and reconciliation. A failed read may retain a prior revision. The app must identify incomplete scans, prevent cross-folder results, and keep temporary searches separate from saved folders.

## Searching across saved folders

Each saved folder owns its own SQLite index and lock. Result limits apply during retrieval, so filtering after retrieval can hide matches. Citations require the originating index, chunk and revision. Text from documents and model replies is untrusted. Keep the desktop model connection optional and limited to loopback.

## Local model setup and document previews

The desktop currently depends on an operator-managed local server. The app needs explicit downloads, pinned checksums, isolated runtime files and an owned process with a private loopback connection. Existing citations already include the source hash and exact passage. A changed file must never stand in for the cited revision. Windows PDF rendering can show original pages. The index supplies text, paragraph and cell context without loading Office or executing document content.

## Document browsing and answer reliability

Testing v1.7.1 with a real local model on synthetic multi-format folders showed bare citation replies to follow-ups and combined answers that cited only one of the files they used. PDFs that place each line with a text move lost their line breaks during extraction, which merged words across lines in passages, search and answers. The index already stores each document's passages and revision, so a document list needs no new storage. PDF thumbnails use the reader's hash-checked rendering path.
