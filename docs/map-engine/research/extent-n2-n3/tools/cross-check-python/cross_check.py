#!/usr/bin/env python3
"""WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH — independent Python cross-check (FIX1 v2).

Second, independent implementation of the DESIGN-EXTENT r9 §8.3 p* derivation
(pure Python integers — no floats anywhere) compared against the C# tool's
computed values in fixtures/verification-results.json.

Scope (extended by WP-DESIGN-EXTENT-N2-N3-FIX1):
  - every fixture whose computation yields p_star_nearest / p_star_directed;
  - the 56-point monotonicity sweep, re-derived from scratch;
  - the SEGMENTED rounding law (R5-F1) full sweep: Q ≥ 1 → both p* zero;
    0 < Q < 1 → directed = nearest + [leading digit ≥ 5] (6930 cases);
  - the r5_relation classification emitted by the C# tool, re-classified here;
  - B3 probes, the M_max table, and CV-14/CV-15: full result vectors
    (m_max_values / probe_results / probe_reasons) re-derived independently —
    Python never reads C# results as its own answers; both implementations
    compute first, then compare;
  - B4 probes (CV-13) with exact integer comparison.
  - --negative-b3: deliberately corrupts one B3 expected value in memory and
    verifies the comparison detects it (failure behavior evidence; FIX1 §4.5).

Run:  python3 -I cross_check.py <path-to-derivation-fixtures.json> <path-to-verification-results.json> [--negative-b3]
Exit: 0 = full agreement; 1 = disagreement / negative self-check failure; 2 = usage error.
"""

import json
import re
import sys

TWO_POW_53 = 1 << 53
DEC_MAX_COEFF = (1 << 96) - 1
MAX_SCALE = 28

DECIMAL_RE = re.compile(r"^([+\-]?)(\d+)(?:\.(\d+))?(?:[eE]([+\-]?\d+))?$")


def parse_exact(text):
    """(coeff, scale) with value = coeff * 10**-scale; raises on illegal decimal.

    The exception message starts with one of the C# tool's error codes:
    unparseable | empty | scale_exceeds_28 | coefficient_overflow.
    """
    t = text.strip()
    m = DECIMAL_RE.match(t)
    if not m:
        raise ValueError("unparseable" if t else "empty")
    sign = -1 if m.group(1) == "-" else 1
    frac = m.group(3) or ""
    coeff = int((m.group(2) or "0") + frac)
    scale = len(frac)
    if m.group(4):
        e = int(m.group(4))
        if e >= 0:
            if scale >= e:
                scale -= e
            else:
                coeff *= 10 ** e
        else:
            scale += -e
    coeff *= sign
    if scale > MAX_SCALE:
        raise ValueError("scale_exceeds_28")
    if abs(coeff) > DEC_MAX_COEFF:
        raise ValueError("coefficient_overflow")
    return coeff, scale


def normalize(coeff, scale):
    while scale > 0 and coeff % 10 == 0:
        coeff //= 10
        scale -= 1
    return coeff, scale


def derive_q(t):
    """Q = t/10 exact rational + Gate Q1; returns normalized (coeff, scale) or raises."""
    tc, ts = t
    if tc <= 0:
        raise ValueError("t_not_positive")
    q = normalize(tc, ts + 1)  # Q = t/10, then strip trailing zeros (§8.3 step 1)
    qc, qs = q
    if qs > MAX_SCALE or abs(qc) > DEC_MAX_COEFF:
        raise ValueError("gate_q1_q_not_representable")
    return q


def p_star(q, nearest, cap=40):
    """min{p >= 0 : c*10^p >= 10^sQ}, c = 2nQ (nearest) | nQ (directed)."""
    c = q[0] * (2 if nearest else 1)
    rhs = 10 ** q[1]
    for p in range(cap + 1):
        if c * 10 ** p >= rhs:
            return p
    return -1


def leading_digit(q):
    c, _ = normalize(*q)
    return int(str(abs(c))[0])


def q_below_one(q):
    """Q < 1 ⇔ nQ < 10^sQ (FIX1 R5-F1 segment boundary)."""
    return q[0] < 10 ** q[1]


