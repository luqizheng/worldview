#!/usr/bin/env python3
"""WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01 — independent Python implementation + cross-check.

Second, fully independent implementation of the recorded N2/N3 product-decision path
(EXTENT-N2-N3-OPEN-DECISIONS.md, PRODUCT-DECISIONS-01), written from the decision
register and work-package text in pure Python integers — no floats anywhere:

    s (author input, legal System.Decimal, > 0)
    -> t = s/2 EXACT (5*nS * 10^-(sS+1)); must be a legal System.Decimal value. Carrier legality
       (scale <= 28) alone is NOT the legal t domain: the decision register (OD-N3-3) fixes it as
       NORMALIZED scale <= 27, because a t with normalized scale 28 has a coefficient not divisible
       by 10, so Q = t/10 lands at exact scale 29 and Gate Q1 rejects it (no gap above 10^-27).
    -> Q = t/10 exact rational; Gate Q1 (normalized scale <= 28, |coeff| <= 2^96-1)
    -> p* = min{p >= 0 : 2nQ*10^p >= 10^sQ}  (nearest, ties-to-even; Gate Q2 defensive)
    -> token = decimal-fixed/<p*>
    -> Extent adoption gate (REQUIRED for every successful adoption — SIGNOFF-01-FIX1 P1): the
       extent must be present, a JSON object, and carry four string edges that parse as legal
       System.Decimals; rectangle validity (MinX < MaxX AND MinY < MaxY, contract §5.1) is checked
       BEFORE M = max(|MinX|,|MaxX|,|MinY|,|MaxY|) and the exact gate
       t >= 10*u*M via nT*2^53*10^sM >= 10*|nM|*10^sT (equality accepts, fail-closed).
       Stable typed rejection codes: extent_missing / extent_invalid / extent_edge_missing /
       extent_edge_unparseable / extent_edge_empty / extent_edge_not_decimal_representable /
       extent_edge_cross_check_failed / extent_inverted / extent_degenerate /
       extent_capability_exceeded. Negative-magnitude, mixed-sign and zero-containing edges are
       legal — only strict Min<Max per axis is required.
       JSON type defenses (SIGNOFF-01-FIX2 R1): a NON-STRING s (null/number/boolean/object/array)
       is the typed rejection s_invalid — never an unhandled AttributeError from the string parser;
       an EXPLICIT null rounding_mode_token is a provided malformed value and rejects with
       rounding_mode_invalid (absence of the property keeps the V1 default ToEven behavior —
       dict.get() conflated the two pre-FIX2). Token grammar (SIGNOFF-01-FIX2 R2): the suffix
       digits must be ASCII '0'..'9' — str.isdigit()/int() accept Unicode decimal digits
       (Arabic-Indic ١, Fullwidth １, Devanagari २, Thai ๓, Bengali ০, Mathematical Bold 𝟏 …)
       that C# rejects; both implementations now share the identical ASCII rule.
    -> ToEven coordinate quantizer, token/rounding vocabularies, B3/B4' publication probes.

Comparisons performed (in this order, per work-package §5):
  (a) each Python-derived field vs the fixture's HAND-authored expected value;
  (b) each Python-derived field vs the C# tool's independently computed value
      (fixtures/product-signoff-results.json).
C# results are never used as Python's own answers: Python computes first from the raw
fixture inputs, then compares.

Usage:
  python -I product_cross_check.py <product-signoff-fixtures.json> <product-signoff-results.json> [--negative]
Exit: 0 = hand expectations and C# outputs fully confirmed; 1 = any disagreement /
      negative self-check failure; 2 = usage error.
"""

import json
import re
import sys
from math import gcd

TWO_POW_53 = 1 << 53
DEC_MAX_COEFF = (1 << 96) - 1
MAX_SCALE = 28
TOKEN_PREFIX = "decimal-fixed/"

DECIMAL_RE = re.compile(r"^([+\-]?)(\d+)(?:\.(\d+))?(?:[eE]([+\-]?\d+))?$")


# ---- exact decimal core (independent of the C# tool; same formal semantics) ----------------

