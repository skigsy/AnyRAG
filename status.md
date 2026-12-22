# AnyRAG status

## Rust SDK · source after v1.8.2

The local Rust library can reopen a [saved passage](docs/architecture.md#using-the-rust-sdk-as-an-application-foundation) by chunk ID and revision. Run `python scripts/check_sdk.py` from a Git checkout to test a saved runbook citation across an adapter change, a source edit, deletion and restoration. The v1.8.2 tag uses the CLI for citation checks.

## Document browsing and dependable answers · December 21, 2026

The [Windows app](docs/setup.md#install-the-windows-zip) reads searchable PDFs, DOCX and XLSX alongside text and Markdown. Drag a folder onto the window or choose one. Searches are temporary by default. Saved folders keep their own index and five recent searches locally. Open a saved folder to check for edits and monitor changes. [Search all saved folders](docs/setup.md#search-across-folders) combines matches with file type filters and highlights. [Browse](docs/setup.md#browse-documents) shows each indexed document as a card with a PDF first page or opening text, a name filter and an instant preview. [Local chat](docs/setup.md#local-chat-on-windows) offers a verified model download or a connection to an existing server. Follow-ups keep earlier answers and their sources in view. Answers can combine several files, and incomplete or unsupported replies are retried, quoted or declined. [Source previews](docs/setup.md#read-the-source) show the selected passage beside search results and chat. The command line and shared service keep their own indexes.

v1.8.2 improves local answers from spreadsheets and across files. A spreadsheet match now reaches the model with its heading and nearby rows. If an answer states a figure without naming its source, the app finds the passage, cites it and says so. The [published evaluation](docs/evidence.md#answers-from-a-real-model) grows from 16 to 52 questions. The window gets a dark title bar, themed right-click menus and notices, the current Windows folder picker and its own icon.

v1.8.1 restyles the Windows app. Text boxes, drop-down lists, checkboxes, expanders, scrollbars and tooltips now match the app's dark theme instead of the default Windows controls, and buttons use line icons instead of text arrows.

PDFs that place each line with a text move now keep their line breaks, so the last word of a line no longer joins the next. A saved folder picks this up when a PDF changes, or after you forget the folder and read it again.

## Published packages

| Release | What it provides |
| --- | --- |
| [v1.8.2](https://github.com/skigsy/AnyRAG/releases/tag/v1.8.2) | Local answers that read spreadsheet rows with their headings and add a missing citation when a figure matches your files. A 52-question evaluation. Themed title bar, menus, notices and icon. |
| [v1.8.1](https://github.com/skigsy/AnyRAG/releases/tag/v1.8.1) | Themed text boxes, drop-down lists, checkboxes, scrollbars and tooltips in the Windows app, with line icons on buttons. |
| [v1.8.0](https://github.com/skigsy/AnyRAG/releases/tag/v1.8.0) | Windows document browsing with drag-and-drop, PDF thumbnails and instant previews. Follow-up chat that combines files, repairs incomplete replies and says when files don't answer. Correct PDF line breaks. |
| [v1.7.1](https://github.com/skigsy/AnyRAG/releases/tag/v1.7.1) | Windows hardware detection, optional model download, local startup and a side-by-side reader with PDF page navigation. |
| [v1.7.0](https://github.com/skigsy/AnyRAG/tree/v1.7.0) | Source candidate only. Use v1.7.1 for the Windows PDF shutdown fix. |
| [v1.6.0](https://github.com/skigsy/AnyRAG/releases/tag/v1.6.0) | Combined library search, highlighted matches, file type filters and optional local chat with citations on Windows. |
| [v1.5.0](https://github.com/skigsy/AnyRAG/releases/tag/v1.5.0) | Windows document readers, optional saved folders, automatic updates and recent searches. |
| [v1.3.2](https://github.com/skigsy/AnyRAG/releases/tag/v1.3.2) | Windows first search, refreshed dashboards, and updated spreadsheet and JSON dependencies. |
| [v1.3.1](https://github.com/skigsy/AnyRAG/releases/tag/v1.3.1) | Corrected packaged setup, browser graph decisions and exact citation reopening, and shared MCP collection discovery. |
| [v1.3.0](https://github.com/skigsy/AnyRAG/releases/tag/v1.3.0) | Signed source inventory, Obsidian links, native Word and Excel table citations, and a Git mirror source recipe. |
| [v1.2.0](https://github.com/skigsy/AnyRAG/releases/tag/v1.2.0) | Guided confirmation, cited name bindings, and read-only shared MCP in the Linux image. Three setup walkthroughs lead to a first openable citation. |
| [v1.1.3](https://github.com/skigsy/AnyRAG/releases/tag/v1.1.3) | Optional signed, scoped relationship lookups and explicit answer states. Shared search keeps committed citations available during folder sync. |
| [v1.1.2](https://github.com/skigsy/AnyRAG/tree/v1.1.2) | Source-only candidate tag. Use v1.1.3 for packages. |
| [v1.1.1](https://github.com/skigsy/AnyRAG/tree/v1.1.1) | Source-only candidate tag. Use v1.1.3 for packages. |
| [v1.1.0](https://github.com/skigsy/AnyRAG/tree/v1.1.0) | Source-only candidate tag. Use v1.1.3 for packages. |
| [v1.0.0](https://github.com/skigsy/AnyRAG/releases/tag/v1.0.0) | Windows x64 personal search and dashboard. Portable Linux amd64 shared search, Graph RAG, and PDF and Word readers. |

The Linux image includes Excel support. Build from source for in-process embeddings, AWS adapters, or the Git mirror recipe. The Linux folder-sync timer is a separate setup option. Run `rust-rag capabilities --json` to see the features in your executable.

- [Install and verify the packages](docs/setup.md)
- [Run the personal and shared operator rehearsals](docs/rehearsal.md)
- [Review the evidence and scope](docs/evidence.md)
- [Choose a setup](docs/field-guide.md#decision-tree)

The optional OCR worker is experimental for scanned tables. Reranking is opt-in. The AWS recipes have synthetic and offline checks. Live provider deployments require qualification in the target environment.