def classify_r5(q, pn, pd, lead):
    """Segmented R5 law classification — must mirror the C# tool's ClassifyR5 exactly."""
    diff = pd - pn
    if diff == 0 and pd == 0:
        return "both_zero_q_ge_1"
    if diff == 1 and q_below_one(q) and lead >= 5:
        return "directed_plus_1_q_below_1_d_ge_5"
    if diff == 0 and q_below_one(q) and lead <= 4:
        return "equal_q_below_1_d_le_4"
    return "R5_LAW_VIOLATION"


def format_scaled(coeff, scale):
    """Exact decimal text of coeff·10^−scale — same formatting rules as the C# Format()."""
    digits = str(abs(coeff))
    if scale == 0:
        body = digits
    elif len(digits) > scale:
        body = digits[: len(digits) - scale] + "." + digits[len(digits) - scale :]
    else:
        body = "0." + "0" * (scale - len(digits)) + digits
    return ("-" + body) if coeff < 0 else body


def m_max(p):
    """M_max(p) = (2^96−1)·10^−p as exact decimal text."""
    return format_scaled(DEC_MAX_COEFF, p)


def err_code(exc):
    return str(exc).split(":")[0].strip()


def b3_check(x, p):
    """B3 representability at decimal-fixed/p: (ok, why). Parses x itself."""
    try:
        xc, xs = parse_exact(x)
    except ValueError as e:
        return False, f"parse_error:{err_code(e)}"
    xc, xs = normalize(xc, xs)
    if p < 0 or p > MAX_SCALE:
        return False, "p_out_of_range"
    if xs > p:
        return False, f"off_grid_scale_{xs}_gt_{p}"
    k = abs(xc) * 10 ** (p - xs)
    return (True, "representable") if k <= DEC_MAX_COEFF else (False, "coefficient_exceeds_2pow96_minus_1")


def b4_check(x, p, q):
    """B4′ exact integer comparison at p: (accept, why). Parses x itself."""
    try:
        xc, xs = parse_exact(x)
    except ValueError as e:
        return False, f"parse_error:{err_code(e)}"
    xc, xs = normalize(xc, xs)
    if xs > p:
        return False, f"off_grid_scale_{xs}_gt_{p}"
    n = abs(xc) * 10 ** (p - xs)
    lhs = n * 10 ** q[1]
    rhs = q[0] * TWO_POW_53 * 10 ** p
    if lhs == rhs:
        return True, "accept_at_exact_bound"
    return (True, "accept") if lhs < rhs else (False, "reject_beyond_capability_bound")


def check_b3_fixture(fx, cs):
    """Independently verify a b3-probe fixture. Returns a list of disagreement strings.

    Two comparisons per fixture: (a) the fixture's own hand-derived expected
    annotations vs Python computation; (b) Python result vectors vs the C# tool's
    computed vectors. C# results are never used as Python's answers.
    """
    out = []
    fid = fx["fixture_id"]
    inp = fx.get("input", {})
    py_mmax, py_res, py_reason = [], [], []

    mm = inp.get("m_max_expected", {})
    for row, want in mm.items():
        got = m_max(int(row))
        py_mmax.append(got)
        if got != want:
            out.append(f"{fid}: m_max_expected[{row}]: py {got} != hand-want {want}")

    for probe in inp.get("probes", []):
        p = probe["p"]
        ok, why = b3_check(probe["x"], p)
        res = "accept" if ok else "reject"
        py_res.append(res)
        py_reason.append(why)
        if res != probe["expected"]:
            out.append(f"{fid}: probe {probe['x']}@p={p}: py {res} ({why}) != hand-want {probe['expected']}")

    # comparison against the C# tool's computed vectors (implementation agreement)
    if py_mmax:
        cs_mmax = cs.get("m_max_values")
        if cs_mmax != py_mmax:
            out.append(f"{fid}: m_max_values py={py_mmax} cs={cs_mmax}")
    cs_res = cs.get("probe_results")
    cs_reason = cs.get("probe_reasons")
    if py_res and cs_res != py_res:
        out.append(f"{fid}: probe_results py={py_res} cs={cs_res}")
    if py_reason and cs_reason != py_reason:
        out.append(f"{fid}: probe_reasons py={py_reason} cs={cs_reason}")
    if not cs.get("m_max_mismatch") and not cs.get("probe_mismatch"):
        pass  # FIX1: the C# tool must fail the fixture on any mismatch — checked via fx pass flag below
    return out


