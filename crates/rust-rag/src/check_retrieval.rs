use crate::{files, store};
use anyhow::{Context, Result, ensure};
use rusqlite::Connection;
use serde_json::{Value, json};
use std::path::Path;

const MAX_FILE_BYTES: usize = 1024 * 1024;
const MAX_LINE_BYTES: usize = 16 * 1024;
const MAX_CASES: usize = 100;
const MAX_TARGETS: usize = 16;

fn field<'a>(item: &'a Value, key: &str) -> Result<&'a str> {
    item[key]
        .as_str()
        .filter(|text| !text.trim().is_empty())
        .with_context(|| format!("Provide a nonempty {key} string."))
}

fn target(citation: &Value) -> Result<(&Path, &str)> {
    ensure!(
        citation.as_object().is_some_and(|fields| fields.len() == 2),
        "Provide path and quote for each target."
    );
    let path = field(citation, "path")?;
    ensure!(
        !path.contains(['\\', ':'])
            && !path.chars().any(char::is_control)
            && path
                .split('/')
                .all(|part| !part.is_empty() && part != "." && part != ".."),
        "Use an exact source-relative path with '/' separators."
    );
    Ok((Path::new(path), field(citation, "quote")?))
}

type Target<'a> = (&'a Path, &'a str);

fn case_input(case: &Value) -> Result<(&str, Vec<Target<'_>>)> {
    ensure!(
        case.as_object().is_some_and(|fields| fields.len() == 2),
        "Provide question and expected fields."
    );
    let question = field(case, "question")?;
    let expected = case["expected"]
        .as_array()
        .filter(|entries| entries.len() <= MAX_TARGETS)
        .with_context(|| format!("Provide an array of up to {MAX_TARGETS} expected targets."))?;
    Ok((
        question,
        expected.iter().map(target).collect::<Result<_>>()?,
    ))
}

