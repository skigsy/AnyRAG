use anyhow::{Context, Result};
use rust_rag::{Index, PassageRef, RetrievalMode};
use std::fs;

fn main() -> Result<()> {
    let scratch = tempfile::tempdir()?;
    let notes = scratch.path().join("notes");
    let state = scratch.path().join("index");
    let file = notes.join("cutover.md");
    let original = "Pause cutover if replication lag exceeds 30 seconds.";
    let updated = "Pause cutover if replication lag exceeds 5 seconds.";
    fs::create_dir(&notes)?;
    fs::write(&file, original)?;
    let mut index = Index::open(&state, true)?;
    index.ingest_folder(&notes, true)?;
    let result = index.query("replication lag", 1, false, RetrievalMode::Lexical, None)?;
    let saved = PassageRef::try_from(&result["evidence"][0])?;
    drop(index);

    let mut index = Index::open(&state, false)?;
    let hit = index
        .open_passage(&saved)?
        .context("Missing saved passage")?;
    assert_eq!(hit["text"], original);
    println!("{original}  {}", saved.revision);

    assert!(
        index
            .ingest_folder(&scratch.path().join("missing"), true)
            .is_err()
    );
    assert_eq!(index.open_passage(&saved)?, Some(hit.clone()));

    // A failed read leaves this source's last good revision in the index.
    fs::write(&file, [0xff])?;
    let report = index.ingest_folder(&notes, true)?;
    assert_eq!(report["failures"][0]["retained_previous"], true);
    assert_eq!(index.open_passage(&saved)?, Some(hit.clone()));

    fs::write(&file, updated)?;
    assert_eq!(index.ingest_folder(&notes, true)?["updated_sources"], 1);
    assert!(index.open_passage(&saved)?.is_none());
    println!("Saved citation unavailable after sync.");

    let result = index.query("replication lag", 1, false, RetrievalMode::Lexical, None)?;
    let current = PassageRef::try_from(&result["evidence"][0])?;
    assert_ne!(current.revision, saved.revision);
    let fresh = index.open_passage(&current)?.context("Missing update")?;
    assert_eq!(fresh["text"], updated);
    println!("{updated}  {}", current.revision);
    let mismatched = PassageRef {
        revision: saved.revision.clone(),
        ..current.clone()
    };
    assert!(index.open_passage(&mismatched)?.is_none());

    fs::remove_file(&file)?;
    assert_eq!(index.ingest_folder(&notes, true)?["removed_sources"], 1);
    assert!(index.open_passage(&current)?.is_none());
    fs::write(&file, original)?;
    index.ingest_folder(&notes, true)?;
    assert_eq!(index.open_passage(&saved)?, Some(hit));
    assert!(index.open_passage(&current)?.is_none());

    // A reference alone supplies no data to another index.
    let mut separate = Index::open(&scratch.path().join("other"), true)?;
    assert!(separate.open_passage(&saved)?.is_none());
    Ok(())
}