def parse_exact(text):
    """(coeff, scale), value = coeff*10^-scale; raises ValueError with a C#-compatible code."""
    t = text.strip()
    m = DECIMAL_RE.match(t)
    if not m:
        raise ValueError("unparseable" if t else "empty")
    sign = -1 if m.group(1) == "-" else 1
    frac = m.group(3) or ""
    coeff = int(m.group(2) + frac)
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


def format_scaled(coeff, scale):
    digits = str(abs(coeff))
    if scale == 0:
        body = digits
    elif len(digits) > scale:
        body = digits[: len(digits) - scale] + "." + digits[len(digits) - scale :]
    else:
        body = "0." + "0" * (scale - len(digits)) + digits
    return ("-" + body) if coeff < 0 else body


# ---- product chain --------------------------------------------------------------------------

def half_of(s):
    """t = s/2 exact as (coeff, scale) normalized — value s/2 needs factor 5 over 10^(sS+1)."""
    return normalize(5 * s[0], s[1] + 1)


def is_legal_decimal(d):
    c, s = d
    return 0 <= s <= MAX_SCALE and abs(c) <= DEC_MAX_COEFF


def derive_q(t):
    """Q = t/10 exact + Gate Q1; raises ValueError('gate_q1_q_not_representable')."""
    if t[0] <= 0:
        raise ValueError("t_not_positive")
    q = normalize(t[0], t[1] + 1)
    if q[1] > MAX_SCALE or abs(q[0]) > DEC_MAX_COEFF:
        raise ValueError("gate_q1_q_not_representable")
    return q


def p_star_nearest(q, cap=40):
    c = 2 * q[0]
    rhs = 10 ** q[1]
    for p in range(cap + 1):
        if c * 10 ** p >= rhs:
            return p, c * 10 ** p == rhs
    return -1, False


def extent_gate(t, m):
    """t >= 10*u*M exactly: nT*2^53*10^sM >= 10*|nM|*10^sT. Returns (accept, reason, fraction)."""
    lhs = t[0] * TWO_POW_53 * 10 ** m[1]
    rhs = 10 * abs(m[0]) * 10 ** t[1]
    accept = lhs >= rhs
    if lhs == rhs:
        reason = "accept_at_exact_threshold"
    elif accept:
        reason = "accept"
    else:
        reason = "extent_capability_exceeded"
    num, den = 10 * abs(m[0]), TWO_POW_53 * 10 ** m[1]
    g = gcd(num, den)
    return accept, reason, f"{num // g}/{den // g}"


def max_abs_edge(edges):
    """M = max of the four ABSOLUTE edges — exact comparison of normalized magnitudes."""
    best = None
    for coeff, scale in edges:
        c, s = normalize(abs(coeff), scale)
        if best is None:
            best = (c, s)
            continue
        bc, bs = best
        shift = max(bs, s)
        if bc * 10 ** (shift - bs) < c * 10 ** (shift - s):
            best = (c, s)
    return best


def cmp_decimal(a, b):
    """Exact three-way compare of two (coeff, scale) decimal rationals — no floats."""
    ac, as_ = normalize(*a)
    bc, bs = normalize(*b)
    shift = max(as_, bs)
    lhs = ac * 10 ** (shift - as_)
    rhs = bc * 10 ** (shift - bs)
    return (lhs > rhs) - (lhs < rhs)


def validate_extent_and_max_edge(extent):
    """Extent structural validation + M, fail-closed (SIGNOFF-01-FIX1 P1).

    Deterministic order: edge presence -> edge value type -> typed decimal parse ->
    rectangle validity (MinX < MaxX AND MinY < MaxY; X axis examined first, so an X-axis
    fault takes precedence) -> M = max of the four absolute edges.
    Returns (edges_or_None, m_or_None, reject_code_or_None).
    """
    edges = []
    for k in ("min_x", "max_x", "min_y", "max_y"):
        if k not in extent:
            return None, None, "extent_edge_missing"
        v = extent[k]
        if not isinstance(v, str):
            return None, None, "extent_invalid"  # edge value type incorrect
        try:
            edges.append(parse_exact(v))
        except ValueError as e:
            code = str(e)
            return None, None, (f"extent_edge_{code}" if code in ("unparseable", "empty")
                                else "extent_edge_not_decimal_representable")
    if cmp_decimal(edges[0], edges[1]) == 0:
        return None, None, "extent_degenerate"  # zero width
    if cmp_decimal(edges[0], edges[1]) > 0:
        return None, None, "extent_inverted"    # MinX > MaxX
    if cmp_decimal(edges[2], edges[3]) == 0:
        return None, None, "extent_degenerate"  # zero height
    if cmp_decimal(edges[2], edges[3]) > 0:
        return None, None, "extent_inverted"    # MinY > MaxY
    return edges, max_abs_edge(edges), None


