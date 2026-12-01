#!/usr/bin/env python3
"""WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01 — product-corpus negative self-test driver (§6).

Proves the product-signoff validator itself detects wrong expectations — not merely that
the clean run passes. Each mutation is applied to a TEMPORARY COPY of
fixtures/product-signoff-fixtures.json (the official corpora are never modified; this is
verified byte-for-byte with SHA-256 before/after), the real research-tool binary is run
on the mutated copy as a subprocess, and the driver requires:

  1. the validator exits NON-ZERO for every real mutation;
  2. the mutated fixture is the fixture reported FAIL in the results JSON (attributed
     failure, parsed from product-signoff-results.json — not log observation);
  3. a control mutation of an informational field (description) keeps the validator green
     (exit 0) — proving detection comes from real expectation validation;
  4. pristine runs of BOTH corpora (71 research fixtures + 46 product fixtures) exit 0
     with every fixture PASS.

Mutation inventory (work-package §6, all seven required classes + SIGNOFF-01-FIX1 §5
+ SIGNOFF-01-FIX2 §5):
  m-t                  : expected t changed                        (SIGN-003)
  m-q                  : expected Q changed                        (SIGN-002)
  m-pstar              : expected p* changed                       (SIGN-004)
  m-token              : expected representation token changed      (SIGN-005)
  m-ext-flip-accept    : Extent equality fixture accept -> reject   (SIGN-EXT-001)
  m-ext-flip-reject    : Extent rejection fixture reject -> accept  (SIGN-EXT-002)
  m-reject-code        : typed rejection code mutated               (SIGN-NEG-005)
  m-extent-edge-source : one of the four Extent SOURCE edges mutated so the
                         gate verdict flips                        (SIGN-EXT-004)
  m-toeven-probe       : ToEven tie expectation broken (per-probe)   (SIGN-TIE-001)
  m-toeven-vector      : ToEven tie expectation broken (result vector, SIGN-TIE-001)
  fix1-extent-removed  : extent property DELETED from a legal adoption fixture —
                         the fixed validator must reject (extent_missing), the
                         pre-review fail-open tool would have stayed green (SIGN-EXT-003)
  fix1-extent-inverted : a legal extent made INVERTED (MinX > MaxX) — must reject
                         extent_inverted                            (SIGN-EXT-005)
  fix1-extent-degenerate: a legal extent made DEGENERATE (MinX == MaxX, zero width) —
                         must reject extent_degenerate               (SIGN-EXT-005)
  fix2-s-null          : s set to JSON null — typed rejection s_invalid; the pre-FIX2
                         validator crashed (Trim on null) instead of detecting (SIGN-EXT-003)
  fix2-s-number        : s set to JSON number 2 — s_invalid (pre-FIX2: unhandled
                         InvalidOperationException on GetString)     (SIGN-EXT-005)
  fix2-s-bool          : s set to JSON boolean true — s_invalid      (SIGN-EXT-006)
  fix2-s-object        : s set to JSON object {} — s_invalid         (SIGN-EXT-R05)
  fix2-s-array         : s set to JSON array [] — s_invalid          (SIGN-EXT-R06)
  fix2-rounding-null   : rounding_mode_token set to EXPLICIT null — must reject
                         rounding_mode_invalid (pre-FIX2 Python treated explicit null
                         as an absent property and kept the default ToEven path)
                                                                     (SIGN-EXT-R07)
  fix2-rounding-number : rounding_mode_token set to JSON number 1 — rounding_mode_invalid
                         (pre-FIX2: unhandled GetString exception)   (SIGN-EXT-R08)
  fix2-rounding-object : rounding_mode_token set to JSON object {} — rounding_mode_invalid
                                                                     (SIGN-TOKEN-001)
  fix2-unicode-token-probe : a Unicode-digit token probe (decimal-fixed/١, Arabic-Indic
                         ONE) APPENDED with expected "accept" — the strict-ASCII validator
                         computes reject, so the corrupted expectation is detected; the
                         pre-FIX2 Python isdigit()/int() evaluator would have accepted the
                         token and stayed green                       (SIGN-TOKEN-001)
  fix2-unicode-token-source: an EXISTING probe's token source corrupted from
                         decimal-fixed/0 to decimal-fixed/০ (Bengali ZERO) with its
                         expected "accept" kept — must be detected                    (SIGN-TOKEN-001)
  control-description  : informational description mutated — must stay green

Usage: python -I product-negative-selftest.py <path-to-ExtentN2N3Research.dll> [Debug|Release-tag]
Exit:  0 = every real mutation detected with non-zero exit attributed to the mutated
           fixture; control stayed green; pristine runs green; official corpora unchanged.
       1 = any mutation went undetected / mis-attributed / pristine failed / corpus changed.
       2 = usage error.
"""

import hashlib
import json
import os
import shutil
import subprocess
import sys
import tempfile

