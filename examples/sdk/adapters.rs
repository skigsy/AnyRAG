use anyhow::{Result, ensure};
use rust_rag::{Embedder, Index, PassageRef, RetrievalMode};
use std::fs;

// Tiny local fixtures. Change both the vector space and its fingerprint.
enum Local {
    Two,
    Three,
}

impl Embedder for Local {
    fn fingerprint(&self) -> &str {
        match self {
            Self::Two => "fixture-key-2",
            Self::Three => "fixture-key-3",
        }
    }

    fn dimensions(&self) -> usize {
        match self {
            Self::Two => 2,
            Self::Three => 3,
        }
    }

    fn embed(&self, text: &str, _query: bool) -> Result<Vec<f32>> {
        let mut values = vec![0.0; self.dimensions()];
        let slot = if text.contains("key") {
            self.dimensions() - 1
        } else {
            0
        };
        values[slot] = 1.0;
        Ok(values)
    }

    fn input_notice(&self) -> &'static str {
        "This example runs locally."
    }
}

fn search(index: &mut Index, adapter: &dyn Embedder) -> Result<PassageRef> {
    let question = "spare key";
    let vector = adapter.embed(question, true)?;
    let result = index.query(
        question,
        1,
        false,
        RetrievalMode::Vector,
        Some((adapter.fingerprint(), &vector)),
    )?;
    ensure!(
        result["vector_coverage"]["pending_chunks"] == 0,
        "Incomplete vector index: {result}"
    );
    let hit = &result["evidence"][0];
    assert_eq!(hit["text"], "The spare key is in locker 14.");
    PassageRef::try_from(hit)
}

fn main() -> Result<()> {
    let scratch = tempfile::tempdir()?;
    let notes = scratch.path().join("notes");
    fs::create_dir(&notes)?;
    fs::write(notes.join("workshop.md"), "The spare key is in locker 14.")?;
    fs::write(notes.join("garden.md"), "Water the garden every morning.")?;
    let mut index = Index::open(&scratch.path().join("index"), true)?;
    index.enable_advanced()?;
    assert_eq!(index.ingest_folder(&notes, true)?["updated_sources"], 2);
    index.embed_with(&Local::Two, 10)?;
    let saved = search(&mut index, &Local::Two)?;

    // Changing the adapter rebuilds vectors without re-ingesting the files.
    index.embed_with(&Local::Three, 10)?;
    assert_eq!(search(&mut index, &Local::Three)?, saved);
    let previous = Local::Two.embed("key", true)?;
    assert!(
        index
            .query(
                "key",
                1,
                false,
                RetrievalMode::Vector,
                Some((Local::Two.fingerprint(), &previous))
            )
            .is_err()
    );
    println!("Both adapters retrieved the same passage. The old vector space was rejected.");
    Ok(())
}