def check_b4_fixture(fx, cs):
    """Independently verify a b4-probe fixture (exact integer B4′). Returns disagreements."""
    out = []
    fid = fx["fixture_id"]
    inp = fx.get("input", {})
    t = derive_q(parse_exact(inp["t"]))
    p = inp["p"]
    py_res, py_reason = [], []
    for probe in inp.get("probes", []):
        ok, why = b4_check(probe["x"], p, t)
        res = "accept" if ok else "reject"
        py_res.append(res)
        py_reason.append(why)
        if res != probe["expected"]:
            out.append(f"{fid}: probe {probe['x']}@p={p}: py {res} ({why}) != hand-want {probe['expected']}")
    cs_res = cs.get("probe_results")
    cs_reason = cs.get("probe_reasons")
    if py_res and cs_res != py_res:
        out.append(f"{fid}: probe_results py={py_res} cs={cs_res}")
    if py_reason and cs_reason != py_reason:
        out.append(f"{fid}: probe_reasons py={py_reason} cs={cs_reason}")
    return out


def law_sweep():
    """FIX1 segmented-law full sweep, independent of the C# implementation."""
    viol = 0
    cases = 0
    seg = {"q_ge_1": 0, "below_d_ge_5": 0, "below_d_le_4": 0}
    for shift in range(0, 7):
        for d in range(10, 1000):
            coeff = d * 10 ** max(0, shift - 2)
            scale = max(0, 2 - shift)
            q = derive_q((coeff, scale))
            pn, pd = p_star(q, True), p_star(q, False)
            lead = leading_digit(q)
            cases += 1
            if q_below_one(q):
                if lead >= 5:
                    seg["below_d_ge_5"] += 1
                    expect = 1
                else:
                    seg["below_d_le_4"] += 1
                    expect = 0
            else:
                seg["q_ge_1"] += 1
                expect = 0
            if pd - pn != expect:
                viol += 1
    return cases, viol, seg