def quantize_to_even(x, p):
    """Coordinate quantization at decimal-fixed/p: nearest, ties-to-even on the retained
    integer (magnitude-based; sign reapplied; no negative zero). Returns (text, tie)."""
    xc, xs = normalize(*x)
    sign = -1 if xc < 0 else 1
    k = abs(xc)
    if xs <= p:
        retained = k * 10 ** (p - xs)
        tie = False
    else:
        div = 10 ** (xs - p)
        quotient, remainder = divmod(k, div)
        tie = 2 * remainder == div
        if 2 * remainder > div or (tie and quotient % 2 != 0):
            quotient += 1
        retained = quotient
    return format_scaled(sign * retained, p), tie


def b3_check(x, p):
    xc, xs = normalize(*x)
    if p < 0 or p > MAX_SCALE:
        return False, "p_out_of_range"
    if xs > p:
        return False, f"off_grid_scale_{xs}_gt_{p}"
    return (True, "representable") if abs(xc) * 10 ** (p - xs) <= DEC_MAX_COEFF else (False, "coefficient_exceeds_2pow96_minus_1")


def b4_check(x, p, q):
    xc, xs = normalize(*x)
    if xs > p:
        return False, f"off_grid_scale_{xs}_gt_{p}"
    n = abs(xc) * 10 ** (p - xs)
    lhs = n * 10 ** q[1]
    rhs = q[0] * TWO_POW_53 * 10 ** p
    if lhs == rhs:
        return True, "accept_at_exact_bound"
    return (True, "accept") if lhs < rhs else (False, "reject_beyond_capability_bound")


def is_valid_representation_token(token):
    """SIGNOFF-01-FIX2 R2: suffix digits must be ASCII '0'..'9'.

    str.isdigit() accepts Unicode decimal digits and int() parses them (int('١') == 1), so the
    pre-FIX2 check accepted e.g. decimal-fixed/١ (Arabic-Indic), decimal-fixed/１ (Fullwidth),
    decimal-fixed/২ (Devanagari), decimal-fixed/๓ (Thai), decimal-fixed/০ (Bengali zero) and
    decimal-fixed/𝟏 (Mathematical Bold) — diverging from the C# tool's per-character ASCII range
    check. The explicit code-point range check below is the single source of truth on both sides.
    """
    if not isinstance(token, str) or not token.startswith(TOKEN_PREFIX):
        return False
    suffix = token[len(TOKEN_PREFIX):]
    if not suffix or any(ch < "0" or ch > "9" for ch in suffix):
        return False
    if len(suffix) > 1 and suffix[0] == "0":
        return False
    return int(suffix) <= MAX_SCALE


# ---- fixture evaluation ----------------------------------------------------------------------

def evaluate(fx):
    """Independently compute every product-path field for one fixture from its raw inputs,
    then verify the fixture's hand-authored expectations (outcome included)."""
    comp, problems = _evaluate(fx)
    exp = fx.get("expected", {})
    hand_outcome = exp.get("outcome")
    if hand_outcome is not None and comp.get("outcome") != hand_outcome:
        problems.append(
            f"{fx['fixture_id']}: outcome: py {comp.get('outcome')!r} != hand {hand_outcome!r}")
    return comp, problems