fn matched_ranks(
    db: &mut Connection,
    root: &Path,
    targets: &[Target<'_>],
    evidence: &[Value],
    require_visible_quote: bool,
) -> Result<Vec<Option<usize>>> {
    let mut ranks = vec![None; targets.len()];

    for (index, hit) in evidence.iter().enumerate() {
        let path = Path::new(field(hit, "path")?);
        let Ok(relative) = path.strip_prefix(root) else {
            continue;
        };
        if !targets
            .iter()
            .zip(&ranks)
            .any(|((path, _), rank)| *path == relative && rank.is_none())
        {
            continue;
        }
        let reopened = store::open_citation(db, field(hit, "chunk_id")?, field(hit, "revision")?)?;
        let passage = &reopened["evidence"];
        let text = field(passage, "text")?;
        if passage["path"] != hit["path"] {
            continue;
        }
        for ((path, quote), rank) in targets.iter().zip(&mut ranks) {
            if *path == relative
                && rank.is_none()
                && text.contains(quote)
                && (!require_visible_quote || field(hit, "text")?.contains(quote))
            {
                *rank = Some(index + 1);
            }
        }
    }
    Ok(ranks)
}

fn check_case(
    db: &mut Connection,
    root: &Path,
    case: &Value,
    limit: usize,
    graph: bool,
) -> Result<(Vec<Option<usize>>, usize, Value)> {
    let (question, targets) = case_input(case)?;
    let result = store::query(db, question, limit, graph, store::Mode::Lexical, None)?;
    let evidence = result["evidence"]
        .as_array()
        .context("Query returned no evidence list.")?;
    let coverage = &result["graph_coverage"];
    let graph_coverage = if graph {
        json!({
            "partial": coverage["partial"],
            "unavailable": coverage["unavailable"]
        })
    } else {
        Value::Null
    };
    Ok((
        matched_ranks(db, root, &targets, evidence, false)?,
        evidence.len(),
        graph_coverage,
    ))
}

fn visit_cases<T>(
    db: &mut Connection,
    input: &Path,
    mut visit: impl FnMut(&mut Connection, &Path, usize, &Value) -> Result<T>,
) -> Result<Vec<T>> {
    let index = store::status(db)?;
    let root = index["root"]
        .as_str()
        .context("Ingest a source folder first.")?;
    let root = Path::new(root);
    ensure!(root.is_absolute(), "The indexed source root is invalid.");
    let mut remaining = MAX_FILE_BYTES;
    let bytes = files::read(input, &mut remaining)
        .context("Read a regular local JSONL case file of at most 1 MiB.")?;
    let input = std::str::from_utf8(&bytes).context("Use UTF-8 in the JSONL case file.")?;
    let mut cases = Vec::new();
    for (index, text) in input.lines().enumerate() {
        let line = index + 1;
        ensure!(
            text.len() <= MAX_LINE_BYTES,
            "Line {line} exceeds the 16 KiB limit."
        );
        if text.trim().is_empty() {
            continue;
        }
        ensure!(cases.len() < MAX_CASES, "Use at most {MAX_CASES} cases.");
        let case: Value =
            serde_json::from_str(text).with_context(|| format!("Invalid JSON on line {line}."))?;
        cases.push(
            visit(db, root, line, &case)
                .map_err(|error| anyhow::anyhow!("Line {line}: {error}"))?,
        );
    }
    ensure!(!cases.is_empty(), "Provide at least one retrieval case.");
    Ok(cases)
}

pub(crate) fn run(db: &mut Connection, input: &Path, limit: usize, graph: bool) -> Result<Value> {
    let mut passed = 0;
    let mut targets_matched = 0;
    let mut targets_total = 0;
    let cases = visit_cases(db, input, |db, root, line, case| {
        let (ranks, retrieved, graph_coverage) = check_case(db, root, case, limit, graph)?;
        let matched = ranks.iter().flatten().count();
        let complete = if ranks.is_empty() {
            retrieved == 0
        } else {
            matched == ranks.len()
        };
        passed += usize::from(complete);
        targets_matched += matched;
        targets_total += ranks.len();
        Ok(json!({
            "line": line, "retrieved": retrieved, "passed": complete,
            "matched_ranks": ranks, "graph_coverage": graph_coverage
        }))
    })?;
    Ok(json!({
        "schema_version": 1,
        "status": if passed == cases.len() { "passed" } else { "misses" },
        "mode": "lexical", "graph": graph, "limit": limit, "answer_generated": false,
        "cases_passed": passed, "cases_total": cases.len(),
        "targets_matched": targets_matched, "targets_total": targets_total, "cases": cases
    }))
}

#[cfg(feature = "inference")]
mod paired {
    use super::*;
    use crate::{Embedder, inference, vector};
    use serde::Serialize;
    use std::{collections::BTreeMap, time::Instant};

    pub(crate) const MAX_EVIDENCE_BYTES: usize = 48 * 1024;

    pub(crate) struct Options {
        pub limit: usize,
        pub candidate_depth: usize,
        pub evidence_bytes: usize,
        pub protect_graph_paths: bool,
    }

    #[derive(Serialize)]
    struct ArmResult {
        candidate_count: usize,
        returned: usize,
        returned_bytes: usize,
        candidate_ranks: Vec<Option<usize>>,
        matched_ranks: Vec<Option<usize>>,
        passed: bool,
        retrieval_us: u64,
        rerank_us: u64,
        vector_coverage: Option<Value>,
        graph_coverage: Option<Value>,
        #[serde(skip_serializing_if = "Option::is_none")]
        pre_rerank_candidate_ranks: Option<Vec<Option<usize>>>,
        #[serde(skip_serializing_if = "Option::is_none")]
        reranking: Option<Value>,
    }

    #[derive(Serialize)]
    struct CaseResult {
        line: usize,
        embedding_us: u64,
        expected: usize,
        arms: BTreeMap<&'static str, ArmResult>,
    }

    fn timed<T>(operation: impl FnOnce() -> Result<T>) -> Result<(T, u64)> {
        let start = Instant::now();
        let output = operation()?;
        Ok((
            output,
            start.elapsed().as_micros().try_into().unwrap_or(u64::MAX),
        ))
    }

    fn select<'a>(evidence: &'a [Value], options: &Options) -> Result<(&'a [Value], usize)> {
        let mut count = 0;
        let mut bytes = 0;
        for hit in evidence.iter().take(options.limit) {
            let size = field(hit, "text")?.len();
            if size > options.evidence_bytes - bytes {
                break;
            }
            bytes += size;
            count += 1;
        }
        // Native-table evidence is one value, column header, and row label.
        // If any member is outside the budget, keep the prefix before the proof.
        let is_table_support = |hit: &Value| hit.get("table_support").is_some();
        if let Some(first) = evidence[..count].iter().position(is_table_support)
            && evidence[count..].iter().any(is_table_support)
        {
            count = first;
            bytes = 0;
            for hit in &evidence[..count] {
                bytes += field(hit, "text")?.len();
            }
        }
        Ok((&evidence[..count], bytes))
    }

    #[test]
    fn table_proof_fits_as_a_whole_or_stays_out_of_the_visible_prefix() -> Result<()> {
        let evidence = ["value", "column_header", "row_label"]
            .map(|role| json!({"text":"cell", "table_support":{"role":role}}));
        let mut options = Options {
            limit: 2,
            candidate_depth: 20,
            evidence_bytes: 12,
            protect_graph_paths: false,
        };
        assert_eq!(select(&evidence, &options)?, (&evidence[..0], 0));
        options.limit = 3;
        assert_eq!(select(&evidence, &options)?, (&evidence[..], 12));
        options.evidence_bytes = 11;
        assert_eq!(select(&evidence, &options)?, (&evidence[..0], 0));
        Ok(())
    }

    fn evidence(result: &Value) -> Result<&[Value]> {
        result["evidence"]
            .as_array()
            .map(Vec::as_slice)
            .context("Query returned no evidence list.")
    }

    struct Scorer<'a> {
        root: &'a Path,
        targets: &'a [Target<'a>],
        options: &'a Options,
    }

    impl Scorer<'_> {
        fn score(
            &self,
            db: &mut Connection,
            result: &Value,
            retrieval_us: u64,
        ) -> Result<ArmResult> {
            let ranked = evidence(result)?;
            let (selected, bytes) = select(ranked, self.options)?;
            let candidate_ranks = matched_ranks(db, self.root, self.targets, ranked, true)?;
            let matched_ranks = candidate_ranks
                .iter()
                .map(|rank| rank.filter(|rank| *rank <= selected.len()))
                .collect::<Vec<_>>();
            let passed = if self.targets.is_empty() {
                ranked.is_empty()
            } else {
                matched_ranks.iter().all(Option::is_some)
            };
            let vectors = &result["vector_coverage"];
            let graph = &result["graph_coverage"];
            Ok(ArmResult {
                candidate_count: ranked.len(),
                returned: selected.len(),
                returned_bytes: bytes,
                candidate_ranks,
                matched_ranks,
                passed,
                retrieval_us,
                rerank_us: 0,
                vector_coverage: vectors.is_object().then(|| {
                    json!({
                        "indexed_chunks": vectors["indexed_chunks"],
                        "pending_chunks": vectors["pending_chunks"],
                        "partial": vectors["partial"],
                    })
                }),
                graph_coverage: graph.is_object().then(|| {
                    json!({
                        "partial": graph["partial"], "unavailable": graph["unavailable"],
                        "seed_status": graph["seed_status"],
                    })
                }),
                pre_rerank_candidate_ranks: None,
                reranking: None,
            })
        }
    }

    fn compare_case(
        db: &mut Connection,
        root: &Path,
        line: usize,
        case: &Value,
        options: &Options,
        embedder: &dyn Embedder,
        rerank: &mut impl FnMut(&str, &mut Value),
    ) -> Result<CaseResult> {
        let (question, targets) = case_input(case)?;
        store::validate_query(question, options.limit)?;
        let scorer = Scorer {
            root,
            targets: &targets,
            options,
        };
        let mut arms = BTreeMap::new();
        let (lexical, lexical_us) = timed(|| {
            store::query(
                db,
                question,
                options.limit,
                false,
                store::Mode::Lexical,
                None,
            )
        })
        .context("Lexical retrieval failed.")?;
        arms.insert("lexical", scorer.score(db, &lexical, lexical_us)?);

        let (values, embedding_us) =
            timed(|| embedder.embed(question, true)).context("Query embedding failed.")?;
        let vector = || {
            Some(store::VectorQuery {
                fingerprint: embedder.fingerprint(),
                values: &values,
            })
        };
        let (hybrid, hybrid_us) = timed(|| {
            store::query(
                db,
                question,
                options.limit,
                false,
                store::Mode::Hybrid,
                vector(),
            )
        })
        .context("Hybrid retrieval failed.")?;
        arms.insert("hybrid", scorer.score(db, &hybrid, hybrid_us)?);

        let baseline_has_table = crate::has_native_table(&hybrid);
        let (mut pool, pool_us, baseline) = if options.candidate_depth == options.limit {
            (hybrid, hybrid_us, "hybrid")
        } else {
            let (pool, pool_us) = timed(|| {
                store::query(
                    db,
                    question,
                    options.candidate_depth,
                    false,
                    store::Mode::Hybrid,
                    vector(),
                )
            })
            .context("Overfetch retrieval failed.")?;
            arms.insert("hybrid_overfetch", scorer.score(db, &pool, pool_us)?);
            (pool, pool_us, "hybrid_overfetch")
        };
        let (_, rerank_us) = timed(|| {
            crate::rerank_pool(baseline_has_table, &mut pool, |pool| rerank(question, pool));
            Ok(())
        })?;
        let mut reranked = scorer.score(db, &pool, pool_us)?;
        reranked.pre_rerank_candidate_ranks = Some(arms[baseline].candidate_ranks.clone());
        reranked.rerank_us = rerank_us;
        reranked.reranking = pool.get("reranking").cloned();
        arms.insert("hybrid_rerank", reranked);

        let (graph, graph_us) = timed(|| {
            store::query(
                db,
                question,
                options.limit,
                true,
                store::Mode::Hybrid,
                vector(),
            )
        })
        .context("Graph retrieval failed.")?;
        arms.insert("hybrid_graph", scorer.score(db, &graph, graph_us)?);
        if options.protect_graph_paths {
            let (protected, protected_us) = timed(|| {
                store::query_protected_graph(
                    db,
                    question,
                    options.limit,
                    store::Mode::Hybrid,
                    vector(),
                )
            })
            .context("Protected graph retrieval failed.")?;
            arms.insert(
                "hybrid_graph_protected",
                scorer.score(db, &protected, protected_us)?,
            );
        }
        Ok(CaseResult {
            line,
            embedding_us,
            expected: targets.len(),
            arms,
        })
    }

    fn arm_summary(cases: &[CaseResult], name: &str) -> Value {
        let mut latencies = Vec::with_capacity(cases.len());
        let mut reranking = BTreeMap::new();
        let mut cases_passed = 0;
        let mut targets_matched = 0;
        let mut multi_target_cases_passed = 0;
        let mut empty_cases_passed = 0;
        for case in cases {
            let arm = &case.arms[name];
            cases_passed += usize::from(arm.passed);
            multi_target_cases_passed += usize::from(arm.passed && case.expected > 1);
            empty_cases_passed += usize::from(arm.passed && case.expected == 0);
            targets_matched += arm.matched_ranks.iter().flatten().count();
            let embedding = if name == "lexical" {
                0
            } else {
                case.embedding_us
            };
            latencies.push(
                embedding
                    .saturating_add(arm.retrieval_us)
                    .saturating_add(arm.rerank_us),
            );
            if let Some(rerank) = &arm.reranking
                && let Some(status) = rerank["status"].as_str()
            {
                *reranking
                    .entry(rerank["reason"].as_str().unwrap_or(status))
                    .or_insert(0) += 1;
            }
        }
        latencies.sort_unstable();
        let percentile = |percent: usize| latencies[(latencies.len() * percent).div_ceil(100) - 1];
        json!({
            "cases_passed": cases_passed, "targets_matched": targets_matched,
            "multi_target_cases_passed": multi_target_cases_passed, "empty_cases_passed": empty_cases_passed,
            "retrieval_p50_us": percentile(50), "retrieval_p95_us": percentile(95),
            "reranking_counts": reranking,
        })
    }

    fn paired_change(cases: &[CaseResult], baseline: &str, variant: &str) -> Value {
        let mut gains = Vec::new();
        let mut regressions = Vec::new();
        let mut targets_gained = 0;
        let mut targets_lost = 0;
        for case in cases {
            let first = &case.arms[baseline];
            let second = &case.arms[variant];
            match (first.passed, second.passed) {
                (false, true) => gains.push(case.line),
                (true, false) => regressions.push(case.line),
                _ => {}
            }
            for (old, new) in first.matched_ranks.iter().zip(&second.matched_ranks) {
                targets_gained += usize::from(old.is_none() && new.is_some());
                targets_lost += usize::from(old.is_some() && new.is_none());
            }
        }
        json!({
            "baseline": baseline, "variant": variant, "gained_lines": gains,
            "regressed_lines": regressions, "targets_gained": targets_gained, "targets_lost": targets_lost,
        })
    }

    pub(crate) fn compare(
        db: &mut Connection,
        input: &Path,
        options: &Options,
        embedder: &dyn Embedder,
        mut rerank: impl FnMut(&str, &mut Value),
    ) -> Result<Value> {
        ensure!(
            (1..=inference::RERANK_DEPTH).contains(&options.limit)
                && (options.limit..=inference::RERANK_DEPTH).contains(&options.candidate_depth),
            "Use a candidate depth from the final limit through {}.",
            inference::RERANK_DEPTH
        );
        ensure!(
            (1..=MAX_EVIDENCE_BYTES).contains(&options.evidence_bytes),
            "Use an evidence byte budget from 1 through {MAX_EVIDENCE_BYTES}."
        );
        let index_version =
            db.pragma_query_value(None, "data_version", |row| row.get::<_, i64>(0))?;
        store::require_advanced(db)?;
        vector::require_model(db, embedder.fingerprint(), embedder.dimensions())?;
        let (vectors_ready, graph_configured): (bool, bool) = db.query_row(
            "SELECT EXISTS (SELECT 1 FROM chunk_vectors), EXISTS (SELECT 1 FROM graph_config)",
            [],
            |row| Ok((row.get(0)?, row.get(1)?)),
        )?;
        ensure!(
            vectors_ready,
            "Index embeddings before comparing retrieval modes."
        );
        ensure!(
            graph_configured,
            "Configure typed graph extraction before comparing retrieval modes."
        );

        let cases = visit_cases(db, input, |db, root, line, case| {
            compare_case(db, root, line, case, options, embedder, &mut rerank)
        })?;
        ensure!(
            index_version
                == db.pragma_query_value(None, "data_version", |row| row.get::<_, i64>(0))?,
            "The index changed during comparison. Repeat on a stable index."
        );
        let arms = cases[0]
            .arms
            .keys()
            .map(|&name| (name, arm_summary(&cases, name)))
            .collect::<BTreeMap<_, _>>();
        let mut pairs = vec![
            paired_change(&cases, "lexical", "hybrid"),
            paired_change(&cases, "hybrid", "hybrid_graph"),
        ];
        let rerank_baseline = if options.candidate_depth == options.limit {
            "hybrid"
        } else {
            pairs.push(paired_change(&cases, "hybrid", "hybrid_overfetch"));
            "hybrid_overfetch"
        };
        pairs.push(paired_change(&cases, rerank_baseline, "hybrid_rerank"));
        if options.protect_graph_paths {
            pairs.push(paired_change(
                &cases,
                "hybrid_graph",
                "hybrid_graph_protected",
            ));
        }
        let missed = cases
            .iter()
            .any(|case| case.arms.values().any(|arm| !arm.passed));
        Ok(json!({
            "schema_version": 1, "status": if missed { "misses" } else { "passed" },
            "mode": "paired_comparison", "answer_generated": false, "embedding_input": embedder.input_notice(),
            "limit": options.limit, "candidate_depth": options.candidate_depth,
            "evidence_bytes": options.evidence_bytes, "cases_total": cases.len(),
            "targets_total": cases.iter().map(|case| case.expected).sum::<usize>(),
            "multi_target_cases": cases.iter().filter(|case| case.expected > 1).count(),
            "empty_cases": cases.iter().filter(|case| case.expected == 0).count(),
            "arms": arms, "pairs": pairs, "cases": cases,
        }))
    }
}

