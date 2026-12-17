<picture>
  <source media="(prefers-reduced-motion: no-preference)" srcset="./docs/assets/anyrag-motion.svg" />
  <img src="./docs/assets/anyrag-still.svg" width="100%" alt="AnyRAG — a highlighted passage connects to its citation" />
</picture>

# Self-hosted search with exact citations

**Find the line that settles the question.** AnyRAG searches your documents and gives you a citation you can reopen at the exact revision you searched. Start with a folder of notes on your laptop. The same Rust engine can serve a private team or trace a chain of dependencies across files.

[**Windows ZIP**](docs/setup.md#install-the-windows-zip) · [**Linux image**](docs/setup.md#try-personal-search-in-the-linux-image) · [**Build from source**](docs/setup.md#install-from-this-repository) · [**Set up with an agent**](#set-it-up-with-an-agent)

## See what comes back

A search for `workshop spare key` turns up this line in the [sample folder](docs/setup.md#try-personal-search-in-the-linux-image).

> The workshop spare key is in **locker 14**.
>
> `workshop.md` · revision `bc0996a45115…` · characters `0–39`

Use the result’s `chunk_id` and `revision` to reopen the passage. If the note changes or disappears, the next successful sync retires the old citation. You can tell when it’s time to check again.

[Run the example offline](docs/setup.md#try-personal-search-in-the-linux-image) · [See the citation](docs/assets/citation-proof.svg) · [Get the verified packages](https://github.com/skigsy/AnyRAG/releases/tag/v1.3.1)

## Choose a setup

### Quickstart: Rust personal search

**“Where did I write that down?”** Index Markdown, text files, or an Obsidian vault. Keyword search runs locally without a model or a database server.

With `rust-rag` installed, set `state` to a new private index directory and `files` to the folder you want to search. In a POSIX shell, run the following with your own search terms.

```sh
rag() {
  rust-rag --state-dir \
    "$state" "$@"
}
rag init
rag ingest "$files" \
  --review --json
rag query \
  'workshop spare key' \
  --json
```

[Search your own files](docs/setup.md#search-your-own-files) · [PowerShell walkthrough](docs/setup.md#review-sources-and-explain-results) · [Obsidian guide](docs/field-guide.md#personal-obsidian-recipe)

### Private team search

**“Can I share this citation with the whole team?”** Give signed-in readers access by collection. When someone opens a citation, the service checks their current access, even if a colleague found the passage earlier. Shared deployments use HTTPS and an identity issuer.

[Set up a private collection](docs/setup.md#search-a-private-team-collection) · [List readable sources](docs/setup.md#list-the-sources-a-reader-can-access) · [Rehearse access and restore](docs/rehearsal.md)

### Reviewed Graph RAG

**“Which bracket does Pump-18 need?”** One file connects the pump to a relay. Another specifies the relay’s bracket. Follow `Pump-18 → Relay-09 → Bracket-27` and reopen the passage supporting each link.

[Trace the two links on Linux](infra/private-vm.md#try-graph-rag-with-declared-links) with a signed reviewer and declared relationships. This example runs without a model server.

[![The signed AnyRAG console showing a confirmed three-hop lookup with a cited source for each link.](docs/assets/dashboard/shared-guided-lookup.png)](docs/assets/dashboard/shared-guided-lookup.png)

*The operator console shows a separate three-hop example. Open any link to read its source.* [Try Guided Lookup](infra/review/README.md#confirm-a-read-only-lookup)

## What you build on

The index tracks source revisions. Search returns passages. A citation leads back to the text a reader can inspect. On restore, shared deployments reconcile sources and access grants before serving the index again.

[![One evidence pipeline with optional document readers, semantic retrieval, reviewed relationships, signed access, and recovery.](docs/assets/anyrag-setup.svg)](docs/architecture.md)

Add file readers, semantic search, or answer generation independently. [Explore the architecture and SDK](docs/architecture.md)

## When is RAG worth it?

If you know which file holds the answer, open it. An index pays off when the same questions come up across changing documents. Graph RAG helps when a conclusion depends on several relationships and you need to check each one. [Choose a setup for your workload](docs/field-guide.md#decision-tree)

## Set it up with an agent

Give your coding agent this repository and a question you can verify.

> Set up AnyRAG for my Obsidian vault. Keep processing local and reopen one citation.

For a shared collection, spell out who can read the documents.

> Set up private Graph RAG for our engineering docs. Restrict access by collection and cite each dependency.

[Agent instructions](AGENTS.md) · [Example setup conversation](docs/agent-setup-example.md)

## Build and deploy

[Private Linux runbook](infra/private-vm.md) · [Deployment recipes](infra/README.md) · [Verification](docs/evidence.md) · [Release notes](https://github.com/skigsy/AnyRAG/releases/tag/v1.3.1) · [Security](SECURITY.md) · [MIT license](LICENSE)
