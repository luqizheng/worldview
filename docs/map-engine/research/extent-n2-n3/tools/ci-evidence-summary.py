#!/usr/bin/env python3
"""WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01 — CI evidence summary assembler.

Assembles the machine-readable evidence summary for one CI matrix cell:
environment (OS, architecture, .NET SDK/runtime, Python, configuration), commit SHA,
fixture-corpus SHA-256 digests (proving exactly which corpus bytes were exercised),
and pass/fail counts parsed from the two results JSON files.

Usage: python -I ci-evidence-summary.py <evidence-dir> <configuration>
Writes <evidence-dir>/summary.json. Exit 0 always (summary assembly must not mask
test failures — the test steps themselves gate the job).
"""

import hashlib
import json
import os
import platform
import subprocess
import sys

HERE = os.path.abspath(os.path.dirname(__file__))
RESEARCH_RESULTS = os.path.join(HERE, "..", "fixtures", "derivation-fixtures.json")
PRODUCT_RESULTS = os.path.join(HERE, "..", "fixtures", "product-signoff-fixtures.json")


def sha256(path):
    with open(path, "rb") as fh:
        return hashlib.sha256(fh.read()).hexdigest()


def counts(results_path):
    with open(results_path, encoding="utf-8") as fh:
        res = json.load(fh)
    fixtures = res["fixtures"]
    return {
        "results_file": os.path.relpath(results_path),
        "total": len(fixtures),
        "passed": sum(1 for f in fixtures if f["pass"] is True),
        "failed": sum(1 for f in fixtures if f["pass"] is not True),
        "contract_vector_failures": sum(
            1 for f in fixtures if f["pass"] is not True and str(f.get("fixture_id", "")).startswith("CV")
        ),
    }


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    evidence_dir = os.path.abspath(sys.argv[1])
    configuration = sys.argv[2]

    dotnet_info = "<dotnet not found>"
    try:
        proc = subprocess.run(["dotnet", "--info"], capture_output=True, text=True, timeout=120)
        dotnet_info = (proc.stdout + proc.stderr).strip()
    except Exception as ex:  # summary must not mask test failures
        dotnet_info = f"<dotnet --info failed: {ex}>"

    summary = {
        "work_package": "WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01",
        "commit_sha": os.environ.get("GITHUB_SHA"),
        "run_id": os.environ.get("GITHUB_RUN_ID"),
        "run_attempt": os.environ.get("GITHUB_RUN_ATTEMPT"),
        "runner_os": os.environ.get("RUNNER_OS"),
        "matrix_configuration": configuration,
        "platform": platform.platform(),
        "machine": platform.machine(),
        "python_version": sys.version.replace("\n", " "),
        "dotnet_info": dotnet_info,
        "corpus_sha256": {
            "derivation-fixtures.json": sha256(RESEARCH_RESULTS),
            "product-signoff-fixtures.json": sha256(PRODUCT_RESULTS),
        },
        "research_suite": counts(os.path.join(evidence_dir, "research-out", "verification-results.json")),
        "product_suite": counts(os.path.join(evidence_dir, "product-out", "product-signoff-results.json")),
    }
    out_path = os.path.join(evidence_dir, "summary.json")
    with open(out_path, "w", encoding="utf-8") as fh:
        json.dump(summary, fh, indent=2, ensure_ascii=False)
    print(f"evidence summary written: {out_path}")
    print(json.dumps({k: summary[k] for k in ("commit_sha", "runner_os", "matrix_configuration")}, indent=2))
    print(json.dumps(summary["research_suite"], indent=2))
    print(json.dumps(summary["product_suite"], indent=2))
    return 0


if __name__ == "__main__":
    sys.exit(main())
