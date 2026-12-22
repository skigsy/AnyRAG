use anyhow::Result;
use rust_rag::{Embedder, Index, PassageRef, RetrievalMode};
// Rotate the same two signals between axes to simulate incompatible spaces.
// Deterministic inputs isolate index behavior from model quality and latency.
struct Adapter(&'static str, bool);
impl Embedder for Adapter {
    fn fingerprint(&self) -> &str {
        self.0
    }
    fn dimensions(&self) -> usize {
        384
    }
    fn input_notice(&self) -> &'static str {
        "Deterministic local test adapter."
    }
    fn embed(&self, text: &str, _query: bool) -> Result<Vec<f32>> {
        let mut v = vec![0.0; 384];
        let axis = (text.contains("replication") ^ self.1) as usize;
        v[axis] = 1.0;
        Ok(v)
    }
}

fn main() -> Result<()> {
    let tmp = tempfile::tempdir()?;
    let docs = tmp.path().join("docs");
    std::fs::create_dir(&docs)?;
    let src = docs.join("cutover.md");
    let text = "Pause cutover if replication lag exceeds 30 seconds.";
    std::fs::write(&src, text)?;
    std::fs::write(
        docs.join("api.md"),
        "A timeout should trigger a receipt lookup before any retry.",
    )?;
    let path = tmp.path().join("index");
    let mut ix = Index::open(&path, true)?;
    ix.enable_advanced()?;
    assert_eq!(ix.ingest_folder(&docs, true)?["updated_sources"], 2);
    let a = Adapter("adapter-a", false);
    let b = Adapter("adapter-b", true);
    ix.embed_with(&a, 10)?;
    let key = "replication";
    let va = a.embed(key, true)?;
    let result = ix.query(
        key,
        1,
        false,
        RetrievalMode::Vector,
        Some((a.fingerprint(), &va)),
    )?;
    assert_eq!(result["vector_coverage"]["pending_chunks"], 0);
    let saved = PassageRef::try_from(&result["evidence"][0])?;
    assert_eq!(ix.open_passage(&saved)?.unwrap()["text"], text);
    println!("Saved a reference from index A. Rebuilding with B at the same width.");
    ix.embed_with(&b, 10)?;
    drop(ix);
    let mut ix = Index::open(&path, false)?;
    assert_eq!(ix.open_passage(&saved)?.unwrap()["text"], text);
    assert!(
        ix.query(
            key,
            1,
            false,
            RetrievalMode::Vector,
            Some((a.fingerprint(), &va))
        )
        .is_err()
    );
    let vb = b.embed(key, true)?;
    let next = ix.query(
        key,
        1,
        false,
        RetrievalMode::Vector,
        Some((b.fingerprint(), &vb)),
    )?;
    assert_eq!(next["vector_coverage"]["pending_chunks"], 0);
    assert_eq!(PassageRef::try_from(&next["evidence"][0])?, saved);
    println!("Same passage after reopen. Query from A refused by B.");
    std::fs::write(&src, "Pause cutover if replication lag exceeds 5 seconds.")?;
    ix.ingest_folder(&docs, true)?;
    assert!(ix.open_passage(&saved)?.is_none());
    println!("Source changed and synced. Original reference retired.");
    Ok(())
}
