<div align="center">

<picture>
  <source media="(prefers-reduced-motion: no-preference)" srcset="./docs/assets/anyrag-motion.svg" />
  <img src="./docs/assets/anyrag-still.svg" width="100%" alt="AnyRAG" />
</picture>

# Build your own retrieval system in Rust

I built AnyRAG from the ground up as a set of reusable parts for retrieval-augmented generation.

[**Build with Rust**](#build-with-rust) · [**Try the Windows app**](#on-windows) · [Linux](docs/setup.md#try-personal-search-in-the-linux-image) · [Architecture](docs/architecture.md)

</div>

If you already have an app and a model you like, take the retrieval engine. It indexes your files in SQLite and returns passages tied to specific locations and revisions. Your app decides what goes into the prompt and how to present the answer. If you switch embedding models later, your saved citations can still open the original passages.

You can also use the document readers, connect an agent over MCP or run the whole thing as a private search service.

[![How AnyRAG indexes files, ranks passages and returns sources, graph paths or cited answers.](docs/assets/evidence-architecture.svg)](docs/architecture.md#one-core-several-assemblies)

## What you can build

| Project | Parts you can use |
| --- | --- |
| [Search inside your app](#build-with-rust) | Use the Rust library’s `Index` for keyword search. Plug in your own embedding model for [semantic search](docs/setup.md#local-semantic-search) or combine both rankings with hybrid search. |
| [An agent that can check its sources](#use-it-with-ai) | Run the local MCP server so your agent can search an existing index and reopen citations with read-only tools. |
| [Graph RAG across documents](#reviewed-graph-rag) | Use the CLI or shared service to follow typed relationships across files and inspect the passage behind each link. |
| [A private search service](#private-team-search) | The authenticated service checks collection permissions before ranking results and again when someone opens a citation. |

[Choose a setup](docs/field-guide.md#decision-tree) · [Compare retrieval methods](docs/setup.md#check-retrieval-on-your-own-questions) · [Browse the build features](#under-the-hood)

<a id="can-you-still-trust-yesterdays-answer"></a>

## What happens to a citation when you replace the embedding model?

Switching models changes how you find a passage. It shouldn’t change which passage you cited.

AnyRAG tracks the document revision separately from the embedding space. After you rebuild the vectors, a saved citation can still open the same text. A query vector tagged with the old model’s fingerprint gets rejected, even if the two models produce vectors of exactly the same size.

Once you edit the file and index the new revision, the old reference stops resolving. On `main`, `Index::open_passage` returns `None` so your app can flag the stale citation.

<details>
<summary><strong>Run the citation tests from main</strong></summary>

The v1.8.2 SDK doesn’t include `open_passage`. To run both tests, check out `main` and run this command from the repository root with Rust 1.98 or later and Python 3.

```sh
python scripts/check_sdk.py
```

The script builds two Rust programs against your checkout’s Git revision. The [model switch](examples/sdk/adapters.rs) uses deterministic 384-dimensional vectors, so it needs no model download or API key. The [revision test](examples/sdk/revisions.rs) covers edits, failed reads, deletion and exact restoration. A failed read leaves the last successfully indexed passage available.

[Run the CLI version in PowerShell](docs/setup.md#review-sources-and-explain-results)

</details>

## Build with Rust

### Keyword search with the released SDK (v1.8.2)

Start with a text file and a local index. You can run this example without a model.

With Rust 1.98 or later, run `cargo new anyrag-demo`, then `cd anyrag-demo`. Replace the empty `[dependencies]` section in `Cargo.toml` with this block.

```toml
[dependencies]
anyhow = "1"
rust-rag = { git = "https://github.com/skigsy/AnyRAG", tag = "v1.8.2" }
```

Create a `notes` folder next to `Cargo.toml` and save this sentence in `notes/indexing.md`.

> Keep the SQLite index outside the source folder you want to search.

Replace `src/main.rs` with this code and run `cargo run`.

```rust
use rust_rag::{Index, RetrievalMode};
use std::path::Path;

fn main() -> anyhow::Result<()> {
    let mut index = Index::open(Path::new("index"), true)?;
    index.ingest_folder(Path::new("notes"), false)?;
    let result = index.query("source folder", 5, false, RetrievalMode::Lexical, None)?;
    println!("{result}");
    Ok(())
}
```

Look for the sentence in `evidence[0].text`. The local `Index` returns `serde_json::Value`. Pass the result’s `chunk_id` and `revision` to the [CLI citation command](docs/setup.md#search-your-own-files) to reopen that exact version.

The local SDK assumes a single owner and ingests Markdown and plain text. Use the executable for isolated PDF processing and the authenticated service for shared collections.

### Bring your own embedding model

Enable the `model` feature and implement [`rust_rag::Embedder`](docs/architecture.md#using-the-rust-sdk-as-an-application-foundation). Give each combination of model, preprocessing and dimensions a distinct fingerprint. Changing the fingerprint clears the old vectors in that index. If vector search needs to stay available during a rebuild, build a second index and switch over when it’s ready.

[SDK guide](docs/architecture.md#using-the-rust-sdk-as-an-application-foundation) · [Check your retrieval results](docs/setup.md#check-retrieval-on-your-own-questions) · [Source](crates/rust-rag/src/sdk.rs)

<a id="quickstart-rust-personal-search"></a>

<details>
<summary>Run a search from the terminal</summary>

If you prefer the terminal, [install the executable](docs/setup.md#install-from-this-repository) and set `state` to a new private index directory and `files` to the folder you want to search. In a POSIX shell, swap in your own search terms below.

```sh
rag() {
  rust-rag --state-dir \
    "$state" "$@"
}
rag init
rag ingest "$files" \
  --review --json
rag query \
  'source folder' \
  --json
```

Check the returned passage. To reopen the exact version, copy its `chunk_id` and `revision` into the [citation command](docs/setup.md#search-your-own-files). [PowerShell steps](docs/setup.md#review-sources-and-explain-results) · [Try a prepared example](docs/setup.md#try-personal-search-in-the-linux-image)

</details>

## Use it with AI

Connect an [MCP client](docs/setup.md#search-a-personal-index-from-an-mcp-client) to your personal index. The local server can search files you’ve indexed and reopen a citation. Ask your assistant to quote the passage it used, then open the citation to check the wording.

Search runs locally by default. Your client can still send passages and file paths to its model provider. For files that must stay on your machine, use a local client and a local model.

## Try it with your files

### On Windows

1. [Download AnyRAG for Windows x64](https://github.com/skigsy/AnyRAG/releases/download/v1.8.2/rust-rag-1.8.2-windows-x64.zip). Right-click the ZIP, choose **Extract All**, then double-click **AnyRAG.exe** inside the extracted folder.
2. Choose **Try sample notes** and click **Search**. Open **venue.md** to [see which deadline applies](docs/setup.md#see-what-comes-back).
3. Go **Home**, then drag a folder onto the window or click **Choose folder…**. It can include PDFs with selectable text, Word documents (.docx), Excel workbooks (.xlsx), text files and Markdown notes.
4. Click **Read this folder**. Search for a name or phrase you remember. Open a result to see where it came from, down to the page, paragraph or spreadsheet cell.

[![A local chat answer beside the highlighted passage on page two of a PDF.](docs/assets/document-reader.png)](docs/setup.md#read-the-source)

With [local chat](docs/setup.md#local-chat-on-windows), you can open the cited passage beside the answer and read it in context. The [Windows evaluation](docs/evidence.md#answers-from-a-real-model) shows how the app handled follow-up questions, answers spread across files and questions the files couldn’t answer.

[Windows library and privacy settings](docs/setup.md#your-library) · [All v1.8.2 downloads](https://github.com/skigsy/AnyRAG/releases/tag/v1.8.2)

## What made it into search?

The [personal dashboard](crates/rust-rag/README.md#local-index-dashboard) shows which files made it into the index and which ones failed to open. It’s read-only. Your files stay where you put them.

[![Personal AnyRAG dashboard with a sample index.](docs/assets/dashboard/graph-recovered.png)](crates/rust-rag/README.md#local-index-dashboard)

## Private team search

When someone shares a citation, the link carries no permissions. The service checks the reader’s current access to the collection each time they open it.

[Set up a private collection](docs/setup.md#search-a-private-team-collection) · [Check what a reader can see](docs/setup.md#list-the-sources-a-reader-can-access) · [Open the console guide](infra/review/README.md)

[![Team console showing searchable documents, collections and work that needs attention.](docs/assets/dashboard/shared-operator-console.png)](infra/review/README.md#inspect-shared-operations)

### Reviewed Graph RAG

A keyword or vector search can find two related documents. To explain how they connect, AnyRAG can follow typed relationships between entities and return the source passage for each step. In the shared service, the reader needs access to the evidence along the path.

[Run the example with declared links](infra/private-vm.md#try-graph-rag-with-declared-links) without a model server, or [inspect the full Graph RAG pipeline](docs/architecture.md#full-graph-rag-pipeline).

<details>
<summary><strong>See the connections and check each source</strong></summary>

[![Guided Lookup in the shared console with three links and their supporting passages.](docs/assets/dashboard/shared-guided-lookup.png)](infra/review/README.md#confirm-a-read-only-lookup)

[Try Guided Lookup](infra/review/README.md#confirm-a-read-only-lookup)

</details>

## Under the hood

The [Rust crate](crates/rust-rag/Cargo.toml) bundles SQLite. Keyword search over text and Markdown works without a model or an external database. Choose [Cargo features](crates/rust-rag/Cargo.toml#L14-L25) to add the pieces your project needs.

| Capability | Cargo features |
| --- | --- |
| Read documents | `pdf`, `docx` and `xlsx` add readers for searchable PDFs, Word documents and Excel workbooks. The experimental `ocr` path uses a separate Linux worker. |
| Connect a model | `model` enables custom embedding adapters and compatible model endpoints. `inference` adds local ONNX embeddings and enables `model`. |
| Work with a personal index | `mcp` exposes read-only tools, `note-links` follows links between notes and `dashboard` shows index health. |
| Share collections | `shared` adds authenticated HTTP access and enables `model`. The `aws` feature includes `shared` and adds adapters for S3 and Neptune. |

A single user can follow graph relationships. A team can run a private collection with keyword search alone.

[![A local index can add file readers, search by meaning, connected facts, generated answers, team access, and recovery.](docs/assets/anyrag-setup.svg)](docs/architecture.md)

<details>
<summary><strong>How do I know whether search is working?</strong></summary>

Save a few questions and the passages you expect them to find. [Run a retrieval check](docs/setup.md#check-retrieval-on-your-own-questions), then compare keyword, semantic, and graph search against those same questions. A high ranking tells you where to look. You still need to read the passage.

</details>

<details>
<summary><strong>How do I run this for a team?</strong></summary>

The shared service needs HTTPS, a trusted identity issuer, and collection grants. A restore reconciles the source inventory and permissions before the index goes back into service. [Run the access and recovery rehearsal](docs/rehearsal.md) with synthetic files first.

[Private Linux runbook](infra/private-vm.md) · [Deployment options](infra/README.md) · [Security](SECURITY.md)

</details>

[Architecture and SDK](docs/architecture.md) · [Command reference](crates/rust-rag/README.md) · [Agent setup](AGENTS.md) · [Verification](docs/evidence.md) · [MIT license](LICENSE)
