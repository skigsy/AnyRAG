![AnyRAG](docs/assets/anyrag-wordmark.svg)

# Self-hosted search with exact citations

AnyRAG gives you document search with citations you can reopen. Start with a local folder, then add private team access or Graph RAG on the same Rust foundation.

**[Get your first citation](#quickstart-rust-personal-search)** · **[Set up with your coding agent](#set-it-up-with-an-agent)**

## See what comes back

[![Question: Where is the workshop spare key? Retrieved passage: “The workshop spare key is in locker 14.” Source: workshop.md, revision bc0996a45115.](docs/assets/citation-proof.svg)](docs/setup.md#try-personal-search-in-the-linux-image)

> The workshop spare key is in locker 14.
>
> `workshop.md` · revision `bc0996a45115…`

[Reopen this citation in the Linux walkthrough](docs/setup.md#try-personal-search-in-the-linux-image)

[Verified Windows and Linux packages](https://github.com/skigsy/AnyRAG/releases/tag/v1.3.1) · [Signed access and restore rehearsal](docs/rehearsal.md)

## Choose a setup

### Quickstart: Rust personal search

Index a folder of Markdown and text files or an Obsidian vault. Search for a passage and reopen its source without running a model or database service.

[Search your own files](docs/setup.md#search-your-own-files) · [Windows ZIP](docs/setup.md#install-the-windows-zip) · [Linux image](docs/setup.md#try-personal-search-in-the-linux-image) · [Build from source](docs/setup.md#install-from-this-repository)

### Private team search

Give signed-in readers access by collection. They can discover their readable collections, find passages, and reopen a citation under the same identity. The shared setup uses HTTPS and an identity issuer.

[Set up a private collection](docs/setup.md#search-a-private-team-collection) · [List sources a reader can access](docs/setup.md#list-the-sources-a-reader-can-access)

### Reviewed Graph RAG

Which bracket does Pump-18 need? Confirm `Pump-18 → Relay-09 → Bracket-27` and reopen the evidence for both links. The declared-link walkthrough uses the shared Linux service and a signed reviewer without a model server.

[Trace a dependency across files](infra/private-vm.md#try-graph-rag-with-declared-links)

[![The signed AnyRAG console showing a confirmed three-hop lookup with a cited source for each link.](docs/assets/dashboard/shared-guided-lookup.png)](docs/assets/dashboard/shared-guided-lookup.png)

*A separate three-hop example in the shared operator console. Each link opens its source passage.* [Try Guided Lookup](infra/review/README.md#confirm-a-read-only-lookup)

## What you build on

AnyRAG gives you an index that tracks source revisions, search that returns exact passages, and a way to reopen the evidence. Sync retires citations from edited or deleted sources. Shared deployments check current access on citation reads and reconcile sources and grants before serving a restored index.

[![One evidence pipeline with optional document readers, semantic retrieval, reviewed relationships, signed access, and recovery.](docs/assets/anyrag-setup.svg)](docs/architecture.md)

Choose file readers, retrieval, and answer models as your workload needs them. Reuse the same source and citation contracts as you add components. [Explore the architecture and SDK](docs/architecture.md)

## When is RAG worth it?

Open the source file for a one-off question about a known document. Use an index when questions recur across changing files or readers need citations they can reopen. Add Graph RAG when a conclusion depends on relationships you can trace and check. [Choose a setup for your workload](docs/field-guide.md#decision-tree)

## Set it up with an agent

Give your coding agent this repo and a question you can verify.

```text
Set up AnyRAG for my Obsidian vault.
Keep processing local and show me
how to reopen one citation.
```

```text
Set up private Graph RAG for our
engineering docs. Restrict access by
collection and cite each dependency.
```

[Agent instructions](AGENTS.md) · [Example setup conversation](docs/agent-setup-example.md)

## Build and deploy

[Private Linux runbook](infra/private-vm.md) · [Deployment recipes](infra/README.md) · [Verification](docs/evidence.md) · [Release notes](https://github.com/skigsy/AnyRAG/releases/tag/v1.3.1) · [Security](SECURITY.md) · [MIT license](LICENSE)