def _evaluate(fx):
    """Independently compute every product-path field for one fixture from its raw inputs.

    Returns (computed_dict, list_of_hand_expectation_mismatches). C# results are NOT read.
    Probe-block keys are emitted only when the corresponding block exists in the input
    (mirroring the C# tool), so absent blocks stay absent on both sides.
    """
    inp = fx.get("input", {})
    exp = fx.get("expected", {})
    comp = {}
    problems = []

    def pin(key, value, hand):
        comp[key] = value
        if hand is not None and value != hand:
            problems.append(f"{fx['fixture_id']}: {key}: py {value!r} != hand {hand!r}")

    def pin_reject(reason):
        comp["outcome"] = "reject"
        comp["reject_reason"] = reason
        hand = exp.get("reject_reason")
        if hand is not None and reason != hand:
            problems.append(f"{fx['fixture_id']}: reject_reason: py {reason!r} != hand {hand!r}")

    def pin_s_variants():
        if "s_variants" in inp:
            pin("s_variant_reasons", s_variant_reasons(inp), exp.get("s_variant_reasons"))

    # rounding-mode vocabulary: only "ToEven" (OD-N3-1 product pin).
    # SIGNOFF-01-FIX2 R1: membership test, not .get() — an EXPLICIT null is a provided malformed
    # value and must reject (rounding_mode_invalid); pre-FIX2, dict.get() conflated explicit null
    # with an absent property and silently applied the default ToEven behavior. Number/boolean/
    # object/array values take the same typed rejection; any other STRING keeps the existing
    # vocabulary rejection rounding_mode_not_supported.
    if "rounding_mode_token" in inp:
        mode = inp["rounding_mode_token"]
        if not isinstance(mode, str):
            pin_reject("rounding_mode_invalid")
            return comp, problems
        if mode != "ToEven":
            pin_reject("rounding_mode_not_supported")
            return comp, problems

    # author input s (SIGNOFF-01-FIX2 R1): a non-string s (null/number/boolean/object/array) is
    # the typed rejection s_invalid — the pre-FIX2 code passed it straight into parse_exact,
    # whose .strip() raised an unhandled AttributeError (process crash on the null/number forms).
    if "s" not in inp:
        pin_reject("s_missing")
        pin_s_variants()
        return comp, problems
    if not isinstance(inp["s"], str):
        pin_reject("s_invalid")
        pin_s_variants()
        return comp, problems
    try:
        s = parse_exact(inp["s"])
    except ValueError as e:
        pin_reject(f"s_{e}")
        pin_s_variants()
        return comp, problems
    pin("s_text", format_scaled(*s), fx.get("expected", {}).get("s_text"))
    if s[0] <= 0:
        pin_reject("s_not_positive")
        pin_s_variants()
        return comp, problems

    # exact half carrier (OD-N2-3 / OD-N3-3)
    t = half_of(s)
    if not is_legal_decimal(t):
        pin_reject("t_half_not_decimal_representable")
        pin_s_variants()
        return comp, problems
    pin("t_text", format_scaled(*t), exp.get("t_text"))
    pin("t_normalized_scale", t[1], exp.get("t_normalized_scale"))

    # Q = t/10 + Gate Q1
    try:
        q = derive_q(t)
    except ValueError as e:
        pin_reject(str(e))
        return comp, problems

    # p* nearest/ToEven + defensive Gate Q2 + token
    p, exact = p_star_nearest(q)
    if p < 0 or p > MAX_SCALE:
        pin_reject("gate_q2_p_star_exceeds_decimal_scale")
        return comp, problems
    pin("q_text", format_scaled(*q), exp.get("q_text"))
    pin("q_scale", q[1], exp.get("q_scale"))
    pin("p_star", p, exp.get("p_star"))
    pin("b1_exact_boundary", exact, exp.get("b1_exact_boundary"))
    pin("token", f"{TOKEN_PREFIX}{p}", exp.get("token"))

    # Extent adoption capability gate (OD-N2-4 A) — REQUIRED for every successful adoption.
    # SIGNOFF-01-FIX1 P1: a missing/malformed Extent must never silently skip the gate
    # (the pre-review code left outcome=adopt when the property was absent — fail-open).
    if "extent" not in inp:
        pin_reject("extent_missing")
        return comp, problems
    extent = inp["extent"]
    if not isinstance(extent, dict):
        pin_reject("extent_invalid")  # null / array / string / number extent
        return comp, problems
    edges, m, extent_reject = validate_extent_and_max_edge(extent)
    if extent_reject is not None:
        pin_reject(extent_reject)
        return comp, problems
    accept, reason, fraction = extent_gate(t, m)
    pin("extent_m_text", format_scaled(*m), exp.get("extent_m_text"))
    pin("extent_gate", "accept" if accept else "reject", exp.get("extent_gate"))
    pin("extent_gate_reason", reason, exp.get("extent_gate_reason"))
    pin("extent_threshold_fraction", fraction, exp.get("extent_threshold_fraction"))
    if not accept:
        pin_reject("extent_capability_exceeded")
        return comp, problems
    comp["outcome"] = "adopt"  # only after a fully valid Extent passes the exact gate

    # probe vectors — only for blocks the fixture actually carries
    pin_s_variants()
    if "token_probes" in inp:
        pin("token_probe_results",
            ["accept" if is_valid_representation_token(pr.get("token")) else "reject"
             for pr in inp["token_probes"]],
            exp.get("token_probe_results"))
    if "rounding_probes" in inp:
        pin("rounding_probe_results",
            ["accept" if pr.get("mode") == "ToEven" else "reject" for pr in inp["rounding_probes"]],
            exp.get("rounding_probe_results"))
    if "tie_probes" in inp:
        tq, tf = [], []
        for pr in inp["tie_probes"]:
            text, tie = quantize_to_even(parse_exact(pr["x"]), p)
            tq.append(text)
            tf.append(tie)
        pin("tie_quantized", tq, exp.get("tie_quantized"))
        pin("tie_flags", tf, exp.get("tie_flags"))
    if "publication_probes" in inp:
        pres, prs = [], []
        for pr in inp["publication_probes"]:
            x = parse_exact(pr["x"])
            ok3, why3 = b3_check(x, p)
            if not ok3:
                pres.append("not_publishable")
                prs.append(why3)
                continue
            ok4, why4 = b4_check(x, p, q)
            pres.append("publishable" if ok4 else "not_publishable")
            prs.append(why4)
        pin("publication_results", pres, exp.get("publication_results"))
        pin("publication_reasons", prs, exp.get("publication_reasons"))
    return comp, problems


