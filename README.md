<div align="center">

<picture>
  <source media="(prefers-reduced-motion: no-preference)" srcset="./docs/assets/anyrag-motion.svg" />
  <img src="./docs/assets/anyrag-still.svg" width="100%" alt="AnyRAG" />
</picture>

# Build your own retrieval system in Rust

Start with Markdown files and a local SQLite index. Use the passages directly in your app, plug in an embedding model or connect a language model to answer questions with sources.

[**Build with Rust**](#build-with-rust) · [**Try the Windows app**](#on-windows) · [Linux](docs/setup.md#try-personal-search-in-the-linux-image) · [Architecture](docs/architecture.md)

</div>

<a id="can-you-still-trust-yesterdays-answer"></a>

## What happens to a citation when you replace the embedding model?

A release review cites a runbook that allows 30 seconds of replication lag. You rebuild search with a different embedding model. Later, the author tightens the limit to 5 seconds. Should the saved citation still open?

| Change | What the Rust example checks |
| --- | --- |
| Rebuild with another adapter, also 384 dimensions | The old query vector and its original fingerprint are refused. The new search finds the same passage. |
| Close and reopen the index | The saved reference still returns the original text. |
| Edit the threshold and sync | The old reference returns `None`. A fresh search can cite the new revision. |

**Run both experiments from the main branch** with Git, Rust 1.98 or later and Python 3. The SDK on the v1.8.2 tag lacks `open_passage`. They build temporary Rust consumers of the checked-out commit. No API key, model download or external documents required.

```sh
python scripts/check_sdk.py
```

The [model switch](examples/sdk/adapters.rs) uses deterministic vectors to test identity and coverage. The [revision check](examples/sdk/revisions.rs) also covers a failed read, deletion and exact restoration. `open_passage` reads committed evidence. It cannot detect an edit until you index it.

[Run the CLI version in PowerShell](docs/setup.md#review-sources-and-explain-results)

## Build with Rust

For a basic keyword search using the released SDK, start an empty binary project with `cargo new cutover-demo`, then `cd cutover-demo`. Replace the empty `[dependencies]` section in `Cargo.toml` with the block below to use the [workspace crate](crates/rust-rag/Cargo.toml). This example uses the v1.8.2 Git tag, Rust 1.98 or later and a private local index.

```toml
[dependencies]
anyhow = "1"
rust-rag = { git = "https://github.com/skigsy/AnyRAG", tag = "v1.8.2" }
```

Create a `notes` folder next to `Cargo.toml` and put the sentence “Pause cutover if replication lag exceeds 30 seconds.” in `notes/cutover.md`.

```rust
use rust_rag::{Index, RetrievalMode};
use std::path::Path;

fn main() -> anyhow::Result<()> {
    let mut index = Index::open(Path::new("index"), true)?;
    index.ingest_folder(Path::new("notes"), false)?;
    let result = index.query("replication lag", 5, false, RetrievalMode::Lexical, None)?;
    println!("{result}");
    Ok(())
}
```

Replace `src/main.rs` with the code above and run `cargo run`. Look for `30 seconds` in `evidence[0].text`. The local `Index` returns `serde_json::Value`. Keep the index outside the source folder. To reopen a specific revision, pass `chunk_id` and `revision` to the [CLI citation command](docs/setup.md#search-your-own-files).

- **Bring your own model.** Enable the `model` feature and implement `rust_rag::Embedder`. Give each embedding space a distinct fingerprint. Changing the fingerprint clears the old vectors immediately. Build a separate index if you need uninterrupted vector search.
- **Add document readers.** The local SDK ingests Markdown and text. Use the executable for isolated PDF processing.
- **Share a collection.** Use the authenticated service for access checks. The local `Index` assumes a single owner.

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
  'replication lag' \
  --json
```

Check the returned passage. To reopen the exact version, copy its `chunk_id` and `revision` into the [citation command](docs/setup.md#search-your-own-files). [PowerShell steps](docs/setup.md#review-sources-and-explain-results) · [Try a prepared example](docs/setup.md#try-personal-search-in-the-linux-image)

</details>

## Try it with your files

### On Windows

1. [Download AnyRAG for Windows x64](https://github.com/skigsy/AnyRAG/releases/download/v1.8.2/rust-rag-1.8.2-windows-x64.zip). Right-click the ZIP, choose **Extract All**, then double-click **AnyRAG.exe** inside the extracted folder.
2. Choose **Try sample notes** and click **Search**. Open **venue.md** to [see which deadline applies](docs/setup.md#see-what-comes-back).
3. Go **Home**, then drag a folder onto the window or click **Choose folder…**. It can include PDFs with selectable text, Word documents (.docx), Excel workbooks (.xlsx), text files and Markdown notes.
4. Click **Read this folder**. Search for a name or phrase you remember. Open a result to see where it came from, down to the page, paragraph or spreadsheet cell.

[Windows library and privacy settings](docs/setup.md#your-library) · [All v1.8.2 downloads](https://github.com/skigsy/AnyRAG/releases/tag/v1.8.2)

## Use it with AI

Ask your assistant to **show the sentence it used**. The note tells you where the key is. It says nothing about who can borrow it.

Connect a [compatible assistant](docs/setup.md#search-a-personal-index-from-an-mcp-client) to your index for read-only search and citations. You can also [search by meaning](docs/setup.md#local-semantic-search) when the words you remember differ from the words in the file. Both are optional.

## What made it into search?

Which files made it into the index? Which failed to open? The [personal dashboard](crates/rust-rag/README.md#local-index-dashboard) shows what’s indexed and what needs attention. It’s a read-only view. Your files stay where you put them.

[![Personal AnyRAG dashboard with a sample index.](docs/assets/dashboard/graph-recovered.png)](crates/rust-rag/README.md#local-index-dashboard)

## Private team search

A new teammate needs the project decisions. The personnel folder is a different story. Group the files into collections and decide who can read each one. When someone follows a citation, AnyRAG checks their current access, even if a colleague originally found the passage.

[Set up a private collection](docs/setup.md#search-a-private-team-collection) · [Check what a reader can see](docs/setup.md#list-the-sources-a-reader-can-access) · [Open the console guide](infra/review/README.md)

[![Team console showing searchable documents, collections and work that needs attention.](docs/assets/dashboard/shared-operator-console.png)](infra/review/README.md#inspect-shared-operations)

### Reviewed Graph RAG

Sometimes the answer spans two documents. **Which bracket fits this pump?** One parts list tells you which relay the pump uses. A second tells you which bracket fits the relay.

AnyRAG can follow those connections and show the passage behind each step. That’s what Graph RAG adds. [Follow the two links yourself](infra/private-vm.md#try-graph-rag-with-declared-links), or see a longer example in the shared console.

<details>
<summary><strong>See the connections and check each source</strong></summary>

[![Guided Lookup in the shared console with three links and their supporting passages.](docs/assets/dashboard/shared-guided-lookup.png)](infra/review/README.md#confirm-a-read-only-lookup)

[Try Guided Lookup](infra/review/README.md#confirm-a-read-only-lookup)

</details>

## Under the hood

AnyRAG is an open-source Rust engine with a local SQLite index. Keyword search returns exact passages. You can add readers, models, and shared access independently.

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
