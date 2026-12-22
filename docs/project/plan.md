# AnyRAG delivery plan

## SDK compatibility checks

Build a separate Rust application against the candidate commit. A saved citation must match the indexed passage after a failed read, retire on a successful edit or deletion, and resolve again if identical content returns at the same path. Keep query JSON and CLI errors stable. Rebuild vectors with two local adapters on the same inputs and reject queries from the wrong embedding space. Reopen the index and verify that the saved citation survives the adapter change and retires after the runbook changes.

## Execution order and release criteria

Start from the requested workload and pick the smallest working configuration. Verify cited retrieval with synthetic inputs before adding model endpoints or shared access. For shared changes, verify that edits, deletion, revocation and restore preserve the documented citation and access rules.

Before publishing a release, verify the public file allowlist, full Git history, hosted checks, exact package digests, and build attestations. Confirm the release assets from their public download URLs.

## Company Graph RAG reference build

Use the [private Linux runbook](../../infra/private-vm.md) and [operator rehearsal](../rehearsal.md). Start with a folder-backed collection, use source evidence to check each hop, and set a publication policy based on the collection's risk.

## Post-build hardening

Run the documented smoke tests for the changed workload. Measure quality and latency before expanding defaults or making provider-specific claims. Keep the deployment guide and limitations aligned with the release evidence.

## First search

Keep the README example reproducible with the packaged Linux image. A reader should be able to find the note, reopen the exact passage, and choose a personal, shared, or graph setup. Keep the illustration legible without motion and the instructions usable without images.

## December 17, 2026

Update the affected dependencies and verify the locked versions against OSV. Check personal and shared workflows with synthetic inputs, including narrow screens and keyboard operation. Keep the first search approachable without hiding the commands, access rules, or limits. Verify that the illustrations and links work with motion disabled.

## First search acceptance

Before packaging, verify a double-click Windows start, a self-contained example, folder selection and a clear review of what was skipped. Check a real search, no matches, a reopened citation, cleanup and keyboard navigation. Use the same Rust commands as the manual route. Keep paths and passages local. Compile the Windows interface twice and verify the exact release ZIP again. Retain manual setup and Linux instructions.

## Desktop library acceptance

Test a PDF page, a Word paragraph and an Excel cell through the packaged app. Check opt-in storage, recent searches, restart, live edits, deletion, an unavailable folder and forgetting a library without removing originals. Keep temporary search as the default. Rehearse both package workflows and verify the exact signed archives before publishing together.

## Library search and local chat acceptance

Check two independent folders, filters before result limits, visible highlights, an unavailable folder and a retired citation. Verify optional local model discovery, a cited answer, a follow-up and failure without invented sources. Do not send paths, persist conversations or require a model for ordinary search. Recheck the published archives and exact release provenance.

## Desktop setup and reader acceptance

1. Detect memory, available disk and CPU capacity. Start a verified local chat runtime on demand, explain the download, allow cancellation and reuse the verified cache offline. Stop the owned process without touching external servers. Keep manual setup available.
2. Display the selected passage beside the conversation, retain highlights and revision identity while navigating pages or nearby text, and stack panels at narrow widths. Check real PDF output, shifted revisions, document locators and cross-folder answers.
3. Rehearse model startup, offline reuse, failure and cleanup with synthetic files. Test both hosted archives, then publish the two desktop features together.

## Document browsing and answer reliability acceptance

1. List indexed documents with their opening passage, with filters applied before paging and each folder's files kept together. Show cards with a PDF first page where Windows can draw it, a name filter, a quick look and the reader opened at the start. Accept one dropped folder and decline files or several folders.
2. Keep two earlier turns and the passages they cited for follow-ups. Combine passages from several files and cite each. Retry a citation-only reply once, quote the cited sentence if the retry still states nothing, and say when the files do not answer. Send no file names or paths.
3. Score a real local model on synthetic multi-format folders against the previous release. Verify both hosted archives before publishing the two features together.