def s_variant_reasons(inp):
    """Per-variant stable typed reasons (SIGN-NEG-007); SIGNOFF-01-FIX2 R1 adds the s_invalid
    type guard so a non-string variant value cannot raise out of the string parser."""
    out = []
    for v in inp.get("s_variants", []):
        if "s" not in v:
            out.append("s_missing")
            continue
        val = v["s"]
        if not isinstance(val, str):
            out.append("s_invalid")
            continue
        try:
            s = parse_exact(val)
            out.append("s_not_positive" if s[0] <= 0 else "valid")
        except ValueError as e:
            out.append(f"s_{e}")
    return out


# ---- cross-validation against the C# tool ----------------------------------------------------

CROSS_KEYS = [
    "outcome", "reject_reason", "s_text", "t_text", "t_normalized_scale", "q_text", "q_scale",
    "p_star", "b1_exact_boundary", "token", "extent_m_text", "extent_gate", "extent_gate_reason",
    "extent_threshold_fraction", "s_variant_reasons", "token_probe_results",
    "rounding_probe_results", "tie_quantized", "tie_flags", "publication_results",
    "publication_reasons",
]


def compare_with_csharp(fx, py_comp, cs_entry):
    fid = fx["fixture_id"]
    problems = []
    if cs_entry is None:
        problems.append(f"{fid}: no C# result entry")
        return problems
    if cs_entry.get("pass") is not True:
        problems.append(f"{fid}: C# tool reported the fixture as FAIL")
    cs = cs_entry.get("computed", {})
    for key in CROSS_KEYS:
        if key in py_comp:
            if key not in cs:
                problems.append(f"{fid}: {key}: py has it, C# computed does not")
            elif py_comp[key] != cs[key]:
                problems.append(f"{fid}: {key}: py {py_comp[key]!r} != cs {cs[key]!r}")
        elif key in cs and key not in ("reject_reason",):
            # C# emitted a field Python considers undefined for this input shape
            if cs[key] is not None:
                problems.append(f"{fid}: {key}: C# emitted {cs[key]!r}, Python emits nothing")
    return problems


