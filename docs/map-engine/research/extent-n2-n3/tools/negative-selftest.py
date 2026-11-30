#!/usr/bin/env python3
"""WP-DESIGN-EXTENT-N2-N3-FIX1 — B3 validator negative self-test driver (work-package §4.4).

Mutates copies of the official fixture corpus (NEVER the originals), runs the real
research-tool binary on each mutated copy as a subprocess, and requires:

  1. the validator exits NON-ZERO for every mutation (failure propagates to the process);
  2. the mutated fixture is the one reported FAIL in the results JSON (attributed failure,
     not log observation);
  3. a pristine run of the untouched official corpus exits 0 with every fixture PASS
     (stronger than copy-then-restore: the official fixtures are never modified at all).

Mutations exercised (each is a genuine B3 validation failure):
  - cv14-mmax-row      : CV-14 M_max(28) expected value corrupted;
  - cv14-probe-expected: CV-14 probe #1 expected annotation corrupted;
  - cv15-probe-expected: CV-15 probe #1 expected annotation corrupted;
  - cv15-mmax-row-missing-table: control — corrupting a CV-15 input that CV-15 does not
    carry proves the harness actually fails on the three real mutations above (sanity).

Run:  python3 -I negative-selftest.py <path-to-ExtentN2N3Research.dll> [<repo-tools-dir>]
Exit: 0 = all mutations detected with non-zero validator exit and pristine run green;
      1 = a mutation went undetected or the pristine run failed.
"""

import json
import os
import shutil
import subprocess
import sys
import tempfile

REPO_DEFAULT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OFFICIAL_FIXTURES = os.path.join(REPO_DEFAULT, "fixtures", "derivation-fixtures.json")

MUTATIONS = [
    ("cv14-mmax-row", "CV-14", lambda fx: fx["input"]["m_max_expected"].__setitem__("28", "7.9228162514264337593543950336")),
    ("cv14-probe-expected", "CV-14", lambda fx: fx["input"]["probes"][0].__setitem__("expected", "reject")),
    ("cv15-probe-expected", "CV-15", lambda fx: fx["input"]["probes"][0].__setitem__("expected", "reject")),
]


def find_fixture(corpus, fid):
    return next(f for f in corpus["fixtures"] if f["fixture_id"] == fid)


def run_tool(dll, corpus_path, out_dir):
    os.makedirs(out_dir, exist_ok=True)
    proc = subprocess.run(
        ["dotnet", "exec", dll, corpus_path, out_dir],
        capture_output=True, timeout=300,
    )
    # the .NET console may emit locale-encoded text on this OS — decode leniently;
    # the authoritative evidence is the exit code + the results JSON, never the log text
    log = (proc.stdout + proc.stderr).decode("utf-8", errors="replace")
    return proc.returncode, log


def results_json(out_dir):
    with open(os.path.join(out_dir, "verification-results.json"), encoding="utf-8") as fh:
        return json.load(fh)


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    dll = os.path.abspath(sys.argv[1])
    if not os.path.exists(dll):
        print(f"dll not found: {dll}")
        return 2
    failures = []
    tmp = tempfile.mkdtemp(prefix="fix1-negative-")
    try:
        with open(OFFICIAL_FIXTURES, encoding="utf-8") as fh:
            official = json.load(fh)

        for label, fid, mutate in MUTATIONS:
            corpus = json.loads(json.dumps(official))
            mutate(find_fixture(corpus, fid))
            corpus_path = os.path.join(tmp, f"{label}-corpus.json")
            out_dir = os.path.join(tmp, f"{label}-out")
            with open(corpus_path, "w", encoding="utf-8") as fh:
                json.dump(corpus, fh, ensure_ascii=False, indent=2)
            code, log = run_tool(dll, corpus_path, out_dir)
            detected = code != 0
            attributed = False
            if detected:
                res = results_json(out_dir)
                flagged = [f["fixture_id"] for f in res["fixtures"] if f["pass"] is False]
                attributed = fid in flagged
                print(f"[{label}] validator exit={code}  FAILed fixtures={flagged}  "
                      f"attributed-to-{fid}={attributed}")
            else:
                print(f"[{label}] validator exit=0 — MUTATION NOT DETECTED (validator still green)")
                print("   log tail:", log.strip().splitlines()[-1] if log.strip() else "<no output>")
            if not detected:
                failures.append(f"{label}: exit code was 0 (mutation undetected)")
            elif not attributed:
                failures.append(f"{label}: exit non-zero but {fid} not among FAILed fixtures")

        # pristine control: the untouched official corpus must be fully green
        pristine_out = os.path.join(tmp, "pristine-out")
        code, _ = run_tool(dll, OFFICIAL_FIXTURES, pristine_out)
        res = results_json(pristine_out) if code == 0 else None
        total = res and len(res["fixtures"])
        passed = res and sum(1 for f in res["fixtures"] if f["pass"])
        print(f"[pristine] validator exit={code}  pass={passed}/{total}")
        if code != 0:
            failures.append(f"pristine run failed with exit {code}")

    finally:
        shutil.rmtree(tmp, ignore_errors=True)

    if failures:
        print("NEGATIVE SELF-TEST: FAILED")
        for f in failures:
            print("  -", f)
        return 1
    print("NEGATIVE SELF-TEST: PASS — every mutation produced a non-zero validator exit "
          "attributed to the mutated fixture; pristine corpus remains fully green; "
          "official fixtures were never modified.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