def main():
    args = [a for a in sys.argv[1:] if a != "--negative-b3"]
    negative = "--negative-b3" in sys.argv[1:]
    if len(args) != 2:
        print(__doc__)
        return 2
    with open(args[0], encoding="utf-8") as fh:
        corpus = json.load(fh)
    with open(args[1], encoding="utf-8") as fh:
        csharp = json.load(fh)

    computed = {f["fixture_id"]: f for f in csharp["fixtures"]}
    checked = 0
    disagreements = []

    for fx in corpus["fixtures"]:
        fid = fx["fixture_id"]
        kind = fx["kind"]
        inp = fx.get("input", {})
        cs = computed.get(fid, {}).get("computed", {})
        cs_pass = computed.get(fid, {}).get("pass")

        # a fixture the C# tool itself failed is always a disagreement
        if cs_pass is False:
            disagreements.append(f"{fid}: C# tool reported FAIL")

        if kind == "b3-probe":
            disagreements.extend(check_b3_fixture(fx, cs))
            checked += 1
            continue
        if kind == "b4-probe":
            disagreements.extend(check_b4_fixture(fx, cs))
            checked += 1
            continue

        # collect the (t, p*) pairs the C# tool derived for this fixture
        pairs = []
        if kind == "derivation":
            if "synthetic_direct_q" in inp:
                # synthetic rational input: parse without Decimal legality enforcement
                m = DECIMAL_RE.match(inp["synthetic_direct_q"].strip())
                frac = m.group(3) or ""
                coeff = int(m.group(2) + frac)
                scale = len(frac)
                if m.group(4):
                    e = int(m.group(4))
                    if scale >= e:
                        scale -= e
                    else:
                        coeff *= 10 ** e
                q = normalize(coeff, scale)
                pairs.append((q, cs.get("p_star_nearest"), cs.get("p_star_directed")))
            elif "t" in inp:
                try:
                    q = derive_q(parse_exact(inp["t"]))
                    pairs.append((q, cs.get("p_star_nearest"), cs.get("p_star_directed")))
                except ValueError:
                    pass  # rejection fixture — no p* to compare (except s-rejections below)
        elif kind == "scale-invariance":
            for tv in inp.get("t_variants", []):
                try:
                    q = derive_q(parse_exact(tv))
                    pairs.append((q, cs.get("p_star_nearest"), cs.get("p_star_directed")))
                except ValueError:
                    pass
        elif kind == "stability":
            try:
                q = derive_q(parse_exact(inp["t"]))
                pairs.append((q, cs.get("p_star_nearest"), cs.get("p_star_directed")))
            except ValueError:
                pass
        elif kind == "sweep-monotonicity":
            # re-derive the whole sequence
            seq = []
            for tv in inp.get("t_values", []):
                try:
                    q = derive_q(parse_exact(tv))
                    seq.append((p_star(q, True), p_star(q, False)))
                except ValueError:
                    seq.append((None, None))
            py_n = ",".join(str(a) for a, _ in seq)
            py_d = ",".join(str(b) for _, b in seq)
            checked += 1
            if py_n != cs.get("p_star_sequence_nearest") or py_d != cs.get("p_star_sequence_directed"):
                disagreements.append(f"{fid}: sweep sequence differs\n  py: {py_n}\n  cs: {cs.get('p_star_sequence_nearest')}")
            continue

        for q, want_n, want_d in pairs:
            if want_n is None and want_d is None:
                continue
            checked += 1
            got_n, got_d = p_star(q, True), p_star(q, False)
            if got_n != want_n or got_d != want_d:
                disagreements.append(
                    f"{fid}: t-derived Q={q}: py p*=({got_n},{got_d}) cs=({want_n},{want_d})")
            # FIX1: r5_relation cross-check (only where the C# tool emitted it)
            cs_rel = cs.get("r5_relation")
            if cs_rel is not None:
                checked += 1
                py_rel = classify_r5(q, got_n, got_d, leading_digit(q))
                if py_rel != cs_rel:
                    disagreements.append(f"{fid}: r5_relation py={py_rel} cs={cs_rel}")

    # segmented rounding law: independent full sweep (6930 cases)
    cases, viol, seg = law_sweep()
    checked += 1
    cs_cases = computed.get("N3-M-803", {}).get("computed", {})
    if (viol != cs_cases.get("violations") or cases != cs_cases.get("cases_checked")
            or seg["q_ge_1"] != cs_cases.get("cases_q_ge_1")
            or seg["below_d_ge_5"] != cs_cases.get("cases_q_below_1_d_ge_5")
            or seg["below_d_le_4"] != cs_cases.get("cases_q_below_1_d_le_4")):
        disagreements.append(
            f"N3-M-803: py law sweep cases={cases} viol={viol} seg={seg} cs={cs_cases}")

    print(f"python cross-check: {checked} comparisons, {len(disagreements)} disagreements "
          f"(law sweep: {cases} cases, {viol} violations, segments Q>=1={seg['q_ge_1']} "
          f"Q<1/d>=5={seg['below_d_ge_5']} Q<1/d<=4={seg['below_d_le_4']})")
    for d in disagreements:
        print("DISAGREE:", d)
    if disagreements:
        return 1

    if negative:
        # FIX1 §4.5 negative self-check: corrupt B3 expected values in memory and
        # verify this comparison detects the corruption (independent of the C# tool).
        neg_failures = []
        for label, mutate in (
            ("cv14-mmax-row", lambda c: c["fixtures"][[f["fixture_id"] for f in c["fixtures"]].index("CV-14")]["input"]["m_max_expected"].__setitem__("28", "7.9228162514264337593543950336")),
            ("cv15-probe-expected", lambda c: c["fixtures"][[f["fixture_id"] for f in c["fixtures"]].index("CV-15")]["input"]["probes"][0].__setitem__("expected", "reject")),
        ):
            mutated = json.loads(json.dumps(corpus))
            mutate(mutated)
            found = []
            for fx in mutated["fixtures"]:
                if fx["kind"] == "b3-probe":
                    found.extend(check_b3_fixture(fx, computed.get(fx["fixture_id"], {}).get("computed", {})))
            if found:
                print(f"negative-b3 [{label}]: corruption detected -> {found[0]}")
            else:
                neg_failures.append(label)
        if neg_failures:
            print("NEGATIVE-B3 FAILED: corruption NOT detected for:", ", ".join(neg_failures))
            return 1
        print("negative-b3: both deliberate B3 corruptions detected (failure behavior verified)")

    return 0


if __name__ == "__main__":
    sys.exit(main())