#[cfg(feature = "inference")]
pub(crate) use paired::{MAX_EVIDENCE_BYTES, Options as CompareOptions, compare};

#[cfg(test)]
mod tests {
    use super::*;
    use crate::graph;
    use std::{
        fs,
        time::{SystemTime, UNIX_EPOCH},
    };

    #[cfg(feature = "inference")]
    #[test]
    fn paired_mode_reuses_candidates_and_reports_evidence_budget_losses() -> Result<()> {
        use crate::{Embedder, vector};
        use std::cell::Cell;

        struct SyntheticEmbedder(Cell<usize>);
        impl Embedder for SyntheticEmbedder {
            fn fingerprint(&self) -> &str {
                "paired-test"
            }
            fn dimensions(&self) -> usize {
                2
            }
            fn embed(&self, _: &str, query: bool) -> Result<Vec<f32>> {
                assert!(query);
                self.0.set(self.0.get() + 1);
                Ok(vec![1.0, 0.0])
            }
            fn input_notice(&self) -> &'static str {
                "Synthetic local vectors."
            }
        }

        let scratch = tempfile::tempdir()?;
        let root = scratch.path().join("sources");
        let state = scratch.path().join("state");
        let input = scratch.path().join("cases.jsonl");
        fs::create_dir(&root)?;
        fs::create_dir(&state)?;
        let root = root.canonicalize()?;
        fs::write(root.join("a.md"), "AsterDial uses a brass shim.")?;
        fs::write(root.join("b.md"), "AsterDial uses a steel shim.")?;
        let mut db = store::open(&state, true)?;
        store::upgrade(&mut db, &state)?;
        store::ingest(&mut db, &root, false, false, false)?;
        let tx = db.transaction()?;
        graph::configure(&tx, "paired-graph")?;
        vector::configure(&tx, "paired-test", 2)?;
        for chunk in vector::pending(&tx, "paired-test", 2)? {
            assert!(vector::publish(&tx, &chunk, "paired-test", &[1.0, 0.0])?);
        }
        tx.commit()?;

