"""Build both consumers outside the workspace against the checked-out Git commit."""

from pathlib import Path
import shutil
import subprocess
import tempfile

ROOT = Path(__file__).resolve().parents[1]


def main() -> None:
    revision = subprocess.check_output(["git", "rev-parse", "HEAD"], cwd=ROOT, text=True).strip()
    with tempfile.TemporaryDirectory(prefix="anyrag-sdk-") as scratch:
        app = Path(scratch)
        shutil.copytree(ROOT / "examples/sdk", app / "src/bin")
        for name in ("Cargo.lock", "rust-toolchain.toml"):
            shutil.copyfile(ROOT / name, app / name)
        (app / "Cargo.toml").write_text(
            f"""[package]
name = "anyrag-consumer"
version = "0.1.0"
edition = "2024"
publish = false

[workspace]

[dependencies]
anyhow = "1"
tempfile = "3"
rust-rag = {{ git = "{ROOT.as_uri()}", rev = "{revision}" }}

[features]
adapters = ["rust-rag/model"]

[[bin]]
name = "adapters"
required-features = ["adapters"]
""",
            encoding="utf-8",
        )
        print(f"Testing SDK consumers at {revision}", flush=True)
        # Cargo updates the workspace lock for the external package and Git source.
        subprocess.run(["cargo", "run", "--bin", "revisions"], cwd=app, check=True)
        subprocess.run(
            ["cargo", "run", "--locked", "--features", "adapters", "--bin", "adapters"],
            cwd=app,
            check=True,
        )


if __name__ == "__main__":
    main()
