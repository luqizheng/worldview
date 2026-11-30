#!/usr/bin/env python3
"""WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH — independent Python cross-check.

Second, independent implementation of the DESIGN-EXTENT r9 §8.3 p* derivation
(pure Python integers — no floats anywhere) compared against the C# tool's
computed values in fixtures/verification-results.json.

Scope: every fixture whose computation yields p_star_nearest / p_star_directed
plus the leading-digit law, re-derived here from scratch. Agreement between two
independent implementations is the "formula can be independently re-computed"
evidence required by the work package (§7 item 1).

Run:  python3 -I cross_check.py <path-to-derivation-fixtures.json> <path-to-verification-results.json>
Exit: 0 = full agreement; 1 = disagreement; 2 = usage error.
"""

import json
import re
import sys

TWO_POW_53 = 1 << 53
DEC_MAX_COEFF = (1 << 96) - 1
MAX_SCALE = 28

DECIMAL_RE = re.compile(r"^([+\-]?)(\d+)(?:\.(\d+))?(?:[eE]([+\-]?\d+))?$")


def parse_exact(text):
    """(coeff, scale) with value = coeff * 10**-scale; raises on illegal decimal."""
    m = DECIMAL_RE.match(text.strip())
    if not m:
        raise ValueError(f"unparseable: {text!r}")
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
        raise ValueError(f"scale_exceeds_28: {text!r}")
    if abs(coeff) > DEC_MAX_COEFF:
        raise ValueError(f"coefficient_overflow: {text!r}")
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


def main():
    if len(sys.argv) != 3:
        print(__doc__)
        return 2
    with open(sys.argv[1], encoding="utf-8") as fh:
        corpus = json.load(fh)
    with open(sys.argv[2], encoding="utf-8") as fh:
        csharp = json.load(fh)

    computed = {f["fixture_id"]: f for f in csharp["fixtures"]}
    checked = 0
    disagreements = []

    for fx in corpus["fixtures"]:
        fid = fx["fixture_id"]
        kind = fx["kind"]
        inp = fx.get("input", {})
        cs = computed.get(fid, {}).get("computed", {})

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

    # leading-digit law: independent full sweep
    viol = 0
    cases = 0
    for d in range(10, 1000):
        q = derive_q((d, 2))
        pn, pd = p_star(q, True), p_star(q, False)
        cases += 1
        if pd - pn != (1 if leading_digit(q) >= 5 else 0):
            viol += 1
    checked += 1
    cs_cases = computed.get("N3-M-803", {}).get("computed", {})
    if viol != cs_cases.get("violations") or cases != cs_cases.get("cases_checked"):
        disagreements.append(f"N3-M-803: py law sweep cases={cases} viol={viol} cs={cs_cases}")

    print(f"python cross-check: {checked} comparisons, {len(disagreements)} disagreements")
    for d in disagreements:
        print("DISAGREE:", d)
    return 1 if disagreements else 0


if __name__ == "__main__":
    sys.exit(main())