        let question = "AsterDial";
        let candidates = store::query(
            &mut db,
            question,
            2,
            false,
            store::Mode::Hybrid,
            Some(store::VectorQuery {
                fingerprint: "paired-test",
                values: &[1.0, 0.0],
            }),
        )?;
        let second = &candidates["evidence"][1];
        let name = Path::new(field(second, "path")?)
            .file_name()
            .unwrap()
            .to_str()
            .unwrap();
        let quote = field(second, "text")?;
        fs::write(
            &input,
            json!({"question": question, "expected": [{"path": name, "quote": quote}]}).to_string(),
        )?;
        let embedder = SyntheticEmbedder(Cell::new(0));
        let mut options = CompareOptions {
            limit: 1,
            candidate_depth: 2,
            evidence_bytes: 1024,
            protect_graph_paths: false,
        };
        let report = compare(
            &mut db,
            &input,
            &options,
            &embedder,
            |actual_question, pool| {
                assert_eq!(actual_question, question);
                assert_eq!(pool["evidence"], candidates["evidence"]);
                pool["evidence"].as_array_mut().unwrap().swap(0, 1);
                pool["reranking"] = json!({"status": "applied"});
            },
        )?;
        assert_eq!(embedder.0.get(), 1);
        assert_eq!(
            report["cases"][0]["arms"]["hybrid_overfetch"]["matched_ranks"],
            json!([null])
        );
        let reranked = &report["cases"][0]["arms"]["hybrid_rerank"];
        assert_eq!(reranked["pre_rerank_candidate_ranks"], json!([2]));
        assert_eq!(reranked["matched_ranks"], json!([1]));
        assert_eq!(reranked["returned"], 1);
        assert_eq!(report["pairs"][3]["gained_lines"], json!([1]));
        for private in [question, name, quote] {
            assert!(!report.to_string().contains(private));
        }

