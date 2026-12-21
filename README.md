<div align="center">

<picture>
  <source media="(prefers-reduced-motion: no-preference)" srcset="./docs/assets/anyrag-motion.svg" />
  <img src="./docs/assets/anyrag-still.svg" width="100%" alt="AnyRAG" />
</picture>

# You saved it somewhere.

**What did we agree to? When does the warranty expire? Which version did the client approve?**

Search the folders you choose in one go. AnyRAG highlights the words you remember and opens the page, paragraph or spreadsheet cell where they turned up. Want to ask a follow-up? Connect a local model and check its answer against the same files.

**Start on your computer. Share with a team when you’re ready.**

<a href="#try-it-with-your-files"><img src="./docs/assets/start.svg" width="252" alt="Try it with your files" /></a>

[See an example](#see-what-comes-back) · [Use it with AI](#use-it-with-ai) · [For teams](#private-team-search) · [Under the hood](#what-you-build-on)

</div>

## See what comes back

**Can we still get our deposit back?** The venue and the caterer sent different deadlines. You remember reading both. You have no idea what you called either file.

Here’s what a search for `refund deposit` turned up in a folder of sample notes.

<img src="./docs/assets/first-search.svg" width="100%" alt="The venue will refund the deposit if we cancel by May 12. Source, venue.md." />

The deadline is **May 12**. May 20 was the caterer’s head count. Open the matching passage and you can see exactly which promise you’re relying on.

If somebody changes the agreement and you sync the folder, AnyRAG retires the old citation. You’ll know to look again before you make the call.

## Try it with your files

### On Windows

1. [Download AnyRAG for Windows x64](https://github.com/skigsy/AnyRAG/releases/download/v1.8.2/rust-rag-1.8.2-windows-x64.zip). Right-click the ZIP, choose **Extract All**, then double-click **AnyRAG.exe** inside the extracted folder.
2. Choose **Try sample notes** and click **Search**. Open **venue.md** to see which deadline applies.
3. Go **Home**, then drag a folder onto the window or click **Choose folder…**. It can include PDFs with selectable text, Word documents (.docx), Excel workbooks (.xlsx), text files and Markdown notes.
4. Click **Read this folder**. Search for a name or phrase you remember. Open a result to see where it came from, down to the page, paragraph or spreadsheet cell.

<img src="./docs/assets/first-search-windows.png" width="720" alt="AnyRAG first search window with a folder drop zone, a folder picker and sample notes" />

**Come back to the same files?** Check **Save to my library** before reading the folder. Next time it’ll be waiting on the home screen with your last five searches. AnyRAG checks for changes when you open a saved folder and keeps it updated while you work.

Leave the box unchecked for a one-time search. Both modes work offline. [See how to clear history or forget a folder](docs/setup.md#your-library).

[**Linux walkthrough**](docs/setup.md#try-personal-search-in-the-linux-image) · [**Command-line setup**](docs/setup.md#search-your-own-files) · [**Build from source**](docs/setup.md#install-from-this-repository) · [**All v1.8.2 downloads**](https://github.com/skigsy/AnyRAG/releases/tag/v1.8.2)

### Which folder was it in?

Choose **Search all saved folders** on the home screen. Try a name, then narrow the results to Word, Excel, PDF, Markdown or plain text. If a drive is unplugged, you’ll see how many folders were available. Choose **Refresh** when it’s back.

### See what’s in a folder

Choose **Browse** beside the folder name to see every readable document as a card. Searchable PDFs show their first page. Other files show their opening lines. Type part of a name or pick a file type to narrow the shelf, hover for a quick look and click a card to read it beside the list. On the home screen, each saved folder has its own **Browse** button.

<img src="./docs/assets/document-browser.png" width="100%" alt="Five documents from a sample apartment folder shown as cards, with the first page of the lease PDF" />

### Ask a follow-up and read the fine print

Open **Try sample notes** → **Local chat** → **Download and start**. AnyRAG checks your PC and sets up the model for you. The first download is up to 2.54 GB. After that, you can ask questions offline. [Setup and storage details](docs/setup.md#local-chat-on-windows)

Type “When do we have to cancel to get our deposit back?” and click **Ask**. Open **[1] venue.md**, then ask “What exactly will they refund?” The highlighted sentence stays beside the conversation.

Your own folders work the same way. Follow-ups keep the thread, so “And how soon do I get my deposit back after that?” stays about the lease. One answer can draw on several files and cite each of them. Ask about a spreadsheet and the model sees the heading and nearby rows, so a price stays with its item. If your files don’t cover the question, AnyRAG says so and shows the closest passages. [How answers are checked](docs/setup.md#local-chat-on-windows)

<img src="./docs/assets/document-reader.png" width="100%" alt="A local follow-up answer about the deposit beside page 2 of a lease PDF with the cited clause highlighted" />

Open a search result the same way, even without AI. Flip through PDF pages, read the paragraphs around a Word match or check which spreadsheet cell supplied a number. [How previews work](docs/setup.md#read-the-source)


### Set it up with an agent

Give a coding assistant that can install software on your computer this prompt.

> Help me set up https://github.com/skigsy/AnyRAG for one folder. Ask me which folder to use and what I want to find. Start with local search. Show me which files were skipped, find a matching passage, and reopen the source so I can check it. Ask before sending any of my files or search results to an outside service.

If the files need to stay on your machine, use a local assistant or follow the manual steps. A hosted assistant can receive anything you ask it to read, including terminal output.

<details>
<summary><strong>Which files can I search?</strong></summary>

The Windows app reads selectable PDF text, the main body of .docx documents and literal cell values in .xlsx files. It skips formulas. For older Word or Excel files, save a copy in the newer format first. Image-only scans need [separate OCR setup](infra/ocr/README.md). [Reader limits and command-line options](docs/setup.md#add-formats-to-a-personal-index)

For a spreadsheet, you can [look up a value by its row and column](docs/setup.md#find-a-value-by-its-row-and-column-labels). In Obsidian, you can [follow links between notes](docs/setup.md#follow-links-in-an-obsidian-vault).

</details>

### Quickstart: Rust personal search

<details>
<summary><strong>Show the terminal commands</strong></summary>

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
  'refund deposit' \
  --json
```

Check the returned passage. To reopen the exact version, copy its `chunk_id` and `revision` into the [citation command](docs/setup.md#search-your-own-files). [PowerShell steps](docs/setup.md#review-sources-and-explain-results) · [Try a prepared example](docs/setup.md#try-personal-search-in-the-linux-image)

</details>

## Use it with AI

Ask your assistant to **show the sentence it used**. If it can find the refund terms but nothing about rescheduling, you want to know that before it drafts an email promising both.

Connect a [compatible assistant](docs/setup.md#search-a-personal-index-from-an-mcp-client) to your index for read-only search and citations. You can also [search by meaning](docs/setup.md#local-semantic-search) when the words you remember differ from the words in the file. Both are optional.

## What made it into search?

Did all 24 files make it into search? Did any fail to open? The [personal dashboard](crates/rust-rag/README.md#local-index-dashboard) shows what’s indexed and what needs attention. It’s a read-only view. Your files stay where you put them.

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

## What you build on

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
