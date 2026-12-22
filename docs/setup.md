# Setup and operation

**First time here?** [Open the Windows app](#install-the-windows-zip) or [try a sample search on Linux](#try-personal-search-in-the-linux-image). Both start with a local folder and work offline once installed.

Pick a workload in the [decision tree](field-guide.md#decision-tree). Use `rust-rag plan <profile> --json` for a recipe or `rust-rag capabilities --json` to inspect what your executable contains. Evaluation is optional for every setup. Verify access and data movement for your workload.

Choose extraction, embeddings and answer generation independently. The extractor may see every eligible passage processed in its batch. An embedding service sees indexed text and search queries. An answer service sees the question and selected evidence. You can run any of these locally and leave generation off. An external model needs approval for its own data and destination, even when the index and the other models are local.

## Choose your setup

Start with one folder, a private index outside cloud sync folders, and a question whose answer you can check.

### Search your own files

Install the [Windows ZIP](#install-the-windows-zip), [run the Linux image](#try-personal-search-in-the-linux-image), or [build from source](#install-from-this-repository). For a standalone executable, set `state` to a new private index directory and `files` to your folder. The ingest output shows which files were indexed, skipped, or failed.

~~~sh
rust-rag --state-dir "$state" init
rust-rag --state-dir "$state" ingest "$files" --review --json
rust-rag --state-dir "$state" query 'workshop spare key' --json
rust-rag --state-dir "$state" citation CHUNK_ID --revision REVISION --json
~~~

Replace the sample question with one about your files. Copy the `chunk_id` and `revision` from one entry in the result's `evidence` array into the last command. Read the reopened passage and use its file and locator in your answer. If the evidence leaves a detail open, say which one. [PowerShell walkthrough](#review-sources-and-explain-results) · [Obsidian vaults](field-guide.md#personal-obsidian-recipe) · [PDFs](#install-from-this-repository) · [Word files](#word-documents)

### Search a private team collection

Use the v1.8.2 Linux image or a source build with `shared`. A private deployment needs an identity issuer, HTTPS, and an administrator to configure a source folder and collection grants. The administrator runs `service-doctor`, starts the service and waits for the first sync. The reader asks the question at `POST /v1/query` and reopens the result at `GET /v1/evidence/{chunk_id}` under the same signed identity. The [dashboard Search view](../infra/review/README.md#search-authorized-documents) and [signed MCP search](../crates/rust-rag/README.md#guided-relationships-on-a-shared-service) use the same grants and evidence. [Private service runbook](../infra/private-vm.md#prepare-trusted-inputs) · [Try it with a synthetic identity](../infra/private-vm.md#synthetic-identity-and-tls-on-a-disposable-vm)

### Confirm a relationship across files

Start with the v1.8.2 Linux image and [walk through Graph RAG with declared links](../infra/private-vm.md#try-graph-rag-with-declared-links). The walkthrough uses two Markdown files, a signed reviewer and two readers. It works without a model server. A guided lookup previews the start entity, ordered relations and applicable setting. The reader confirms the interpretation and reopens the evidence for each hop. Add [model extraction](../infra/private-vm.md#enable-company-graph-rag) when links need to come from prose. [Dashboard](../infra/review/README.md#confirm-a-read-only-lookup) · [Shared MCP](../crates/rust-rag/README.md#guided-relationships-on-a-shared-service) · [Upgrade or roll back](../infra/private-vm.md#upgrade-or-roll-back-the-service)

### List the sources a reader can access

On a shared build, send a signed `POST /v1/sources/list` with `{"collection":"manuals","limit":50}`. Discover readable collection names from the signed `GET /v1/operator/status` response. The result contains the count of committed sources in that collection and one page of paths, source IDs and current revisions.

Keep the reader, collection and page limit constant. Pass `next_cursor` as `cursor` on the next request until the service returns null. A stale cursor gets `INVENTORY_CHANGED`. Discard the earlier pages and start a new listing. The inventory describes committed indexed sources. Check the sync record separately for outstanding or skipped files.

Use a [shared MCP build](../crates/rust-rag/README.md#guided-relationships-on-a-shared-service) to call the same operation through `list_sources`. Call `list_collections` first to discover the collections the signed reader can access. To source documents from a company repository, see the [trusted Git mirror recipe](../infra/private-vm.md#index-a-company-git-repository).

## Install from this repository

Install Rustup, then run Cargo from the checkout so it uses the pinned Rust toolchain. Windows source builds need the MSVC x64 C++ build tools. Linux builds need a C compiler and standard linker. On Ubuntu, the `build-essential` package supplies both. The binary bundles SQLite. [Rustup installation](https://rust-lang.github.io/rustup/installation/index.html) · [Pinned toolchain](../rust-toolchain.toml)

~~~sh
cargo install --path crates/rust-rag --locked
rust-rag --help
~~~

Choose the features you need. Re-run install with the same options and `--force` if replacing an existing binary.

| Cargo feature | Adds |
| --- | --- |
| None | Markdown, text, Obsidian exclusions, SQLite FTS5, exact evidence, update and removal. |
| `pdf` | Bounded text-layer PDF worker and page citations. No OCR. |
| `ocr` | Experimental Linux worker for scanned and table PDFs. Uses a fresh index and a separate offline worker image. |
| `docx` | Bounded Word main-body extraction and paragraph or table-cell citations. |
| `xlsx` | Reader for Excel cells in personal and shared folder indexes with worksheet and cell citations. |
| `model` | OpenAI-compatible endpoint for embeddings, typed graph extraction, or cited answers, plus a model-free graph demo. |
| `inference` | Pinned BGE weights and in-process ONNX embeddings. Operator supplies and pins the ONNX Runtime shared library. |
| `mcp` | Read-only stdio search and citation reopening for an existing personal index. |
| `dashboard` | Local read-only browser dashboard and health snapshots for a personal index, with opt-in CLI activity history. |
| `shared` | Authenticated HTTP, independently versioned policy, trusted collections, and local backup and recovery. |
| `aws` | Shared service with optional S3 and Neptune adapters. See [deployment verification](../status.md). |

## Install the Windows ZIP

[Download the Windows x64 ZIP](https://github.com/skigsy/AnyRAG/releases/download/v1.8.2/rust-rag-1.8.2-windows-x64.zip) from the [v1.8.2 release](https://github.com/skigsy/AnyRAG/releases/tag/v1.8.2). Use a Windows desktop with .NET Framework 4.8. [Verify the package](evidence.md#verify-package-provenance), choose **Extract All** and keep the extracted files together. Open **AnyRAG.exe**.

- **Try sample notes** fills in `refund deposit`. Press Enter, then open the venue result to check the May 12 deadline.
- Drag a folder onto the window, click **Choose folder…** or paste a path. Start with a small folder you trust. AnyRAG reads its subfolders too. Drop one folder at a time. A dropped file is declined with a note to drop its folder instead.
- For a one-time search, leave **Save to my library** unchecked. Click **Read this folder**, enter a few words, then open a result. Choose **Refresh** after editing a file.
- AnyRAG reads text and Markdown, PDFs with selectable text, the main body and tables of .docx files, and literal cells in .xlsx workbooks. Look for the page, paragraph or worksheet cell beside the filename. Expand **Review skipped files** to see the first 20 issues. Image-only scans need OCR. Password-protected documents, older Office formats and formula results are outside this workflow.

### Your library

Select **Save to my library** before reading a folder to keep it on this computer. **Home** lists saved folders. Each one has its own searchable copy and up to five recent searches. Open a folder and select a recent search to run it again. **Clear history** removes those searches. To remove a folder’s index and history, use **Home** → **Forget…** → **Forget folder**. Your original files stay in place.

A saved folder refreshes when you open it, after changes while it’s open, and every two minutes to catch missed changes. **Refresh** checks immediately. No background service runs after you close the app. A missing drive leaves the saved copy in place. Reconnect the drive and reopen the folder. An incomplete scan can retain older passages, including an earlier readable version of a file. Check any warning and refresh before relying on a result.

The app runs the Rust engine on your PC. Temporary copies in `%LOCALAPPDATA%\AnyRAG\Sessions` are removed on normal close or when you return home. A crash can leave a copy there. Close all windows before removing leftover temporary sessions. Saved indexes, folder paths and recent searches live in `%LOCALAPPDATA%\AnyRAG\Libraries` until you forget them. Use a private Windows account and protect backups. The app adds no separate encryption. Local process monitoring can record folder paths and search words.

### Search across folders

Select **Search all saved folders** on Home. AnyRAG checks each saved folder and reports how many were available. It skips offline, unreadable or busy folders. Choose **Refresh** after edits or reconnecting a drive. Only the individual folder view watches for changes automatically.

The file type menu works in either view. Filtering happens before the result limit. Search returns up to 12 passages per folder and 30 overall, favoring matches for more of your words, then alternating between equally ranked folders. Hover over a match for its path. Click to open the indexed passage. If a newer scan has retired it, refresh and search again. Combined searches stay out of recent history.

### Browse documents

Choose **Browse** beside the folder name, or **Browse** on a saved folder on Home. Each readable document appears as a card with its type, page or passage count and opening text. Searchable PDFs show a rendered first page when Windows can draw it. Subfolders get their own headings after the folder’s own files. **Show more** loads the next 48.

Type part of a file name to filter as you type, or use the file type menu. Hover over a card for a larger preview of its first page or opening passage. Click it to open the reader at the start of the document. **Back to the start** returns there after you page through. In **Search all saved folders**, Browse shows up to 12 documents from each available folder. **Open folder** switches to that folder’s full shelf. **Search** returns to the search box.

Cards come from the index, so they match what search and chat can cite. Refresh after edits. Files that were skipped during reading do not appear.

### Read the source

Click any result or numbered citation. Keep asking questions with the source open. On narrow windows the preview moves below the results. Use the arrows to browse, **Return to citation** to get back to the highlighted text and **Close** to dismiss the preview.

- For a PDF up to 32 MB, Windows can render the original pages when the file still matches the indexed SHA-256. The highlighted passage appears above the cited page. If Windows can’t render the file or the bytes have changed, the reader shows the indexed text instead.
- Word, Excel, Markdown and plain text use the saved text in sections of up to six passages. The reader labels paragraphs and worksheet cells where available. It skips Office styling, formulas and macros.
- Refresh after edits. If the index has retired the citation, search again. A preview is evidence of the indexed version, which may differ from what is on disk today.

### Local chat on Windows

1. Choose **Try sample notes** → **Local chat**. Check the detected memory, logical cores and selected graphics or CPU option. Allow about 3 GB of free disk space.
2. Choose **Download and start**. The optional download is up to 2.54 GB. **Cancel** stops setup. Search works without any download. On later visits **Start local model** checks the saved files and works offline.
3. Type “When do we have to cancel to get our deposit back?” and click **Ask**. Click the numbered source, then ask “What exactly will they refund?” **Search** or Enter runs a keyword search.
4. **Clear chat** clears the conversation. The app keeps up to four exchanges in memory and leaves them out of search history. Changing the model, file type or folder clears them too. **Local model** → **Stop local model**, **Home** or closing the window stops the server that AnyRAG started.

**Storage and troubleshooting.** The app downloads [Qwen3-4B Q4_K_M](https://huggingface.co/Qwen/Qwen3-4B-GGUF/tree/bc640142c66e1fdd12af0bd68f40445458f3869b) and the [llama.cpp b13075 Windows runtime](https://github.com/ggml-org/llama.cpp/releases/tag/b13075) into `%LOCALAPPDATA%\AnyRAG\Models`. Downloads contact Hugging Face and GitHub and their delivery networks. AnyRAG verifies the [pinned file sizes and SHA-256 hashes](../windows/ModelSetup.cs) before use. If verification fails, choose **Repair and start** to replace damaged files. Close AnyRAG and remove the Models folder to reclaim space. Your library uses a separate folder.

The app chooses the Vulkan runtime for detected NVIDIA, Radeon RX and Intel Arc adapters. Detection is a recommendation. If startup fails, select **Use CPU only** and try again. Switching runtimes may download a second small archive. The model stays the same. Close other applications on low-memory PCs.

**Already have a server?** Choose **Local chat** → **Use an existing server**. In LM Studio, load a downloaded chat model and start the [local server](https://lmstudio.ai/docs/developer/core/server) in Developer on port 1234. Keep network sharing off. Alternatively run llama.cpp on port 8080 bound to `127.0.0.1`. Choose the server, click **Find models** and select a chat model. You control when that server stops.

**What the server sees.** Find models requests the [model list](https://lmstudio.ai/docs/developer/openai-compat). Ask sends the current question, up to two earlier questions with their answers, and up to eight matching excerpts of up to 1,200 characters each. A spreadsheet match includes its heading and nearby rows, so a price stays with its item. Each excerpt is labeled with a document letter, its file type and its page, paragraph or cell. File names and folder paths stay on this PC, but text can contain private details. If a reply is incomplete, Ask sends the same messages once more with that reply and a request to finish it. The app starts its own server on a temporary loopback port with a per-session key. Manual connections use fixed loopback ports without authentication. Both paths disable proxies and redirects for chat. Use a trusted server. Other servers may log or forward what they receive, and Windows process monitoring can capture search terms.


**How answers are checked.** For a follow-up, AnyRAG searches with both the new and previous question and keeps the passages the last answer cited. No file supplies more than two excerpts until other files have had a turn. The app checks that every source number exists and reopens the saved revision. If the answer states a figure without naming its source, AnyRAG looks for that figure in the other excerpts, adds the citation and notes it on the card. A reply that only names a source gets one more request. If it still states no facts, the card quotes the closest sentence from the cited passage and says so. When the model reports that the excerpts don’t answer the question, the card says so and offers the three closest passages. A reply with an invented source number is rejected. The app cannot check arithmetic or whether a claim follows from its sources, so open the citation before relying on it. If you see no answer, try a specific name or phrase and use **Search**. Check the server, selected model and port if discovery fails. These controls belong to the Windows app. The Linux image and shared service have separate setup steps.

### Verify the ZIP and use the command line

For a separate command-line index, the dashboard or Obsidian links, use the included **rust-rag.exe** from PowerShell. The following steps also check the ZIP before extraction.

Put the standalone Windows x64 ZIP and its release checksum manifest in the same local folder. In PowerShell, change to that folder and run:

~~~powershell
& {
  $archive = 'rust-rag-1.8.2-windows-x64.zip'
  $expected = @(Get-Content -LiteralPath 'SHA256SUMS.txt' -ErrorAction Stop |
    Where-Object { $_ -match ('^[a-fA-F0-9]{64}  ' + [regex]::Escape($archive) + '$') } |
    ForEach-Object { ($_ -split '  ', 2)[0] })
  if ($expected.Count -ne 1) {
    throw 'Expected one release checksum for the ZIP.'
  }
  $actual = $null
  $actual = Get-FileHash -Algorithm SHA256 -LiteralPath $archive -ErrorAction Stop
  if (!$actual -or $actual.Hash -ne $expected[0]) {
    throw 'The ZIP does not match the release checksum.'
  }
  $install = Join-Path $env:LOCALAPPDATA ('AnyRAG\' + [guid]::NewGuid())
  Expand-Archive -LiteralPath $archive -DestinationPath $install -ErrorAction Stop
  $env:PATH = "$install;$env:PATH"
  rust-rag --version
}
~~~

The ZIP supplies `rust-rag.exe`, bundles SQLite, and supports explicit Obsidian note links. The install folder and PATH change are local to your account and the PATH change applies to the current shell. Continue with the [source review walkthrough](#review-sources-and-explain-results) in that shell.

## Try personal search in the Linux image

On a Linux amd64 machine with Docker, [verify and load the v1.8.2 image](../infra/private-vm.md#load-a-reviewed-release-archive). In the same shell, as a regular user with Docker access, create a private workspace and run an offline search:

~~~sh
work=$(mktemp -d) || exit 1
mkdir -m 700 "$work/sources" "$work/index"
printf '%s\n' 'The workshop spare key is in locker 14.' > "$work/sources/workshop.md"

anyrag() {
  docker run --rm --pull=never --network none --read-only \
    --user "$(id -u):$(id -g)" \
    --mount "type=bind,src=$work/sources,dst=/sources,readonly" \
    --mount "type=bind,src=$work/index,dst=/index" \
    "$RUST_RAG_IMAGE" --state-dir /index "$@"
}

anyrag init
anyrag ingest /sources --review --json
anyrag query 'workshop spare key' --explain --json
~~~

Look for the locker 14 passage under `evidence` and its ranking under `explanation`. Copy that result's `chunk_id` and `revision` into `anyrag citation CHUNK_ID --revision REVISION --json` to reopen it. The container reads the notes through a read-only mount and keeps its index in `$work/index` between calls. For your own notes, set the source mount to the absolute folder path and choose a new private index directory.

## Add formats to a personal index

To use PDFs, install with `--features pdf`, initialize with `--upgrade`, and ingest with `--pdf`. If you need graph or semantic retrieval, initialize the advanced index too. Use [the Rust command reference](../crates/rust-rag/README.md) for the next steps.

To try scanned PDF ingestion, use the [experimental offline Linux OCR recipe](../infra/ocr/README.md). It creates a fresh index with region citations and binds the index to the worker fingerprint. The native PDF feature handles text-layer documents. [OCR qualification status](../status.md)

## Follow links in an Obsidian vault

The Windows ZIP and Linux image include `note-links`. If you build from source, use `cargo install --path crates/rust-rag --locked --features note-links`. Index your private vault as in [personal search](#search-your-own-files), then use a vault-relative Markdown path or a unique note name.

~~~sh
rust-rag --state-dir "$state" note-links "Equipment/CedarPump.md" --depth 2 --json
~~~

With the Linux image, use the `anyrag` helper from [the container quickstart](#try-personal-search-in-the-linux-image) and run `anyrag note-links "Equipment/CedarPump.md" --depth 2 --json`.

Each link shows its source note, target note and cited span. Reopen the returned chunk with `citation CHUNK_ID --revision REVISION --json`. The command follows literal `[[Note]]` and `[[Folder/Note|label]]` references. A heading fragment still points to the note. Open the note to check the heading itself. The command skips embeds, code, and comment text, and reports unresolved ambiguous or missing targets.

Save a rename or edit in the vault and run `ingest "$files" --sync` before traversing again. The command checks that each note still matches its indexed revision and uses no model. It follows up to three hops and reports when its read or traversal limits leave the result partial. These are navigation links. Use the reviewed relationship workflow for claims such as a component requiring another component.

## Check retrieval on your own questions

Create a private JSON Lines file with one case per line. For each case, give a question and the exact passages you need to see. Use source paths relative to the folder you indexed.

~~~jsonl
{"question":"Where is the spare pump filter?","expected":[{"path":"workshop.md","quote":"Its spare filter is stored in cabinet seven"}]}
~~~

This example uses the `examples/library` folder. Build the default CLI, initialize a private index, and ingest the folder before running the check. Use the same case file and result limit before and after a change.

~~~sh
rust-rag --state-dir "$state" check-retrieval "$cases" --limit 5 --json
~~~

The checker reopens each matching citation at its returned revision and checks the exact excerpt within one passage. A case passes when every expected excerpt appears among the returned candidates. The command reports counts and evidence ranks without printing your questions, paths or quotes. A miss makes it exit nonzero. Sync after source changes so the check reflects the current indexed files. For an advanced index with a built graph, add `--graph` and rerun the same cases to see which passages graph expansion adds or displaces.

Use `"expected":[]` for a query whose retrieval result should be empty. Any returned candidate fails this control, including a weak match. Use a separate answer check to test whether a model abstains when the retrieved passages lack the answer.

This optional check uses lexical retrieval and existing graph evidence. It makes no embedding or answer-model calls. Use it to evaluate support for known questions. Use separate checks for generated answers and authorized shared access. [Evaluation guide](rag-reference.md#evaluate-the-failing-stage)

### Compare retrieval options on the same questions

Use a source build with `inference`. First index the folder and prepare a compatible [embedding index](#local-semantic-search), [local reranker profile](#local-personal-reranking), and [local graph](#local-graph-for-declared-relationships). Use the same JSONL cases from the checker above.

```sh
rust-rag --state-dir "$state" check-retrieval "$cases" --compare \
  --limit 5 --candidate-depth 20 --evidence-bytes 49152 \
  --model-cache "$cache" --ort-library "$ort" --ort-sha256 "$ort_sha256" \
  --reranker-profile "$reranker_profile" --protect-graph-paths --json
```

The comparison uses the same final passage and byte limits for each arm. It reports where every expected excerpt made it through, what changed relative to the paired baseline, and any reranker fallback. Timings cover the retrieval stages inside the comparison. The overfetch arm takes a larger hybrid candidate pool before applying the final limits. Its reranked pair starts from those same candidates. The protected graph arm compares against ordinary graph search. Check missed excerpts, exact identifiers, and complete multi-hop cases before selecting a configuration. A result with `status: misses` still includes the full report and exits with a nonzero status. Only `--embedding-endpoint` sends the question to a configured embedding service. The comparison runs without an answer model.

### Include one neighboring passage

On a personal Markdown or text index, use the current source build and add `--adjacent-context` to `query` if you need to see supporting text next to a selected result. The optional `adjacent_evidence` field holds one additional passage from the same active source revision, with up to 4,800 bytes of text. Reopen it using its own `chunk_id` and `revision`.

Keep ordinary results in their original order. If you hand both fields to a reader, count the neighboring passage in the reader's context budget. A JSON `null` means the delivered results had no eligible neighboring passage.

## Local graph for declared relationships

Use the `model,inference` features and a private advanced index for this owner-local setup. Start with explicit relationships such as “Aster Panel depends on Vale Relay” so each graph hop has its own source. Point the [chat profile](../infra/model-endpoint.example.json) at your trusted local model and choose the relations relevant to your workload. The documented Windows Vulkan and Linux CPU comparisons use pinned Qwen3-4B and [local BGE embeddings](#local-semantic-search). [Runtime, model and benchmark pins](evidence.md#reproduce-the-mixed-graph-quality-run)

~~~sh
rust-rag --state-dir /private/index extract-graph --model-endpoint /private/graph-local.json --json
rust-rag --state-dir /private/index query "Which controller depends on the relay using this part?" --graph --mode hybrid --model-cache /private/model --ort-library /trusted/onnxruntime --ort-sha256 <sha256> --limit 5 --json
~~~

Ingest the sources and run `embed` first. Use the actual platform library file path for `--ort-library`. Repeat the query without `--graph` and check both citations. Explicit source text still needs a direction check when the edge comes from a model. For broader prose, compare a stronger local or approved hosted extractor on a separate index. If a value or relation exists in authoritative records, use the record lookup first.

For direct and graph evidence in the same result, try `query --graph --protect-graph-paths` with the current source build. It protects leading direct evidence and reserves a complete reviewed or declared path when its exact citations fit the result limit. The local CLI uses protected graph selection without a reranker. A signed typed-graph service also accepts `"protect_graph_paths": true` in its query JSON. In that mode, the shared reranker can order selected passages while keeping the protected group together. Answer delivery applies its own context budget and reports a path only when it delivers every required citation.

### Opt into source-first extraction

For declared dependency, requirement, ownership, membership and usage in owner-local Markdown or text, use a source build with `--features model,inference,dashboard`. The Windows standalone ZIP covers personal keyword search and the dashboard. Use a fresh advanced index containing only Markdown or text. The source-first lane derives direction from the source, uses a local model to screen proposals and waits for operator confirmation before publication. Unrecognized wording can produce an empty result. A document over 12,000 characters can remain pending.

Separate current material from historical or retracted material with an explicit Markdown heading such as `Historical operating notes`, `Retracted dependency records`, or `Wiring records (superseded)`. The status words are archived, historical, obsolete, retracted, superseded and withdrawn. Scope applies to nested sections until the next heading of the same or higher level. Use explicit labels such as `Retraction notice:` for unheaded material. The model can still propose teaching examples and retracted statements, or miss valid links. Check the quote in the source document and confirm only current relationships in the stated direction.

The Windows Vulkan reference uses Qwen3-14B Q4_K_M, llama.cpp b12207 and local BGE embeddings. It used an RTX 5080 with 16 GB VRAM. Verify the 9.0 GB weight file against SHA-256 `500a8806e85ee9c83f3ae08420295592451379b4f8cf2d0f41c15dffeb6b81f0`. Configure the [chat profile](../infra/model-endpoint.example.json) with a literal loopback URL, `"response_format": "schema"` and `"max_tokens": 512`. The verifier can receive the bounded full active document over loopback. [Pinned model](https://huggingface.co/Qwen/Qwen3-14B-GGUF/commit/c75e7b2d0234068f674a1bacf548ea32e27ccd29) · [Runtime pins](evidence.md#reproduce-the-mixed-graph-quality-run)

~~~sh
rust-rag --state-dir /private/index extract-graph --source-clauses --model-endpoint /private/graph-local.json --json
rust-rag --state-dir /private/index graph-review list --json
rust-rag --state-dir /private/index graph-review approve <proposal-id> --json
rust-rag --state-dir /private/index graph-review dismiss <proposal-id> --json
~~~

Use `dashboard --review-queue` with the same state directory to inspect pending proposals and their source quotes in your browser. The dashboard reads the queue. The terminal applies decisions. Pending and dismissed proposals are unavailable to graph traversal. Ordinary keyword and vector retrieval can still return their source passages. An approval checks the file against the indexed revision. Sync after an edit or deletion to retire affected proposals, approved links and citations. Extraction with a different model profile replaces the previous graph and review queue.

Extraction defaults to 32 passages. Repeat it while `progress.ready` is positive and inspect any deferred or quarantined work. Use the hybrid query above with graph off and on after confirming the relevant links. Check the ordered relation and open both exact citations. Sync an edit before re-extraction, then verify the retired citation is unavailable. The scoped recipe leaves shared extraction, broader paraphrases, deeper paths, other hardware and scanned documents to their own qualification.

## Review sources and explain results

Use the standalone Windows ZIP from `v1.0.0` or later, or a source build from this checkout for this walkthrough. The `v1.0.0-rc.2` executables predate these commands.

Use `ingest --review --json` to see what happened to individual files. Review rows show the path, relative to the selected folder when available, the outcome, and the reason when one applies. A failed update can retain a previously indexed revision. A `recheck_deferred` row means the indexed revision was kept and ingest will check its content on a later pass. A successful sync lists retired paths as `removed`.

This PowerShell walkthrough uses the default build and writes three invented files in a new temporary folder. It opens the exact passage for a reader's question, then tests the saved citation after an edit and a deletion.

~~~powershell
$work = Join-Path $env:TEMP ("anyrag-review-" + [guid]::NewGuid())
$source = Join-Path $work 'sources'
$state = Join-Path $work 'index'
New-Item -ItemType Directory -Path $source -Force | Out-Null
$note = Join-Path $source 'workshop.md'
[IO.File]::WriteAllText($note, 'After hours, the workshop spare key is in locker 14.')
[IO.File]::WriteAllText((Join-Path $source 'stock.csv'), 'item,count')
[IO.File]::WriteAllBytes((Join-Path $source 'broken.txt'), [byte[]]@(255))

rust-rag --state-dir $state init --json
rust-rag --state-dir $state ingest $source --review --json
$result = rust-rag --state-dir $state query 'Where is the workshop spare key?' --explain --json |
  ConvertFrom-Json
$result.explanation | ConvertTo-Json -Depth 8
$saved = $result.evidence[0]
rust-rag --state-dir $state citation $saved.chunk_id --revision $saved.revision --json

[IO.File]::WriteAllText($note, 'After hours, the workshop spare key is in locker 27.')
rust-rag --state-dir $state ingest $source --sync --review --json
rust-rag --state-dir $state citation $saved.chunk_id --revision $saved.revision --json
$current = (rust-rag --state-dir $state query 'Where is the workshop spare key?' --json |
  ConvertFrom-Json).evidence[0]
rust-rag --state-dir $state citation $current.chunk_id --revision $current.revision --json
Remove-Item -LiteralPath $note
rust-rag --state-dir $state ingest $source --sync --review --json
rust-rag --state-dir $state citation $current.chunk_id --revision $current.revision --json
~~~

The first ingest indexes `workshop.md`, skips the CSV and reports the invalid encoding in `broken.txt`. The first citation opens the locker 14 passage. The next two successful ingests retire the saved revision, first by replacing it with the locker 27 passage and then by removing the source. Both retired citation requests return an error and exit with a nonzero status. Citation reads use the committed index. Ingest changes or sync deletions before checking a citation against the latest indexed state. The revision and passage IDs are derived from the source and its content. Indexing the same bytes again at the same path can make the original citation active again.

In `query --explain`, match each result to its evidence by `chunk_id`. The explanation lists the observed retrieval signals, original rank before reranking and final rank. The evidence carries lexical scores, cosine similarity, term coverage or graph assertions when available. The query also reports warnings and coverage. A disabled stage was unselected, incomplete coverage reflects a limit or pending work, and a reranker fallback keeps the first-stage order with the reported reason. The explanation flag leaves evidence, ranking and citation IDs intact. Ranking signals help diagnose retrieval. Read the passage before using it to support an answer.

Graph results use `graph_support.assertion_status` to identify how a link was published. `extracted_unverified` is a model assertion published without review, `reviewed` is a confirmed link, and `declared` is a catalog link published by policy. `graph_support.path_contains_unverified_assertion` flags an unverified assertion in the path even when the displayed link was reviewed or declared. Inspect the cited source and the full path before using a relationship. [Graph evidence and limitations](evidence.md#graph-retrieval-and-link-accuracy)

Use this route with an owner-controlled personal index. The [shared service](#personal-notes-and-shared-deployments) checks current grants when readers reopen citations. Treat paths and passage text as private when deciding where to run a consuming harness.

## Word documents

Install with `--features docx`, run `rust-rag init --upgrade` for your private index, then run `rust-rag ingest <folder> --docx --json`. Combine `--docx` and `--pdf` when both features are built. Shared folder and S3 connectors admit Word files when built with `docx`.

The reader handles Strict and Transitional DOCX packages with the standard main document path. It indexes the visible main-body view of paragraphs, headings, and simple tables. Inserted text is included. Deleted and hidden runs, headers, footnotes, comments, and embedded content are excluded. Table anchors identify physical XML cells in reading order. Display layout, merged-cell reconstruction, and nested tables are outside this view. The reader skips external relationships and rejects malformed, encrypted, macro-enabled, or oversized packages. [Anchor format and limits](../crates/rust-rag/README.md#word-citations)

## Local semantic search

Install with `--features inference`. Inspect `rust-rag model-manifest` before fetching weights. Use `rust-rag model-install --cache <private-cache> --download` to download the pinned files or `--from <verified-files-folder>` to import them offline. Get an ONNX Runtime 1.24+ library from a trusted distribution, verify the release, then calculate the library's SHA-256. Pass the absolute library path and hash on each invocation.

~~~sh
rust-rag init --upgrade
rust-rag ingest /path/to/notes
rust-rag embed --model-cache /private/model --ort-library /trusted/libonnxruntime.so --ort-sha256 <sha256>
rust-rag query "Find the maintenance procedure" --mode hybrid --model-cache /private/model --ort-library /trusted/libonnxruntime.so --ort-sha256 <sha256> --json
~~~

Repeat `embed` while `progress.ready` is positive. If work is deferred, check `next_retry_unix` or `provider_paused_until_unix`. Inspect quarantined passages and use `embed --retry` with the same model arguments after correcting a problem. Linux operators should use trusted runtime paths and loader environments. Keyword and graph modes work independently of this library.

To change the active embedding model, run `embed` with the new model settings. For example, configure a trusted endpoint using the [embedding profile](../infra/embedding-endpoint.example.json), then run the following commands against the same private index.

~~~sh
rust-rag embed --embedding-endpoint /private/embeddings.json --json
rust-rag query "Find the maintenance procedure" --mode vector --embedding-endpoint /private/embeddings.json --json
~~~

Changing the model replaces the previous vectors. Source passages and their citations stay anchored to their indexed revisions. Wait for enrichment to finish before relying on complete vector coverage. Use a separate private index when comparing both models or when you want to keep the previous vectors available for rollback. The endpoint receives the text it embeds, so use a destination approved for that data.

### Local shared reranking

Opt into the pinned Ettin 150M model to reorder the first 15 authorized candidates using up to 68 tokens per question–passage pair. It keeps the first-stage order for an exact identifier found in the evidence. Reranking is opt-in. Compare the initial order and reranked order on your own questions, including full citation coverage, timeouts and added latency.

Build from source with `shared,inference`. On x86-64 the runtime checks for AVX2. The example profile uses the publisher's AVX-512-named INT8 export and Linux x64 ONNX Runtime 1.24.4. An AVX2-only host needs its own compatibility check. Verify the library SHA-256 `d132535d051344ff5c64c9c200004150559049a81ed330eb4422c1962fb6b7e4` before using the example profile. Use the corresponding trusted library and checksum on another platform.

Prepare the model on a local Linux filesystem, such as your Linux home directory under WSL. The build helper composes the quantized encoder and the classifier head from five publisher files, verifies every file, and writes the two pinned runtime files to a new directory. The tested preparation used Python 3.12, NumPy 2.5.4, ONNX 1.17.0 and protobuf 7.36.2. [Publisher revision](https://huggingface.co/cross-encoder/ettin-reranker-150m-v1/commit/cfa56e0d46b3a6ad6a710afbc3f202a5f2290aae)

~~~sh
model_root="$HOME/.local/share/rust-rag-models"
mkdir -p "$model_root/ettin-input"
publisher="https://huggingface.co/cross-encoder/ettin-reranker-150m-v1/resolve/cfa56e0d46b3a6ad6a710afbc3f202a5f2290aae"
curl -fL "$publisher/onnx/model_qint8_avx512.onnx" -o "$model_root/ettin-input/encoder.onnx"
curl -fL "$publisher/2_Dense/model.safetensors" -o "$model_root/ettin-input/dense.safetensors"
curl -fL "$publisher/3_LayerNorm/model.safetensors" -o "$model_root/ettin-input/norm.safetensors"
curl -fL "$publisher/4_Dense/model.safetensors" -o "$model_root/ettin-input/output.safetensors"
curl -fL "$publisher/tokenizer.json" -o "$model_root/ettin-input/tokenizer.json"
python3 -m venv "$model_root/ettin-build"
"$model_root/ettin-build/bin/python" -m pip install numpy==2.5.4 onnx==1.17.0 protobuf==7.36.2
"$model_root/ettin-build/bin/python" scripts/prepare_ettin_reranker.py \
  --source "$model_root/ettin-input" --output "$model_root/ettin150"
~~~

Run the helper from the repository root. Use absolute paths in the administrator's shared profile, with `model_dir` pointing to the new bundle.

~~~json
{
  "reranker": {
    "model": "ettin-150m",
    "model_dir": "/private/ettin150",
    "runtime_library": "/trusted/libonnxruntime.so.1.24.4",
    "runtime_sha256": "<verified library sha256>"
  }
}
~~~

Run `service-doctor` with the profile and look for `"reranker":"ready"`. To opt in, include `"rerank":true` in an authenticated `POST /v1/query` body. The model scores only the question and authorized candidate passages in process. When scoring is unavailable or times out, the service returns the first-stage order with a bounded fallback reason. Existing queries keep their first-stage order by default.

Profiles without `model` select the earlier `minilm-l2-v2` export. Set the model explicitly for a new deployment.

## Search an Excel workbook

Build with `--features xlsx`, initialize a personal index with `init --upgrade`, and run:

~~~sh
rust-rag --state-dir /private/index ingest /private/workbooks --xlsx --sync --review --json
rust-rag --state-dir /private/index query "azurite relay" --json
~~~

Each indexed value carries an anchor such as `sheet:Inventory!C7`. Pass the returned chunk ID and revision to `citation` to reopen the value. The reader uses visible worksheets and literal cell values. It skips formula cells, including their cached values. Numbers use their stored values. For a sum, join, or filtered report, use a spreadsheet or database tool and cite the contributing cells separately.

### Find a value by its row and column labels

On a current build, ingest Word or Excel into a new advanced index. Ask a question that includes the exact first-column row label and first-row column header. Use keyword or hybrid retrieval with room for at least three results. In a single index, a matching table can supply three separately reopenable citations for the cell, row label, and header. Shared search ranks across readable collections under one result limit. Increase that limit if needed and check that all three citations are present before using them as table proof.

This lookup uses parser-verified flat tables and unique matches within one table or sheet. An Excel sheet needs a contiguous unmerged grid with literal values starting at A1, including a populated corner. A Word table needs aligned unmerged cells with one paragraph per cell. With Graph RAG enabled, table evidence can fill the result when traversal adds no evidence. For any other layout, use ordinary retrieval and verify the value against the source. Rebuild an older index into separate state to add this layout metadata.

## Inspect what the dashboard indexed

Open the live personal dashboard and pair it with the access code from the terminal. In **Indexed sources**, browse the first 50 sources or paste a `source_id` from query output. Open a source to see its first 30 indexed passages, including their offsets and any page or cell anchor. Each preview shows up to 1,200 characters.

To review skipped, failed, or deferred files, save the JSON from `ingest --review --json` to a private file and select it in **Review skipped and failed files**. The browser reads the report locally.

## Search a personal index from an MCP client

Build with `mcp`. Add `pdf` if you want to index the text-layer PDF in the synthetic example. Keep the index outside the checkout and cloud sync folders. Substitute your own absolute paths.

~~~sh
cargo install --path crates/rust-rag --locked --features mcp,pdf
rust-rag --state-dir /private/rust-rag-index init --upgrade
rust-rag --state-dir /private/rust-rag-index ingest examples/library --pdf
~~~

In an MCP client that uses an `mcpServers` configuration, register the executable as a local stdio server. The executable path on Windows ends in `rust-rag.exe`.

~~~json
{
  "mcpServers": {
    "rust-rag": {
      "command": "/absolute/path/to/rust-rag",
      "args": ["--state-dir", "/private/rust-rag-index", "mcp"]
    }
  }
}
~~~

The server supports MCP `2025-11-25` over stdio. Try `search` with `{"question":"greenhouse","limit":5}`. Use `"graph":true` to include indexed typed graph evidence from an advanced personal index. The server uses the CLI's lexical retrieval and citation fields, including page and offsets when available. It accepts up to 20 results per call. If the response exceeds 512 KiB, retry with a smaller limit. [MCP stdio specification](https://modelcontextprotocol.io/specification/2025-11-25/basic/transports)

Use `open_citation` with the `chunk_id` and `revision` from a search hit. It returns the same exact evidence as the CLI citation command. An edit or deletion followed by a successful sync retires the old citation.

To exercise discovery and a PDF citation without a model, save the configuration as `mcp.json` and run the pinned MCP Inspector CLI. The recipe was exercised with Node.js 24.22.1.

~~~sh
npx --yes @modelcontextprotocol/inspector@2.14.0 --cli --config mcp.json --server rust-rag --method tools/list --format json
npx --yes @modelcontextprotocol/inspector@2.14.0 --cli --config mcp.json --server rust-rag --method tools/call --tool-name search --tool-arg 'question=demonstration pump cabinet nine' --format json
~~~

The tool reads one index chosen at launch. Each search sees committed index changes on its next call. Update or remove documents separately with the CLI. The server uses SQLite read-only access with rollback journal DELETE mode. Stop MCP before changing journal modes with external tools. If the server refuses a WAL index, restore or rebuild an index in the supported mode. [SQLite journal format](https://www.sqlite.org/fileformat.html#file_format_version_numbers)

The stdio server uses model-free search by default. Your MCP client receives passages and citation paths and may send them to its model provider. Use a local client and local model for data that must stay on the machine.

For a model-connected client, forward `structuredContent` when available and
use the JSON text in `content` as a compatibility fallback. Keep each
`chunk_id` and `revision` with the answer. To verify a quote against the
current index, run the citation command with both values.

~~~sh
rust-rag --state-dir /private/rust-rag-index citation CHUNK_ID --revision REVISION --json
~~~

If the source changed and the saved citation is unavailable, search the
current index again and cite the new result.

For a graph-off search, request compact evidence explicitly.

~~~json
{"question":"greenhouse","limit":5,"format":"compact"}
~~~

Each ranked passage has a full `chunk_id`, its text and source location.
Its `source` is a zero-based index into `sources`, which holds the source
path, hash and revision. Pass the passage's `chunk_id` and its source's
`revision` to the citation command. Use the default `full` format for
per-result ranking diagnostics or graph evidence. [Paired benchmark](benchmarks.md#compact-mcp-evidence)

AnyRAG controls delivery only for its own `answer` command and the shared
service's `answer_endpoint`. An MCP client decides what reaches its model.
Every `search` result returns the evidence twice for compatibility: as
`structuredContent` and as JSON text in `content`. A client that forwards both
sends each passage twice. Forward one representation, label passages per
request, accept only labels sent in that request, and resolve them in code to
`chunk_id`, source, `revision` and range before reopening the citation.
Ranges count Unicode scalar values, not UTF-16 units; in JavaScript, slice
`[...text]`.
[`examples/mcp-answer-client.mjs`](../examples/mcp-answer-client.mjs) is a
dependency-free reference client that does this against an OpenAI-compatible
chat endpoint and reports omitted passages without their text. Its offline
test uses synthetic files and a loopback endpoint that records each request.

~~~sh
RUST_RAG_BIN=/absolute/path/to/rust-rag node --test examples/mcp-answer-client.test.mjs
~~~

### Local personal reranking

Add the `inference` build feature and use the same pinned model files and trusted runtime described in [local shared reranking](#local-shared-reranking). Save the inner `reranker` object as a standalone JSON file with `model`, `model_dir`, `runtime_library` and `runtime_sha256`. Choose this profile when launching the command or MCP server.

~~~sh
rust-rag --state-dir /private/rust-rag-index query 'demonstration pump cabinet nine' --limit 5 --reranker-profile /private/reranker.json --json
rust-rag --state-dir /private/rust-rag-index mcp --reranker-profile /private/reranker.json
~~~

For MCP, append `--reranker-profile` and the profile path to the server's launch arguments, then add `"rerank":true` to a search call. The request can retrieve up to 20 candidates. Ettin scores at most the first 15. The response preserves complete citation objects, including PDF page and offsets, and reports `reranking.status`. A fallback returns the original candidate order.

With the current source build, pair `--candidate-depth` with a local reranker profile to compare a larger first-stage candidate pool while keeping the final result limit fixed.

```sh
rust-rag --state-dir "$state" query "Find the maintenance procedure" --mode hybrid \
  --model-cache "$cache" --ort-library "$ort" --ort-sha256 "$ort_sha256" \
  --reranker-profile "$reranker_profile" --candidate-depth 20 --limit 5 --json
```

Inspect `candidate_selection` for the configured depth, fetched count, returned count, and whether the output used the wider reranked pool or the normal top results. A fallback keeps the normal top results. Native table proofs stay together. Use the comparison command to distinguish gains from retrieving more candidates and gains from reordering the same pool.

## Personal notes and shared deployments

For team use, choose a trusted OIDC issuer and enforce grants with the [shared profile](../infra/shared.profile.example.json) and [private VM runbook](../infra/private-vm.md). For company Graph RAG, use `rust-rag plan company --json` to start with the portable shared service and select a target. The [deployment recipes](../infra/README.md#deployment-targets) describe host and provider requirements. The [reference](rag-reference.md) explains adapters you can integrate, including pgvector and rerankers.

Use the v1.8.2 portable Linux image or a source build with `shared` to enable a collection publication policy. A team can publish routine catalog links automatically and send prose, conflicts, or high-impact links to review. Reviewers use their own signed tokens and need read and review grants for the collection. [Company publication and review](../infra/private-vm.md#review-shared-graph-relationships) · [Operator rehearsal](rehearsal.md)

### Rehearse private Graph RAG with synthetic sources

Build the shared executable from the checkout. With Python 3.10+ and OpenSSL available, run the rehearsal against that binary. On Windows, use `python`, `rust-rag.exe`, and a new receipt path under your temporary directory. Pass `--openssl` with the path to OpenSSL if it is outside `PATH`.

~~~sh
cargo build --locked --features shared --bin rust-rag
receipt_dir="$(mktemp -d)"
python3 -B scripts/rehearse_shared.py --binary target/debug/rust-rag --receipt "$receipt_dir/team.json"
cat "$receipt_dir/team.json"
~~~

The rehearsal starts the actual shared service on loopback with short-lived synthetic identities and a controlled model endpoint. It tests both graph hops, exact citation spans, denied evidence, source changes, revocation, and recovery. The receipt records pass, fail, and unexercised checks. Follow the private VM runbook when you are ready to configure a trusted issuer and real storage. The synthetic rehearsal checks service behavior with deterministic inputs. Model quality and live deployment have their own [release checks](project/plan.md#execution-order-and-release-criteria).

For the current source's publication and review workflow, run the separate signed service test. It checks declared links, the review queue, access grants, stale requests, policy changes, and restore with synthetic sources.

~~~sh
cargo test --locked --features shared signed_http_company_graph_publication_review_and_restore
~~~

### Rehearse a cited company answer on Linux

Use the shared build, Python 3.10+, OpenSSL, and the pinned CPU model and server from the private VM guide. The Ubuntu package `libgomp1` supplies a library used by that server. Verify the archive and weights against the published hashes before unpacking or running them. Store both outside the checkout. [Pinned model and runtime](../infra/private-vm.md#verify-a-generated-graph-rag-answer)

Start the model in one terminal on the same Linux host as the source-built executable. Adjust the paths to your verified inputs.

```sh
llama_dir=/path/to/llama-b12207
LD_LIBRARY_PATH="$llama_dir" "$llama_dir/llama-server" \
  --model /path/to/Qwen3-4B-Q4_K_M.gguf --alias local-qwen \
  --host 127.0.0.1 --port 8081 --threads 4 --ctx-size 4096 \
  --parallel 1 --n-gpu-layers 0 --seed 42 --jinja --reasoning off
```

Once the model is ready, run the signed rehearsal from the checkout in a second terminal.

```sh
cargo build --locked --release --features shared
receipt_dir="$(mktemp -d)"
python3 -B scripts/rehearse_company.py --binary target/release/rust-rag \
  --receipt "$receipt_dir/company.json"
cat "$receipt_dir/company.json"
```

The rehearsal creates a fresh index, two invented source notes, a restricted control, and temporary signing keys. It asks for the catalog identifier alone, verifies `KS-5815` and both exact citations, and checks refusal of a reader's restricted model destination. It returns a nonzero exit code and a redacted receipt on an observed failure. Stop the model after the run. The receipt covers the shared process and its configured loopback endpoint. Record the verified archive and weight hashes separately when pinning a run. The private VM route covers container networking, TLS and operator-supplied identity. [Portable deployment and recovery](../infra/private-vm.md)

## Update, remove, export

- Re-run `ingest <folder>` while `deferred_sources` is positive to continue bounded work. Changed files receive priority and unchanged-looking files are periodically rehashed. Use `--sync` to remove missing sources after a fresh complete scan. An unreadable file keeps its previous revision. A successfully decoded blank file retires its previous passages and derived evidence.
- `rust-rag remove <source-id>` or `remove --all` removes derived data from the active index and leaves original files. Backups, exports, and physical media have separate retention.
- `rust-rag export --output /private/location/evidence.jsonl` writes active passages to a new private file. It does not print the corpus. Treat the export as sensitive.
- `init --upgrade` can save a pre-upgrade rollback copy in the state directory. `status` and `remove` report retained copies. These copies may contain passages you later remove from the live index. Use `discard-rollback --confirm` to remove them once you no longer need them.

### Check that a folder sync finished

Use `--require-complete` when a scheduled job needs to flag unfinished indexing. Add `--review` while troubleshooting to see each inspected file's outcome. Use the same state directory and source folder as your original ingest.

```sh
rust-rag ingest /path/to/sources --sync --require-complete --review --json
```

The command prints the ingest report and exits nonzero if the inventory is incomplete, reconciliation is blocked, sources are deferred, or a file fails. Check `inventory_complete`, `sync_reason`, `deferred_sources`, and `failures` to decide what to fix or retry.

An incomplete run can still apply changes. For example, an unreadable edit can leave its previous revision searchable while a different file that was confirmed missing is removed from the index. Fix the reported source problem, rerun the command, and reopen the citation for the repaired file to confirm it points to the current revision.

### Upgrade, roll back, or uninstall

Before replacing a binary, record its version and features with `rust-rag capabilities --json`. Keep the old binary and a verified pre-upgrade backup. For personal use, close other readers and writers before copying the private state directory. For shared use, use the service backup and recovery procedure. Run the new binary against a separate copy or test deployment first and confirm a known citation and the current grants before switching traffic.

If you need to roll back a personal index after a schema upgrade, stop the new binary and run the previous binary against the verified pre-upgrade state. For shared rollback, keep client traffic closed while you start the previous image with its compatible profile and state, then restore, reconcile, and verify current sources and grants. An extractor change can alter the deployment fingerprint even when the endpoint URL and model name stay the same. Use a fresh index for the new image if `service-doctor` rejects the previous state. [Shared upgrade and recovery procedure](../infra/private-vm.md#upgrade-or-roll-back-the-service)

To remove a Cargo-installed executable, run `cargo uninstall rust-rag`. For a copied executable, remove the program from its install location and remove any PATH entry you added. For a shared image, stop the service and follow the host’s deployment teardown. Manage indexes, model caches, exports, and backups through their separate retention procedures.

### Search a decision timeline

Keep the current document in its normal index. For decisions that need a searchable history, save explicitly approved versions as separate, dated Markdown files in a private history folder. Include the same decision identifier, the effective date, and the recorded decision in each file. Use a separate state directory so a current-document search uses the current source by default.

```sh
rust-rag --state-dir "$history_index" init --json
rust-rag --state-dir "$history_index" ingest "$dated_versions" --json
rust-rag --state-dir "$history_index" query "DEC-142" --limit 10 --json
```

Read the effective dates and reopen each quote using its returned chunk ID and revision. Query results are ranked by relevance. Use the dates in the sources to put them in chronological order. The filename can record when a snapshot was saved. Use the date stated in the document for when the decision took effect.

Apply retention to the dated files explicitly. Delete the snapshot that should expire, run `ingest "$dated_versions" --sync --require-complete` against the history index, and verify that its old citation no longer opens. Manage copies in backups and exports separately. In a shared deployment, give history its own collection grants and check that clients scope current-state searches to the current collection.

## Privacy

A hosted agent may send paths, queries, and returned passages to its model. For strict local use, run the CLI and the consuming application locally. Any embedding, extraction, or answer endpoint is a separate processing choice. Keep credentials out of chat, logs, profiles, and Git. See [security](../SECURITY.md).

## Current limits

Query results are candidate context, including weak matches. Verify the cited text before drawing a conclusion. The default tokenizer can conflate identifiers that differ by punctuation, such as C++ and C#. It can match complete CJK terms, with no language-specific segmentation. Graph coverage reports whether a seed came from a ranked exact entity, an active catalog identifier, or lexical coverage. The native shared service traverses within each collection. See [status](../status.md) for portable service and cloud qualification.

## Development

`cargo test --locked` runs the default tests. Run the matching feature tests and the synthetic binary walkthrough before claiming support for a composition. See the [plan](project/plan.md) for the release and verification gates.

### Windows candidate qualification

Build the minimal x64 archive with [the release builder](../scripts/build_native_release.py) from a reviewed commit. Choose a short output path outside sync folders. The builder creates two MSVC build trees under the output parent, and deep paths can prevent the bundled SQLite object from being written. Keep the ZIP, SHA-256 manifest, SBOM, and provenance together. For the clean client check, copy the ZIP and [test script](../scripts/test_native_windows.ps1) to the guest. Use a standard account with a Unicode profile path containing spaces and a locally redirected Documents folder. Disconnect networking before running.

~~~powershell
powershell.exe -NoProfile -File .\test_native_windows.ps1 -Archive .\rust-rag-1.8.2-windows-x64.zip -ExpectedSha256 <recorded-ZIP-SHA256>
~~~

Record Defender and SmartScreen observations for the exact distribution bytes. The isolated Windows container test and host walkthrough are separate from this guest check.

## See what comes back

**Can we still get our deposit back?** The venue and the caterer sent different deadlines. You remember reading both. You have no idea what you called either file.

Here’s what a search for `refund deposit` turned up in a folder of sample notes.

<img src="assets/first-search.svg" width="100%" alt="The venue will refund the deposit if we cancel by May 12. Source, venue.md." />

The deadline is **May 12**. May 20 was the caterer’s head count. Open the matching passage and you can see exactly which promise you’re relying on.

If somebody changes the agreement and you sync the folder, AnyRAG retires the old citation. You’ll know to look again before you make the call.

### Which folder was it in?

Choose **Search all saved folders** on the home screen. Try a name, then narrow the results to Word, Excel, PDF, Markdown or plain text. If a drive is unplugged, you’ll see how many folders were available. Choose **Refresh** when it’s back.

### See what’s in a folder

Choose **Browse** beside the folder name to see every readable document as a card. Searchable PDFs show their first page. Other files show their opening lines. Type part of a name or pick a file type to narrow the shelf, hover for a quick look and click a card to read it beside the list. On the home screen, each saved folder has its own **Browse** button.

<img src="assets/document-browser.png" width="100%" alt="Five documents from a sample apartment folder shown as cards, with the first page of the lease PDF" />

### Ask a follow-up and read the fine print

Open **Try sample notes** → **Local chat** → **Download and start**. AnyRAG checks your PC and sets up the model for you. The first download is up to 2.54 GB. After that, you can ask questions offline. [Setup and storage details](#local-chat-on-windows)

Type “When do we have to cancel to get our deposit back?” and click **Ask**. Open **[1] venue.md**, then ask “What exactly will they refund?” The highlighted sentence stays beside the conversation.

Your own folders work the same way. Follow-ups keep the thread, so “And how soon do I get my deposit back after that?” stays about the lease. One answer can draw on several files and cite each of them. Ask about a spreadsheet and the model sees the heading and nearby rows, so a price stays with its item. If your files don’t cover the question, AnyRAG says so and shows the closest passages. [How answers are checked](#local-chat-on-windows)

<img src="assets/document-reader.png" width="100%" alt="A local follow-up answer about the deposit beside page 2 of a lease PDF with the cited clause highlighted" />

Open a search result the same way, even without AI. Flip through PDF pages, read the paragraphs around a Word match or check which spreadsheet cell supplied a number. [How previews work](#read-the-source)