        options.evidence_bytes = 1;
        options.protect_graph_paths = true;
        let capped = compare(&mut db, &input, &options, &embedder, |_, pool| {
            pool["reranking"] = json!({"status":"fallback", "reason":"timeout"});
        })?;
        let capped_arm = &capped["cases"][0]["arms"]["hybrid_rerank"];
        assert_eq!(capped_arm["candidate_ranks"], json!([2]));
        assert_eq!(capped_arm["matched_ranks"], json!([null]));
        assert_eq!(capped_arm["returned_bytes"], 0);
        assert!(capped["arms"]["hybrid_graph_protected"].is_object());
        assert_eq!(
            capped["arms"]["hybrid_rerank"]["reranking_counts"],
            json!({"timeout":1})
        );
        drop(db);
        scratch.close()?;
        Ok(())
    }

    #[test]
    fn checks_only_expected_active_sources_and_reports_no_input_text() -> Result<()> {
        let id = SystemTime::now().duration_since(UNIX_EPOCH)?.as_nanos();
        let scratch = std::env::temp_dir().canonicalize()?.join(format!(
            "rust-rag-check-retrieval-{}-{id}",
            std::process::id()
        ));
        fs::create_dir(&scratch)?;
        let root = scratch.join("sources");
        let state = scratch.join("state");
        fs::create_dir(&root)?;
        fs::create_dir(&state)?;
        fs::create_dir(root.join("current"))?;
        fs::create_dir(root.join("archive"))?;
        let root = root.canonicalize()?;
        let input = scratch.join("questions.jsonl");
        let first = "CedarPump requires RelayKit.";
        let second = "RelayKit requires SpareBracket.";
        fs::write(root.join("pump.md"), first)?;
        fs::write(root.join("current/relay.md"), second)?;
        fs::write(
            root.join("archive/relay.md"),
            format!("Old mail copied: {second}"),
        )?;
        let mut db = store::open(&state, true)?;
        store::upgrade(&mut db, &state)?;
        store::ingest(&mut db, &root, false, false, false)?;
        let tx = db.transaction()?;
        graph::configure(&tx, "check-retrieval-test")?;
        for id in graph::pending(&tx, "check-retrieval-test", 8)? {
            let text = graph::unfinished_text(&tx, &id, "check-retrieval-test")?;
            if let Some((subject, object, quote)) = [
                ("CedarPump", "RelayKit", first),
                ("RelayKit", "SpareBracket", second),
            ]
            .into_iter()
            .find(|(_, _, quote)| text.as_deref() == Some(*quote))
            {
                assert!(graph::publish(
                    &tx,
                    &id,
                    "check-retrieval-test",
                    &["requires".to_owned()],
                    &[
                        json!({"subject": subject, "predicate": "requires", "object": object, "quote": quote})
                    ],
                )?);
            }
        }
        tx.commit()?;

        let positive = json!({
            "question": "CedarPump",
            "expected": [{"path": "pump.md", "quote": first}, {"path": "current/relay.md", "quote": second}]
        });
        let wrong_source = json!({
            "question": "RelayKit",
            "expected": [{"path": "pump.md", "quote": second}]
        });
        let revised = json!({
            "question": "RelayKit",
            "expected": [{"path": "current/relay.md", "quote": second}]
        });
        let expected_empty = json!({"question": "Outbuilding pressure", "expected": []});
        let unexpected_hit = json!({"question": "RelayKit", "expected": []});
        fs::write(
            &input,
            format!("{positive}\n{wrong_source}\n{revised}\n{expected_empty}\n{unexpected_hit}\n"),
        )?;
        let lexical = run(&mut db, &input, 5, false)?;
        assert_eq!(lexical["cases_passed"], 2);
        assert_eq!(lexical["cases"][0]["matched_ranks"], json!([1, null]));
        assert_eq!(lexical["cases"][1]["matched_ranks"], json!([null]));
        assert_eq!(lexical["cases"][3]["retrieved"], 0);
        assert_eq!(lexical["cases"][3]["passed"], true);
        assert!(lexical["cases"][4]["retrieved"].as_u64().unwrap() > 0);
        assert_eq!(lexical["cases"][4]["passed"], false);
        let graph = run(&mut db, &input, 5, true)?;
        assert_eq!(graph["cases_passed"], 3);
        assert!(graph["cases"][0]["matched_ranks"][1].as_u64().is_some());
        assert_eq!(graph["cases"][0]["graph_coverage"]["unavailable"], false);
        assert_eq!(graph["status"], "misses");
        let report = graph.to_string();
        for secret in [
            "CedarPump",
            "SpareBracket",
            "pump.md",
            "relay.md",
            "questions.jsonl",
        ] {
            assert!(!report.contains(secret), "report copied test input");
        }

        fs::write(
            root.join("current/relay.md"),
            "RelayKit requires a different bracket.",
        )?;
        store::ingest(&mut db, &root, true, false, false)?;
        let after = run(&mut db, &input, 5, false)?;
        assert_eq!(after["cases_passed"], 1);
        assert_eq!(after["cases"][2]["matched_ranks"], json!([null]));
        assert!(after["cases"][2]["retrieved"].as_u64().unwrap() > 0);

        fs::write(&input, json!({"question": "private", "expected": [{"path": "../outside.md", "quote": "private"}]}).to_string())?;
        let error = run(&mut db, &input, 5, false).unwrap_err().to_string();
        assert!(error.contains("Line 1"));
        assert!(!error.contains("outside.md"));
        assert!(!error.contains("private"));
        drop(db);
        fs::remove_dir_all(scratch)?;
        Ok(())
    }
}