REPO_DEFAULT = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
OFFICIAL_RESEARCH = os.path.join(REPO_DEFAULT, "fixtures", "derivation-fixtures.json")
OFFICIAL_PRODUCT = os.path.join(REPO_DEFAULT, "fixtures", "product-signoff-fixtures.json")
RESULTS_FILE = "product-signoff-results.json"

REJECT_CODE_WRONG = "gate_q2_p_star_exceeds_decimal_scale"


def find_fixture(corpus, fid):
    return next(f for f in corpus["fixtures"] if f["fixture_id"] == fid)


def sha256(path):
    with open(path, "rb") as fh:
        return hashlib.sha256(fh.read()).hexdigest()


def run_tool(dll, corpus_path, out_dir):
    os.makedirs(out_dir, exist_ok=True)
    proc = subprocess.run(
        ["dotnet", "exec", dll, corpus_path, out_dir, RESULTS_FILE],
        capture_output=True, timeout=300,
    )
    log = (proc.stdout + proc.stderr).decode("utf-8", errors="replace")
    return proc.returncode, log


def results_json(out_dir):
    with open(os.path.join(out_dir, RESULTS_FILE), encoding="utf-8") as fh:
        return json.load(fh)


# (label, target fixture, mutator, expect_validator_failure)
MUTATIONS = [
    ("m-t", "SIGN-003",
     lambda fx: fx["expected"].__setitem__("t_text", "0.2"), True),
    ("m-q", "SIGN-002",
     lambda fx: fx["expected"].__setitem__("q_text", "0.05"), True),
    ("m-pstar", "SIGN-004",
     lambda fx: fx["expected"].__setitem__("p_star", 3), True),
    ("m-token", "SIGN-005",
     lambda fx: fx["expected"].__setitem__("token", "decimal-fixed/4"), True),
    ("m-ext-flip-accept", "SIGN-EXT-001",
     lambda fx: fx["expected"].__setitem__("extent_gate", "reject"), True),
    ("m-ext-flip-reject", "SIGN-EXT-002",
     lambda fx: fx["expected"].__setitem__("extent_gate", "accept"), True),
    ("m-reject-code", "SIGN-NEG-005",
     lambda fx: fx["expected"].__setitem__("reject_reason", REJECT_CODE_WRONG), True),
    ("m-extent-edge-source", "SIGN-EXT-004",
     lambda fx: fx["input"]["extent"].__setitem__("min_x", "-900719925474099.3"), True),
    ("m-toeven-probe", "SIGN-TIE-001",
     lambda fx: fx["input"]["tie_probes"][0].__setitem__("expected_quantized", "0.3"), True),
    ("m-toeven-vector", "SIGN-TIE-001",
     lambda fx: fx["expected"]["tie_quantized"].__setitem__(0, "0.3"), True),
    # SIGNOFF-01-FIX1 §5: Extent presence / rectangle-validity mutations. Each of these was
    # accepted (or crashed) by the pre-review fail-open validator — the fixed validator must
    # fail the mutated fixture with a typed extent rejection.
    ("fix1-extent-removed", "SIGN-EXT-003",
     lambda fx: fx["input"].pop("extent"), True),
    ("fix1-extent-inverted", "SIGN-EXT-005",
     lambda fx: fx["input"]["extent"].__setitem__("min_x", "1000"), True),
    ("fix1-extent-degenerate", "SIGN-EXT-005",
     lambda fx: fx["input"]["extent"].__setitem__("min_x", fx["input"]["extent"]["max_x"]), True),
    # SIGNOFF-01-FIX2 §5: JSON type-defense mutations (R1). Each of these either crashed the
    # pre-FIX2 validator (unhandled GetString/Trim exception) or — for the explicit-null rounding
    # mode — silently fell back to the default ToEven path on the Python side. The fixed
    # validator must fail the mutated fixture with a typed s_invalid / rounding_mode_invalid.
    ("fix2-s-null", "SIGN-EXT-003",
     lambda fx: fx["input"].__setitem__("s", None), True),
    ("fix2-s-number", "SIGN-EXT-005",
     lambda fx: fx["input"].__setitem__("s", 2), True),
    ("fix2-s-bool", "SIGN-EXT-006",
     lambda fx: fx["input"].__setitem__("s", True), True),
    ("fix2-s-object", "SIGN-EXT-R05",
     lambda fx: fx["input"].__setitem__("s", {}), True),
    ("fix2-s-array", "SIGN-EXT-R06",
     lambda fx: fx["input"].__setitem__("s", []), True),
    ("fix2-rounding-null", "SIGN-EXT-R07",
     lambda fx: fx["input"].__setitem__("rounding_mode_token", None), True),
    ("fix2-rounding-number", "SIGN-EXT-R08",
     lambda fx: fx["input"].__setitem__("rounding_mode_token", 1), True),
    ("fix2-rounding-object", "SIGN-TOKEN-001",
     lambda fx: fx["input"].__setitem__("rounding_mode_token", {}), True),
    # SIGNOFF-01-FIX2 §5: Unicode-token mutations (R2). The appended probe demands acceptance of
    # a Unicode-digit token the strict-ASCII validator rejects; the source corruption proves the
    # validator inspects the actual token bytes, not just the expectation vector's shape.
    ("fix2-unicode-token-probe", "SIGN-TOKEN-001",
     lambda fx: fx["input"]["token_probes"].append({"token": "decimal-fixed/١", "expected": "accept"}), True),
    ("fix2-unicode-token-source", "SIGN-TOKEN-001",
     lambda fx: fx["input"]["token_probes"][0].__setitem__("token", "decimal-fixed/০"), True),
    ("control-description", "SIGN-001",
     lambda fx: fx.__setitem__("description", "mutated informational text — validator must stay green"), False),
]


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    dll = os.path.abspath(sys.argv[1])
    tag = sys.argv[2] if len(sys.argv) > 2 else "local"
    if not os.path.exists(dll):
        print(f"dll not found: {dll}")
        return 2
    failures = []
    official_sha = {OFFICIAL_RESEARCH: sha256(OFFICIAL_RESEARCH), OFFICIAL_PRODUCT: sha256(OFFICIAL_PRODUCT)}
    tmp = tempfile.mkdtemp(prefix="signoff-negative-")
    try:
        with open(OFFICIAL_PRODUCT, encoding="utf-8") as fh:
            official = json.load(fh)

        for label, fid, mutate, expect_failure in MUTATIONS:
            corpus = json.loads(json.dumps(official))
            mutate(find_fixture(corpus, fid))
            corpus_path = os.path.join(tmp, f"{label}-corpus.json")
            out_dir = os.path.join(tmp, f"{label}-out")
            with open(corpus_path, "w", encoding="utf-8") as fh:
                json.dump(corpus, fh, ensure_ascii=False, indent=2)
            code, log = run_tool(dll, corpus_path, out_dir)
            if expect_failure:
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
                if not detected:
                    failures.append(f"{label}: exit code was 0 (mutation undetected)")
                elif not attributed:
                    failures.append(f"{label}: exit non-zero but {fid} not among FAILed fixtures")
            else:
                # control: an informational mutation must NOT fail the validator
                if code != 0:
                    print(f"[{label}] validator exit={code} — CONTROL FAILED (validator reacted to a non-validated field)")
                    failures.append(f"{label}: control mutation unexpectedly failed the validator")
                else:
                    res = results_json(out_dir)
                    passed = sum(1 for f in res["fixtures"] if f["pass"])
                    print(f"[{label}] validator exit=0, {passed}/{len(res['fixtures'])} pass — control green as required")

        # pristine controls: BOTH official corpora must be fully green with this binary
        for name, path, out_sub, results in (
            ("research", OFFICIAL_RESEARCH, "pristine-research-out", "verification-results.json"),
            ("product", OFFICIAL_PRODUCT, "pristine-product-out", RESULTS_FILE),
        ):
            out_dir = os.path.join(tmp, out_sub)
            args = [path, out_dir] + ([results] if results == RESULTS_FILE else [])
            proc = subprocess.run(["dotnet", "exec", dll] + args, capture_output=True, timeout=300)
            total = passed = None
            if proc.returncode == 0:
                with open(os.path.join(out_dir, results), encoding="utf-8") as fh:
                    res = json.load(fh)
                total = len(res["fixtures"])
                passed = sum(1 for f in res["fixtures"] if f["pass"])
            print(f"[pristine-{name}] validator exit={proc.returncode}  pass={passed}/{total}")
            if proc.returncode != 0 or passed != total:
                failures.append(f"pristine-{name} run failed (exit {proc.returncode}, pass={passed}/{total})")

        # official corpora must be byte-for-byte unchanged after everything
        for path, digest in official_sha.items():
            if sha256(path) != digest:
                failures.append(f"OFFICIAL CORPUS MODIFIED: {path}")
                print(f"[integrity] OFFICIAL CORPUS MODIFIED: {path}")
        if all(sha256(p) == d for p, d in official_sha.items()):
            print("[integrity] official research + product corpora byte-for-byte unchanged (SHA-256 verified)")

    finally:
        shutil.rmtree(tmp, ignore_errors=True)

    if failures:
        print(f"NEGATIVE SELF-TEST [{tag}]: FAILED")
        for f in failures:
            print("  -", f)
        return 1
    print(f"NEGATIVE SELF-TEST [{tag}]: PASS — all {sum(1 for m in MUTATIONS if m[3])} real mutations "
          f"detected with non-zero validator exit attributed to the mutated fixture; control stayed "
          f"green; both pristine corpora fully green; official corpora byte-for-byte unchanged.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