def main():
    args = [a for a in sys.argv[1:] if a != "--negative"]
    negative = "--negative" in sys.argv[1:]
    if len(args) != 2:
        print(__doc__)
        return 2
    with open(args[0], encoding="utf-8") as fh:
        corpus = json.load(fh)
    with open(args[1], encoding="utf-8") as fh:
        csharp = json.load(fh)
    cs_by_id = {f["fixture_id"]: f for f in csharp["fixtures"]}

    hand_total = 0
    cross_total = 0
    problems = []
    evaluated = []
    for fx in corpus["fixtures"]:
        comp, hand_bad = evaluate(fx)
        evaluated.append((fx, comp))
        hand_total += 1
        problems.extend(hand_bad)
        problems.extend(compare_with_csharp(fx, comp, cs_by_id.get(fx["fixture_id"])))
        cross_total += 1

    print(f"python product cross-check: {hand_total} fixtures re-derived from raw inputs; "
          f"{cross_total} C# cross-comparisons; {len(problems)} problems")
    for p in problems:
        print("PROBLEM:", p)
    if problems:
        return 1

    if negative:
        # failure-behavior evidence: corrupt hand expectations in memory; the very same
        # comparison machinery must catch every corruption.
        def mutate(fid, fn):
            mutated = json.loads(json.dumps(corpus))
            target = next(f for f in mutated["fixtures"] if f["fixture_id"] == fid)
            fn(target)
            detected = False
            for fx in mutated["fixtures"]:
                if fx["fixture_id"] == fid:
                    _, bad = evaluate(fx)
                    detected = bool(bad)
            return detected

        neg_failures = []
        for label, fid, fn in (
            ("neg-t", "SIGN-003", lambda fx: fx["expected"].__setitem__("t_text", "0.2")),
            ("neg-token", "SIGN-004", lambda fx: fx["expected"].__setitem__("token", "decimal-fixed/3")),
            ("neg-extent-flip", "SIGN-EXT-001", lambda fx: fx["expected"].__setitem__("extent_gate", "reject")),
            ("neg-reject-code", "SIGN-NEG-005",
             lambda fx: fx["expected"].__setitem__("reject_reason", "gate_q2_p_star_exceeds_decimal_scale")),
            # SIGNOFF-01-FIX1: deleting the extent from a legal adoption fixture must be detected
            # (the fixed evaluator rejects with extent_missing; the pre-review evaluator stayed adopt).
            ("neg-extent-removed", "SIGN-EXT-003", lambda fx: fx["input"].pop("extent")),
            # SIGNOFF-01-FIX2 R1: JSON type defenses must fire. neg-s-type-null — a null s is the
            # typed rejection s_invalid (pre-FIX2: AttributeError out of parse_exact's .strip()).
            # neg-rounding-null — an EXPLICIT null rounding_mode_token must reject
            # (rounding_mode_invalid); the pre-FIX2 dict.get() conflated it with an absent property
            # and stayed adopt, so this mutation was undetected before the fix.
            ("neg-s-type-null", "SIGN-EXT-003", lambda fx: fx["input"].__setitem__("s", None)),
            ("neg-rounding-null", "SIGN-EXT-005",
             lambda fx: fx["input"].__setitem__("rounding_mode_token", None)),
            # SIGNOFF-01-FIX2 R2: a Unicode-digit token probe expecting acceptance must be caught —
            # the pre-FIX2 isdigit()/int() evaluator ACCEPTED decimal-fixed/１, so the corrupted
            # expectation went undetected; the ASCII-strict evaluator computes reject for it.
            ("neg-unicode-token", "SIGN-TOKEN-001",
             lambda fx: fx["input"]["token_probes"].append({"token": "decimal-fixed/１", "expected": "accept"})),
        ):
            if mutate(fid, fn):
                print(f"negative [{label}]: corruption detected at {fid}")
            else:
                neg_failures.append(label)
        if neg_failures:
            print("NEGATIVE CHECK FAILED: corruption NOT detected for:", ", ".join(neg_failures))
            return 1

    return 0


if __name__ == "__main__":
    sys.exit(main())
