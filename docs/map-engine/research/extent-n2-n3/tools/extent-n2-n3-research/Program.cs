// WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH + WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01 — research tools.
// RESEARCH ONLY: no value computed here is adopted into production (work-package §6).
// Every decision is exact System.Numerics.BigInteger integer arithmetic over (coefficient, scale)
// decimal pairs, mirroring DESIGN-EXTENT r9 §8.3 (steps 1–2, B3, B4′).
// System.Decimal appears ONLY as a cross-check oracle (parse agreement + value equality),
// never inside a decision. Math.Log10 / any floating-point helper: absent by construction.
// SIGNOFF-01 adds the independent product-decision path (kind "product-signoff", corpus
// fixtures/product-signoff-fixtures.json): author input s → exact half t=s/2 → Q=t/10
// (Gate Q1) → p* nearest/ToEven (Gate Q2) → token decimal-fixed/<p*>, plus the Extent
// adoption capability gate t ≥ 10·u·M (u=2^-53, equality accepts, fail-closed),
// the ToEven coordinate quantizer, the token/rounding vocabularies and publication probes.
// The research corpus (derivation-fixtures.json) and its expectations are untouched.
// SIGNOFF-01-FIX2 (PR #59 second independent review, three P2): R1 — JSON type checks before
// string parsing on the product path (s / rounding_mode_token / s_variants / token+rounding
// probes) yield stable typed rejections (s_invalid / rounding_mode_invalid) instead of unhandled
// exceptions; explicit rounding_mode_token null is NOT treated as absent. R2 — the token grammar
// is strict ASCII [0-9] on both implementations (Python str.isdigit/int() accepted Unicode
// decimal digits C# rejected). The research corpus paths are semantically untouched.

using System.Globalization;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace ExtentN2N3Research;

internal static class Program
{
    // ---- fixed constants (exact) --------------------------------------------------------------
    private const string DecMaxCoeffText = "79228162514264337593543950335"; // 2^96 − 1
    private static readonly BigInteger DecMaxCoeff = BigInteger.Parse(DecMaxCoeffText, CultureInfo.InvariantCulture);
    private const int MaxScale = 28; // System.Decimal maximum scale
    private static readonly BigInteger TwoPow53 = BigInteger.Pow(2, 53);

    private static int _failures;
    private static int _contractVectorFailures;

    private sealed record Fixt(JsonElement Elm);

    private static int Main(string[] args)
    {
        var fixturesPath = args.Length > 0 ? args[0]
            : FindDefault("fixtures", "derivation-fixtures.json");
        var outputDir = args.Length > 1 ? args[1]
            : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(fixturesPath)!, "..", "fixtures"));
        // optional results-file name so the research corpus and the product corpus can be run
        // by the same binary without overwriting each other's evidence snapshots
        var resultsFileName = args.Length > 2 ? args[2] : "verification-results.json";

        Console.WriteLine($"WP-DESIGN-EXTENT-N2-N3-FIXTURE-RESEARCH tool");
        Console.WriteLine($"fixtures : {Path.GetFullPath(fixturesPath)}");
        Console.WriteLine($"output   : {Path.GetFullPath(outputDir)}");
        Console.WriteLine($"runtime  : .NET {Environment.Version}, {RuntimeInformation.OSDescription}, " +
                          $"64-bit={Environment.Is64BitProcess}");
        Console.WriteLine();

        var json = File.ReadAllText(fixturesPath, new UTF8Encoding(false));
        using var doc = JsonDocument.Parse(json);
        var fixtures = doc.RootElement.GetProperty("fixtures");

        var results = new List<Dictionary<string, object?>>();
        foreach (var f in fixtures.EnumerateArray())
        {
            var id = f.GetProperty("fixture_id").GetString()!;
            var kind = f.GetProperty("kind").GetString()!;
            var category = f.GetProperty("category").GetString()!;
            var (computed, mismatches) = RunFixture(id, kind, f);
            var pass = mismatches.Count == 0;
            if (!pass) { _failures++; if (id.StartsWith("CV", StringComparison.Ordinal)) _contractVectorFailures++; }
            results.Add(new Dictionary<string, object?>
            {
                ["fixture_id"] = id,
                ["kind"] = kind,
                ["category"] = category,
                ["pass"] = pass,
                ["computed"] = computed,
                ["mismatches"] = mismatches,
            });
            Console.WriteLine($"{(pass ? "PASS" : "FAIL")}  {id,-12} {category}");
            foreach (var m in mismatches) Console.WriteLine($"      mismatch: {m}");
        }

        Directory.CreateDirectory(outputDir);
        var resultsPath = Path.Combine(outputDir, resultsFileName);
        File.WriteAllText(resultsPath, JsonSerializer.Serialize(new Dictionary<string, object?>
        {
            ["tool"] = "extent-n2-n3-research (exact BigInteger; no floating point in decisions)",
            ["environment"] = $".NET {Environment.Version} | {RuntimeInformation.OSDescription} | 64-bit={Environment.Is64BitProcess}",
            ["fixtures"] = results,
        }, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));

        Console.WriteLine();
        Console.WriteLine($"total: {results.Count}  pass: {results.Count - _failures}  fail: {_failures}  " +
                          $"contract-vector failures: {_contractVectorFailures}");
        Console.WriteLine($"results written: {resultsPath}");

        if (_contractVectorFailures > 0)
        {
            Console.WriteLine("FATAL: the tool disagrees with a contract-pinned vector — the implementation, " +
                              "not the research conclusion, must be investigated first.");
            return 2;
        }
        return _failures == 0 ? 0 : 1;
    }

    private static string FindDefault(string dirName, string fileName)
    {
        // resolve <repo>/docs/map-engine/research/extent-n2-n3/{dirName}/{fileName} relative to the exe
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 8 && dir is not null; i++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, dirName, fileName);
            if (File.Exists(candidate)) return candidate;
        }
        throw new FileNotFoundException($"fixtures file not found: {fileName}");
    }

    // =========================================================================================
    // exact decimal core
    // =========================================================================================

    internal readonly record struct Dec(BigInteger Coeff, int Scale) // value = Coeff × 10^−Scale
    {
        public bool IsLegalDecimal => Scale >= 0 && Scale <= MaxScale && BigInteger.Abs(Coeff) <= DecMaxCoeff;
        public Dec Normalized()
        {
            var (c, s) = (Coeff, Scale);
            while (s > 0 && c % 10 == 0) { c /= 10; s--; }
            return new Dec(c, s);
        }
        public int LeadingDigit()
        {
            var a = BigInteger.Abs(Normalized().Coeff);
            return a.IsZero ? 0 : a.ToString()[0] - '0';
        }
    }

    private static readonly Regex DecimalRegex =
        new(@"^([+\-]?)(\d+)(?:\.(\d+))?(?:[eE]([+\-]?\d+))?$", RegexOptions.Compiled);

    private static (Dec? value, string? error) ParseExact(string text, bool enforceDecimalLegality = true)
    {
        var t = text.Trim();
        if (t.Length == 0) return (null, "empty");
        var m = DecimalRegex.Match(t);
        if (!m.Success) return (null, "unparseable");
        var sign = m.Groups[1].Value == "-" ? -1 : 1;
        var intPart = m.Groups[2].Value;
        var fracPart = m.Groups[3].Value;
        var digits = intPart + fracPart;
        var coeff = BigInteger.Parse(digits.Length == 0 ? "0" : digits, CultureInfo.InvariantCulture);
        var scale = fracPart.Length;
        if (m.Groups[4].Success)
        {
            var e = int.Parse(m.Groups[4].Value, CultureInfo.InvariantCulture);
            if (e >= 0)
            {
                if (scale >= e) scale -= e;
                else coeff *= BigInteger.Pow(10, e);
            }
            else scale += -e;
        }
        coeff *= sign;
        if (!enforceDecimalLegality) return (new Dec(coeff, scale), null); // synthetic rational inputs only (CV-12)
        if (scale > MaxScale) return (null, "scale_exceeds_28");
        if (scale < 0) return (null, "negative_scale");
        if (BigInteger.Abs(coeff) > DecMaxCoeff) return (null, "coefficient_overflow");
        return (new Dec(coeff, scale), null);
    }

    private static string Format(Dec d)
    {
        var neg = d.Coeff < 0;
        var digits = BigInteger.Abs(d.Coeff).ToString(CultureInfo.InvariantCulture);
        string body;
        if (d.Scale == 0) body = digits;
        else if (digits.Length > d.Scale) body = digits[..^d.Scale] + "." + digits[^d.Scale..];
        else body = "0." + new string('0', d.Scale - digits.Length) + digits;
        return neg ? "-" + body : body;
    }

    /// exact three-way compare of two decimal rationals (no System.Decimal, no float)
    private static int Cmp(Dec a, Dec b)
    {
        a = a.Normalized(); b = b.Normalized();
        var s = Math.Max(a.Scale, b.Scale);
        var lhs = a.Coeff * BigInteger.Pow(10, s - a.Scale);
        var rhs = b.Coeff * BigInteger.Pow(10, s - b.Scale);
        return lhs.CompareTo(rhs);
    }

    /// exact System.Decimal cross-check oracle: parse agreement + value equality
    private static string? CrossCheckDecimal(string originalText, Dec parsed)
    {
        decimal viaNet;
        try { viaNet = decimal.Parse(originalText, NumberStyles.Float, CultureInfo.InvariantCulture); }
        catch (Exception ex) { return parsed.IsLegalDecimal ? $"oracle disagreement: .NET rejected ({ex.GetType().Name}) but local parse accepted" : null; }
        if (!parsed.IsLegalDecimal) return "oracle disagreement: .NET accepted but local parse rejected";
        decimal viaCanonical;
        try { viaCanonical = decimal.Parse(Format(parsed), NumberStyles.Float, CultureInfo.InvariantCulture); }
        catch (Exception ex) { return $"oracle disagreement: canonical re-parse failed ({ex.GetType().Name})"; }
        return viaCanonical == viaNet ? null : $"oracle disagreement: values differ ({viaCanonical} vs {viaNet})";
    }

    // =========================================================================================
    // DESIGN-EXTENT §8.3 derivation model
    // =========================================================================================

    private const string GateQ1Scale = "gate_q1_q_not_representable";
    private const string GateQ2Scale = "gate_q2_p_star_exceeds_decimal_scale";

    private static (Dec? q, string? reject) DeriveQ(Dec t)
    {
        if (t.Coeff <= 0) return (null, "t_not_positive");
        if (!t.IsLegalDecimal) return (null, "t_not_decimal_representable");
        // Step 1: Q = t/10 = (nT, sT + 1) as an exact rational, then normalize (§8.3 step 1)
        var qExact = new Dec(t.Coeff, t.Scale + 1).Normalized();
        // Gate Q1 (r5): sQ ≤ 28 ∧ |nQ| ≤ 2^96 − 1 — no truncation, no saturation
        if (qExact.Scale > MaxScale || BigInteger.Abs(qExact.Coeff) > DecMaxCoeff)
            return (null, GateQ1Scale);
        return (qExact, null);
    }

    /// Step 2 (§8.3): p* = min{ p ≥ 0 : c·10^p ≥ 10^sQ }, c = 2nQ (nearest) | nQ (directed).
    /// Returns p*, whether the winning comparison is EXACT equality (B1-class boundary),
    /// and whether Gate Q2 (p* ≤ 28) would reject.
    private static (int pStar, bool exactAtP, bool gateQ2Rejects) PStar(Dec qNorm, bool nearest, int cap = 40)
    {
        var c = nearest ? 2 * qNorm.Coeff : qNorm.Coeff;
        var rhs = BigInteger.Pow(10, qNorm.Scale);
        for (var p = 0; p <= cap; p++)
        {
            var lhs = c * BigInteger.Pow(10, p);
            if (lhs >= rhs) return (p, lhs == rhs, p > MaxScale);
        }
        return (-1, false, true); // unreachable for Gate-Q1-admissible Q (theorem §17.2.2) — defensive
    }

    /// B3 (§8.3): x representable at decimal-fixed/p ⇔ normalized scale ≤ p ∧ |n|·10^(p−s) ≤ 2^96−1
    private static (bool ok, string why) B3Check(Dec x, int p)
    {
        if (p < 0 || p > MaxScale) return (false, "p_out_of_range");
        var xn = x.Normalized();
        if (xn.Scale > p) return (false, $"off_grid_scale_{xn.Scale}_gt_{p}");
        var k = BigInteger.Abs(xn.Coeff) * BigInteger.Pow(10, p - xn.Scale);
        return k <= DecMaxCoeff ? (true, "representable") : (false, "coefficient_exceeds_2pow96_minus_1");
    }

    /// B4′ (§8.3, r5): accept ⇔ |nX|·10^(p−sX)·10^sQ ≤ nQ·2^53·10^p — exact, equality accepts
    private static (bool accept, string why) B4Check(Dec x, int p, Dec qNorm)
    {
        var xn = x.Normalized();
        if (xn.Scale > p) return (false, $"off_grid_scale_{xn.Scale}_gt_{p}");
        var n = BigInteger.Abs(xn.Coeff) * BigInteger.Pow(10, p - xn.Scale);
        var lhs = n * BigInteger.Pow(10, qNorm.Scale);
        var rhs = qNorm.Coeff * TwoPow53 * BigInteger.Pow(10, p);
        return lhs <= rhs ? (true, lhs == rhs ? "accept_at_exact_bound" : "accept") : (false, "reject_beyond_capability_bound");
    }

    /// Feasibility of a declared extent under a profile (research result — NOT a contract rule):
    /// every p-grid coordinate with |x| ≤ M is publishable ⇔ u·M ≤ Q ⇔ M ≤ Q·2^53.
    /// Exact integer form: nM·10^sQ ≤ nQ·2^53·10^sM (equality accepts).
    private static bool ExtentFeasibleB4(Dec m, Dec qNorm) =>
        BigInteger.Abs(m.Normalized().Coeff) * BigInteger.Pow(10, qNorm.Normalized().Scale)
            <= qNorm.Normalized().Coeff * TwoPow53 * BigInteger.Pow(10, m.Normalized().Scale);

    /// B3 at the extent edge: M ≤ M_max(p) = (2^96−1)·10^−p ⇔ nM·10^p ≤ (2^96−1)·10^sM
    private static bool ExtentFeasibleB3(Dec m, int p)
    {
        var mn = m.Normalized();
        return BigInteger.Abs(mn.Coeff) * BigInteger.Pow(10, Math.Max(0, p)) // p ≥ 0 always here
               * BigInteger.Pow(10, 0)
               <= DecMaxCoeff * BigInteger.Pow(10, mn.Scale)
            && p <= MaxScale;
    }

    /// t floor implied by B4′ at the extent edge: 10·u·M = (10·|nM|) / (2^53·10^sM), reduced
    private static string TFloorFraction(Dec m)
    {
        var mn = m.Normalized();
        var num = BigInteger.Abs(10 * mn.Coeff);
        var den = TwoPow53 * BigInteger.Pow(10, mn.Scale);
        var g = BigInteger.GreatestCommonDivisor(num, den);
        return $"{num / g}/{den / g}";
    }

    private static Dec MaxEdgeMagnitudeValid(JsonElement extent)
    {
        Dec? best = null;
        foreach (var name in new[] { "min_x", "max_x", "min_y", "max_y" })
        {
            var (v, err) = ParseExact(extent.GetProperty(name).GetString()!);
            if (err is not null) throw new InvalidDataException($"bad edge {name}: {err}");
            var mag = new Dec(BigInteger.Abs(v!.Value.Coeff), v.Value.Scale); // magnitude as a non-negative rational
            if (best is null || Cmp(mag, best.Value) > 0) best = mag;
        }
        return best!.Value;
    }

    // =========================================================================================
    // fixture execution
    // =========================================================================================

    private static (Dictionary<string, object?> computed, List<string> mismatches) RunFixture(
        string id, string kind, JsonElement f)
    {
        var computed = new Dictionary<string, object?>();
        var mismatches = new List<string>();
        var expected = f.TryGetProperty("expected", out var expEl) ? expEl : default;

        switch (kind)
        {
            case "derivation": RunDerivation(f, computed); break;
            case "extent-validity": RunExtentValidity(f, computed); break;
            case "b4-probe": RunB4Probe(f, mismatches, computed); break;
            case "b3-probe": RunB3Probe(f, mismatches, computed); break;
            case "scale-invariance": RunScaleInvariance(f, computed); break;
            case "stability": RunStability(f, computed); break;
            case "sweep-monotonicity": RunSweep(f, expected, computed); break;
            case "leading-digit-law": RunLeadingDigitLaw(f, computed); break;
            case "level-classification": RunLevelClassification(f, computed); break;
            case "product-signoff": RunProductSignoff(f, mismatches, computed); break;
            default: computed["outcome"] = $"unknown_kind:{kind}"; break;
        }

        if (expected.ValueKind is JsonValueKind.Object)
        {
            foreach (var prop in expected.EnumerateObject())
            {
                var key = prop.Name;
                if (key is "finding" or "candidate") continue; // informational
                // anchor objects are pre-compared inside the sweep handler: compare the *_ok boolean
                if (prop.Value.ValueKind == JsonValueKind.Object && computed.TryGetValue(key + "_ok", out var okVal))
                {
                    if (!JsonEq(JsonDocument.Parse("true").RootElement.Clone(), okVal))
                        mismatches.Add($"{key}: {computed[key]}");
                    continue;
                }
                if (!computed.TryGetValue(key, out var actual))
                { mismatches.Add($"{key}: expected {JsonVal(prop.Value)} but tool produced nothing"); continue; }
                if (!JsonEq(prop.Value, actual))
                    mismatches.Add($"{key}: expected {JsonVal(prop.Value)} got {actual}");
            }
        }
        return (computed, mismatches);
    }

    private static void RunDerivation(JsonElement f, Dictionary<string, object?> computed)
    {
        var input = f.GetProperty("input");
        var rounding = input.TryGetProperty("rounding", out var r) ? r.GetString() : "both";
        var hasExtent = input.TryGetProperty("extent", out var extentEl);

        // s is NOT a derivation input (§8.3) — only the profile validator's positivity rule applies.
        if (input.TryGetProperty("s", out var sEl))
        {
            var (sv, serr) = ParseExact(sEl.GetString()!);
            if (serr is not null) { computed["outcome"] = "reject"; computed["reject_reason"] = $"s_{serr}"; return; }
            if (sv!.Value.Coeff <= 0)
            {
                computed["outcome"] = "reject";
                computed["reject_reason"] = "s_not_positive";
                // derivation continues below to prove s does not influence p*
            }
        }

        // rounding-mode vocabulary (§8.3 grouping + System.MidpointRounding closed set)
        if (input.TryGetProperty("rounding_mode_token", out var tokenEl))
        {
            var token = tokenEl.GetString();
            var mapped = token switch
            {
                "ToEven" or "AwayFromZero" => "nearest",
                "ToZero" or "ToPositiveInfinity" or "ToNegativeInfinity" => "directed",
                _ => null,
            };
            if (mapped is null)
            { computed["outcome"] = "reject"; computed["reject_reason"] = "unknown_rounding_mode"; return; }
            rounding = mapped;
        }

        Dec t;
        if (input.TryGetProperty("synthetic_direct_q", out var sq))
        {
            // SYNTHETIC MATHEMATICAL TEST (NUM-1 B / §17.2.2): the direct-Q input deliberately
            // bypasses Gate Q1, so Decimal legality is not enforced on the input itself.
            var (qv, qerr) = ParseExact(sq.GetString()!, enforceDecimalLegality: false);
            if (qerr is not null) { computed["outcome"] = "reject"; computed["reject_reason"] = $"synthetic_q_{qerr}"; return; }
            computed["outcome"] = "derive";
            FinishFromQ(qv!.Value.Normalized(), rounding, computed);
            return;
        }

        var (tv, terr) = ParseExact(input.GetProperty("t").GetString()!);
        if (terr is not null) { computed["outcome"] = "reject"; computed["reject_reason"] = $"t_{terr}"; return; }
        t = tv!.Value;
        var cc = CrossCheckDecimal(input.GetProperty("t").GetString()!, t);
        if (cc is not null) { computed["outcome"] = "cross_check_failed"; computed["detail"] = cc; return; }

        if (t.Coeff <= 0) { computed["outcome"] = "reject"; computed["reject_reason"] = "t_not_positive"; return; }

        var (q, qrej) = DeriveQ(t);
        if (q is null) { computed["outcome"] = "reject"; computed["reject_reason"] = qrej; return; }

        computed["outcome"] = computed.ContainsKey("outcome") ? computed["outcome"] : "derive";
        FinishFromQ(q.Value, rounding, computed);

        if (hasExtent)
        {
            var m = MaxEdgeMagnitudeValid(extentEl);
            var pn = (int)computed["p_star_nearest"]!;
            computed["extent_feasible"] = ExtentFeasibleB4(m, q.Value);
            computed["b3_holds_at_p_star"] = ExtentFeasibleB3(m, pn);
            computed["extent_edge_magnitude_fraction"] = $"{BigInteger.Abs(m.Normalized().Coeff)}/" + BigInteger.Pow(10, m.Normalized().Scale);
            computed["b4_floor_fraction"] = TFloorFraction(m);
        }
    }

    private static void FinishFromQ(Dec qNorm, string? rounding, Dictionary<string, object?> computed)
    {
        computed["q_text"] = Format(qNorm);
        computed["q_leading_digit"] = qNorm.LeadingDigit();
        if (rounding is "both" or "nearest")
        {
            var (pn, pExactN, q2n) = PStar(qNorm, nearest: true);
            computed["p_star_nearest"] = pn;
            computed["b1_exact_boundary"] = pExactN; // B1: 2nQ·10^p* == 10^sQ exactly (contract §8.3 B1)
            if (q2n) computed["gate_q2_rejects"] = true;
            computed["e_q_nearest_text"] = Format(new Dec(5, pn + 1)); // 10^-p*/2 exact rational text
        }
        if (rounding is "both" or "directed")
        {
            var (pd, pExactD, q2d) = PStar(qNorm, nearest: false);
            computed["p_star_directed"] = pd;
            computed["directed_exact_boundary"] = pExactD;
            if (q2d) computed["gate_q2_rejects"] = true;
            computed["e_q_directed_text"] = Format(new Dec(1, pd));
        }
        // FIX1 (R5-F1 segmented law): classify the nearest/directed relation whenever both modes
        // were derived. The classification itself is machine-checked — anything outside the three
        // lawful segments is labeled R5_LAW_VIOLATION and fails the fixture when pinned in `expected`.
        if (computed.ContainsKey("p_star_nearest") && computed.ContainsKey("p_star_directed"))
            computed["r5_relation"] = ClassifyR5(qNorm, (int)computed["p_star_nearest"]!, (int)computed["p_star_directed"]!, (int)computed["q_leading_digit"]!);
    }

    /// R5-F1 (FIX1): segmented nearest/directed law.
    /// Q ≥ 1 ⇔ nQ ≥ 10^sQ ⇒ p*_nearest = p*_directed = 0 (leading digit is irrelevant in this segment).
    /// 0 < Q < 1 ⇒ directed = nearest + 1 iff the leading digit of Q is ≥ 5, else equal.
    private static string ClassifyR5(Dec qNorm, int pn, int pd, int leadingDigit)
    {
        var diff = pd - pn;
        var qBelowOne = qNorm.Coeff < BigInteger.Pow(10, qNorm.Scale); // Q < 1 ⇔ nQ < 10^sQ
        return (diff, pd) switch
        {
            (0, 0) => "both_zero_q_ge_1",
            (1, _) when qBelowOne && leadingDigit >= 5 => "directed_plus_1_q_below_1_d_ge_5",
            (0, _) when qBelowOne && leadingDigit <= 4 => "equal_q_below_1_d_le_4",
            _ => "R5_LAW_VIOLATION",
        };
    }

    private static void RunExtentValidity(JsonElement f, Dictionary<string, object?> computed)
    {
        var extent = f.GetProperty("input").GetProperty("extent");
        foreach (var name in new[] { "min_x", "min_y", "max_x", "max_y" })
        {
            if (!extent.TryGetProperty(name, out var edgeEl))
            { computed["outcome"] = "reject"; computed["reject_reason"] = "extent_field_missing"; return; }
            var text = edgeEl.GetString()!;
            var (v, err) = ParseExact(text);
            if (err is "unparseable" or "empty")
            { computed["outcome"] = "reject"; computed["reject_reason"] = "edge_unparseable"; return; }
            if (err is not null)
            { computed["outcome"] = "reject"; computed["reject_reason"] = "edge_not_decimal_representable"; return; }
            var cc = CrossCheckDecimal(text, v!.Value);
            if (cc is not null) { computed["outcome"] = "cross_check_failed"; computed["detail"] = cc; return; }
        }
        var minX = ParseExact(extent.GetProperty("min_x").GetString()!).value!.Value;
        var maxX = ParseExact(extent.GetProperty("max_x").GetString()!).value!.Value;
        var minY = ParseExact(extent.GetProperty("min_y").GetString()!).value!.Value;
        var maxY = ParseExact(extent.GetProperty("max_y").GetString()!).value!.Value;
        var cx = Cmp(minX, maxX);
        if (cx == 0) { computed["outcome"] = "reject"; computed["reject_reason"] = "degenerate_minx_equals_maxx"; return; }
        if (cx > 0) { computed["outcome"] = "reject"; computed["reject_reason"] = "minx_greater_than_maxx"; return; }
        var cy = Cmp(minY, maxY);
        if (cy == 0) { computed["outcome"] = "reject"; computed["reject_reason"] = "degenerate_miny_equals_maxy"; return; }
        if (cy > 0) { computed["outcome"] = "reject"; computed["reject_reason"] = "miny_greater_than_maxy"; return; }
        computed["outcome"] = "valid";
    }

    // FIX1 §4.2: a probe harness must fail the fixture when any probe disagrees with its
    // expected annotation. Probe result vocabulary: "accept" | "reject" — a probe input that is
    // not a legal decimal cannot be representable at any p, so it is a reject with a
    // parse_error:<code> reason (FIX1: previously the raw parse-error string was compared against
    // the expected "reject", producing permanent mismatches that the generic comparator ignored).
    private static void RunB4Probe(JsonElement f, List<string> mismatches, Dictionary<string, object?> computed)
    {
        var input = f.GetProperty("input");
        var (tv, terr) = ParseExact(input.GetProperty("t").GetString()!);
        if (terr is not null) { computed["outcome"] = "reject"; computed["reject_reason"] = $"t_{terr}"; return; }
        var (q, qrej) = DeriveQ(tv!.Value);
        if (q is null) { computed["outcome"] = "reject"; computed["reject_reason"] = qrej; return; }
        var p = input.GetProperty("p").GetInt32();
        var probes = new List<string>();
        var results = new List<object?>();
        var reasons = new List<object?>();
        foreach (var probe in input.GetProperty("probes").EnumerateArray())
        {
            var xText = probe.GetProperty("x").GetString()!;
            var (xv, xerr) = ParseExact(xText);
            string res; string reason;
            if (xerr is not null) { res = "reject"; reason = $"parse_error:{xerr}"; }
            else { var (ok, why) = B4Check(xv!.Value, p, q.Value); res = ok ? "accept" : "reject"; reason = why; }
            var want = probe.GetProperty("expected").GetString()!;
            results.Add(res); reasons.Add(reason);
            probes.Add($"{xText} -> {res} [{reason}] (want {want}){(res == want ? "" : "  MISMATCH")}");
            if (res != want)
            {
                computed["probe_mismatch"] = true;
                mismatches.Add($"probe {xText}@p={p}: expected {want} got {res} ({reason})");
            }
        }
        computed["probes"] = string.Join("; ", probes);
        computed["probe_results"] = results;
        computed["probe_reasons"] = reasons;
        if (!computed.ContainsKey("outcome")) computed["outcome"] = "derive";
    }

    // FIX1 §4.2: any B3 probe failure or any M_max table row mismatch now fails the fixture
    // (via the threaded mismatches list) and propagates to the tool's exit status. FIX1 §4.3:
    // computed result vectors (m_max_values / probe_results / probe_reasons) are emitted so the
    // fixture `expected` block can pin every table row and every probe outcome, not just `outcome`.
    private static void RunB3Probe(JsonElement f, List<string> mismatches, Dictionary<string, object?> computed)
    {
        var input = f.GetProperty("input");
        computed["outcome"] = "derive";
        if (input.TryGetProperty("m_max_expected", out var mm))
        {
            var details = new List<string>();
            var values = new List<object?>();
            foreach (var row in mm.EnumerateObject())
            {
                var p = int.Parse(row.Name, CultureInfo.InvariantCulture);
                var mMax = Format(new Dec(DecMaxCoeff, p));
                var want = row.Value.GetString();
                values.Add(mMax);
                details.Add($"M_max({p}) = {mMax} (want {want}){(mMax == want ? "" : "  MISMATCH")}");
                if (mMax != want)
                {
                    computed["m_max_mismatch"] = true;
                    mismatches.Add($"m_max_expected[{p}]: expected {want} got {mMax}");
                }
            }
            computed["m_max_values"] = values;
            computed["m_max"] = string.Join("; ", details);
        }
        if (input.TryGetProperty("probes", out var probesEl))
        {
            var probes = new List<string>();
            var results = new List<object?>();
            var reasons = new List<object?>();
            foreach (var probe in probesEl.EnumerateArray())
            {
                var xText = probe.GetProperty("x").GetString()!;
                var (xv, xerr) = ParseExact(xText);
                var p = probe.GetProperty("p").GetInt32();
                string res; string reason;
                if (xerr is not null) { res = "reject"; reason = $"parse_error:{xerr}"; }
                else { var (ok, why) = B3Check(xv!.Value, p); res = ok ? "accept" : "reject"; reason = why; }
                var want = probe.GetProperty("expected").GetString()!;
                results.Add(res); reasons.Add(reason);
                probes.Add($"{xText} @p={p} -> {res} [{reason}] (want {want}){(res == want ? "" : "  MISMATCH")}");
                if (res != want)
                {
                    computed["probe_mismatch"] = true;
                    mismatches.Add($"probe {xText}@p={p}: expected {want} got {res} ({reason})");
                }
            }
            computed["probes"] = string.Join("; ", probes);
            computed["probe_results"] = results;
            computed["probe_reasons"] = reasons;
        }
    }

    private static void RunScaleInvariance(JsonElement f, Dictionary<string, object?> computed)
    {
        var input = f.GetProperty("input");
        var results = new List<string>();
        int? pn0 = null, pd0 = null;
        foreach (var tv in input.GetProperty("t_variants").EnumerateArray())
        {
            var (q, rej) = DeriveQ(ParseExact(tv.GetString()!).value!.Value);
            if (q is null) { computed["outcome"] = "reject"; computed["reject_reason"] = rej; return; }
            var (pn, _, _) = PStar(q.Value, nearest: true);
            var (pd, _, _) = PStar(q.Value, nearest: false);
            pn0 ??= pn; pd0 ??= pd;
            results.Add($"{tv.GetString()} -> {Format(q.Value)} (p*={pn}/{pd})");
            if (pn != pn0 || pd != pd0) computed["variant_divergence"] = true;
        }
        computed["outcome"] = computed.ContainsKey("variant_divergence") ? "diverge" : "derive";
        computed["p_star_nearest"] = pn0!.Value;
        computed["p_star_directed"] = pd0!.Value;
        computed["q_text"] = results.Count > 0 ? results[0].Split(" -> ")[1].Split(" (")[0] : "";
        computed["variants"] = string.Join("; ", results);
    }

    private static void RunStability(JsonElement f, Dictionary<string, object?> computed)
    {
        var input = f.GetProperty("input");
        var iterations = input.GetProperty("iterations").GetInt32();
        var (tv, _) = ParseExact(input.GetProperty("t").GetString()!);
        var fingerprint = "";
        var allIdentical = true;
        for (var i = 0; i < iterations; i++)
        {
            var (q, rej) = DeriveQ(tv!.Value);
            var (pn, pexN, _) = PStar(q!.Value, nearest: true);
            var (pd, pexD, _) = PStar(q.Value, nearest: false);
            var fp = $"{rej}|{Format(q.Value)}|{pn}{pexN}|{pd}{pexD}";
            if (i == 0) fingerprint = fp;
            else if (fp != fingerprint) allIdentical = false;
        }
        computed["outcome"] = "derive";
        computed["all_iterations_identical"] = allIdentical;
        computed["iterations_run"] = iterations;
        var q0 = DeriveQ(tv!.Value).q!.Value;
        computed["p_star_nearest"] = PStar(q0, true).pStar;
        computed["p_star_directed"] = PStar(q0, false).pStar;
    }

    private static void RunSweep(JsonElement f, JsonElement expected, Dictionary<string, object?> computed)
    {
        var input = f.GetProperty("input");
        var seqN = new List<int>(); var seqD = new List<int>();
        var monotoneN = true; var monotoneD = true;
        var prevN = int.MaxValue; var prevD = int.MaxValue;
        foreach (var tvEl in input.GetProperty("t_values").EnumerateArray())
        {
            var tText = tvEl.GetString()!;
            var (tv, terr) = ParseExact(tText);
            if (terr is not null) { computed["outcome"] = "sweep_parse_error"; computed["detail"] = $"{tText}: {terr}"; return; }
            var (q, rej) = DeriveQ(tv!.Value);
            if (q is null) { computed["outcome"] = "sweep_derive_error"; computed["detail"] = $"{tText}: {rej}"; return; }
            var (pn, _, _) = PStar(q.Value, true);
            var (pd, _, _) = PStar(q.Value, false);
            if (pn > prevN) monotoneN = false;
            if (pd > prevD) monotoneD = false;
            prevN = pn; prevD = pd;
            seqN.Add(pn); seqD.Add(pd);
        }
        computed["outcome"] = monotoneN && monotoneD ? "sweep" : "sweep_non_monotone";
        computed["property"] = monotoneN && monotoneD ? "p_star_non_increasing_in_t" : "VIOLATED";
        computed["p_star_sequence_nearest"] = string.Join(",", seqN);
        computed["p_star_sequence_directed"] = string.Join(",", seqD);
        // anchors live under `expected` — they are hand-derived expectations checked against the sequence
        CheckAnchors(expected, input, "anchor_p_star_nearest", seqN, computed);
        CheckAnchors(expected, input, "anchor_p_star_directed", seqD, computed);
    }

    private static void CheckAnchors(JsonElement expected, JsonElement input, string anchorKey, List<int> seq, Dictionary<string, object?> computed)
    {
        if (!expected.TryGetProperty(anchorKey, out var anchors)) return;
        var values = input.GetProperty("t_values").EnumerateArray().Select(v => v.GetString()!).ToList();
        var details = new List<string>();
        var allOk = true;
        foreach (var a in anchors.EnumerateObject())
        {
            var idx = values.IndexOf(a.Name);
            var got = idx >= 0 ? seq[idx] : -999;
            var want = a.Value.GetInt32();
            details.Add($"{a.Name} -> {got} (want {want})");
            if (got != want) allOk = false;
        }
        computed[anchorKey] = allOk ? string.Join("; ", details) : "ANCHOR MISMATCH: " + string.Join("; ", details);
        // expose as comparable plain value: replace with dictionary-style string summary
        computed[anchorKey + "_ok"] = allOk;
        // rewrite the anchor entry as a boolean-equivalent so the generic comparator can check it
        computed[anchorKey] = allOk ? (object)"anchors_match" : "anchors_mismatch";
    }

    // FIX1 (R5-F1): the pre-FIX1 law ("directed = nearest + [leading digit ≥ 5]") was only valid
    // for 0 < Q < 1 — the original 990-case sweep (t = d·10^-2 → Q = d·10^-3 ∈ [0.01, 0.999))
    // never left that segment. Counterexamples: Q = 5 (t = 50) and Q = decimal.MaxValue/10
    // (t = decimal.MaxValue) have leading digits ≥ 5 yet both p* are 0. The corrected segmented
    // law: Q ≥ 1 → both p* are 0; 0 < Q < 1 → directed = nearest + [leading digit ≥ 5].
    // Sweep domain: t = d·10^(shift−2), d = 10..999, shift = 0..6 → Q = d·10^(shift−3) spans
    // [0.01, 9.99×10^5), crossing Q = 1 exactly (shift = 1, d = 100). 6930 cases.
    private static void RunLeadingDigitLaw(JsonElement f, Dictionary<string, object?> computed)
    {
        var violations = 0; var cases = 0;
        var qGe1 = 0; var qBelowDGe5 = 0; var qBelowDLe4 = 0;
        for (var shift = 0; shift <= 6; shift++)
        {
            for (var d = 10; d <= 999; d++)
            {
                var t = new Dec(d * BigInteger.Pow(10, Math.Max(0, shift - 2)), Math.Max(0, 2 - shift));
                var (q, rej) = DeriveQ(t);
                if (q is null) { violations++; continue; }
                cases++;
                var (pn, _, _) = PStar(q.Value, true);
                var (pd, _, _) = PStar(q.Value, false);
                var belowOne = q.Value.Coeff < BigInteger.Pow(10, q.Value.Scale);
                var lead = q.Value.LeadingDigit();
                var expect = belowOne ? (lead >= 5 ? 1 : 0) : 0;
                if (belowOne) { if (lead >= 5) qBelowDGe5++; else qBelowDLe4++; }
                else qGe1++;
                if (pd - pn != expect) violations++;
            }
        }
        computed["outcome"] = violations == 0 ? "law" : "law_violated";
        computed["property"] = "segmented_r5_law: q_ge_1_both_p_star_zero_else_directed_minus_nearest_1_iff_leading_digit_ge_5";
        computed["cases_checked"] = cases;
        computed["violations"] = violations;
        computed["cases_q_ge_1"] = qGe1;
        computed["cases_q_below_1_d_ge_5"] = qBelowDGe5;
        computed["cases_q_below_1_d_le_4"] = qBelowDLe4;
    }

    // ---- illustrative level classification (RESEARCH-ONLY bands from the fixture itself) ------

    private static void RunLevelClassification(JsonElement f, Dictionary<string, object?> computed)
    {
        var input = f.GetProperty("input");
        computed["outcome"] = "classify";
        if (input.TryGetProperty("extent", out var extentEl))
        {
            ClassifyOne(extentEl, input, computed);
        }
        else if (input.TryGetProperty("brackets", out var brackets))
        {
            var details = new List<string>();
            var allOk = true;
            foreach (var b in brackets.EnumerateArray())
            {
                var inner = new Dictionary<string, object?>();
                ClassifyOne(b.GetProperty("extent"), input, inner);
                var want = b.GetProperty("expected_level").GetString();
                var got = inner.TryGetValue("level_by_max_dim", out var g) ? g as string ?? "?" : "?";
                details.Add($"D={Describe(b.GetProperty("extent"))} -> {got} (want {want})");
                if (got != want) allOk = false;
            }
            computed["outcome"] = allOk ? "classify-brackets" : "classify-brackets-mismatch";
            computed["brackets"] = string.Join("; ", details);
            computed["brackets_ok"] = allOk;
        }
    }

    private static string Describe(JsonElement extent) =>
        extent.GetProperty("min_x").GetString() + " … " + extent.GetProperty("max_x").GetString();

    private static void ClassifyOne(JsonElement extentEl, JsonElement input, Dictionary<string, object?> into)
    {
        var bands = ParseBands(input.GetProperty("illustrative_bands_max_dim"));
        var minX = ParseExact(extentEl.GetProperty("min_x").GetString()!).value!.Value;
        var maxX = ParseExact(extentEl.GetProperty("max_x").GetString()!).value!.Value;
        var minY = ParseExact(extentEl.GetProperty("min_y").GetString()!).value!.Value;
        var maxY = ParseExact(extentEl.GetProperty("max_y").GetString()!).value!.Value;
        var widthX = Sub(maxX, minX);
        var widthY = Sub(maxY, minY);
        var maxDim = Cmp(widthX, widthY) >= 0 ? widthX : widthY;
        var minDim = Cmp(widthX, widthY) >= 0 ? widthY : widthX;
        var area = Mul(widthX, widthY);
        var maxCoord = MaxEdgeMagnitudeValid(extentEl);
        into["level_by_max_dim"] = Classify(maxDim, bands);
        into["level_by_min_dim"] = Classify(minDim, bands);
        into["level_by_area"] = Classify(area, bands);
        into["level_by_max_coord"] = Classify(maxCoord, bands);
    }

    private static List<(string level, Dec lo, Dec? hi)> ParseBands(JsonElement bands)
    {
        var list = new List<(string, Dec, Dec?)>();
        foreach (var b in bands.EnumerateObject())
        {
            var text = b.Value.GetString()!.Replace(" ", "");
            var inner = text.Trim('[', ']');
            var parts = inner.Split(',');
            var lo = ParseExact(parts[0]).value!.Value;
            Dec? hi = parts[1] == "∞" || parts[1] == "INF" ? null : ParseExact(parts[1]).value;
            list.Add((b.Name, lo, hi));
        }
        return list;
    }

    private static string Classify(Dec value, List<(string level, Dec lo, Dec? hi)> bands)
    {
        foreach (var (level, lo, hi) in bands)
            if (Cmp(value, lo) >= 0 && (hi is null || Cmp(value, hi.Value) < 0))
                return level;
        return "unclassified";
    }

    private static Dec Sub(Dec a, Dec b)
    {
        a = a.Normalized(); b = b.Normalized();
        var s = Math.Max(a.Scale, b.Scale);
        return new Dec(a.Coeff * BigInteger.Pow(10, s - a.Scale) - b.Coeff * BigInteger.Pow(10, s - b.Scale), s).Normalized();
    }

    private static Dec Mul(Dec a, Dec b) => new Dec(a.Normalized().Coeff * b.Normalized().Coeff, a.Normalized().Scale + b.Normalized().Scale).Normalized();

    // =========================================================================================
    // WP-DESIGN-EXTENT-N2-N3-SIGNOFF-01 — product-decision path (kind "product-signoff")
    //
    // Binding decisions (EXTENT-N2-N3-OPEN-DECISIONS.md, PRODUCT-DECISIONS-01):
    //   OD-N2-1 L0      : the author supplies s; no scale levels; Extent derives no profile param.
    //   OD-N2-3         : t = s/2 exactly (5·nS·10^−(sS+1)); no rounding/truncation/saturation.
    //   OD-N3-3         : s and t = s/2 must be positive System.Decimal values (carrier: scale ≤ 28,
    //                     |coeff| ≤ 2^96−1) — but carrier legality alone is NOT the legal t domain.
    //                     The decision register fixes the legal t domain as normalized scale ≤ 27
    //                     (equivalent to R7's carrier characterization {sT ≤ 27} ∪ {sT = 28 ∧ 10 | nT}):
    //                     a t whose NORMALIZED scale is 28 has a coefficient not divisible by 10, so
    //                     Q = t/10 lands at exact scale 29 and Gate Q1 rejects it. Checking
    //                     "t scale ≤ 28" alone would therefore wrongly admit a gap above 10^-27;
    //                     the effective chain gate is Gate Q1 on Q, and the register's ≤ 27 rule is
    //                     its exact closed form. Minimum realizable t = 10^-27.
    //   OD-N3-1 / N3-2  : p* = min{p ≥ 0 : 2nQ·10^p ≥ 10^sQ} (nearest/ToEven, Gate Q2 defensive);
    //                     token = decimal-fixed/<p*>.
    //   OD-N2-4 A       : adoption gate M = max(|MinX|,|MaxX|,|MinY|,|MaxY|);
    //                     t ≥ 10·u·M exactly (nT·2^53·10^sM ≥ 10·|nM|·10^sT), equality accepts,
    //                     fail-closed: a rejection must not create/bind any candidate definition.
    //                     Extent is NOT a geometry domain: publication probes are judged only by
    //                     B3/B4′ at p*, never by the extent rectangle.
    // All arithmetic is BigInteger integer/rational; no floating point anywhere (§11 invariant 11).
    // =========================================================================================

    private const string ProductTokenPrefix = "decimal-fixed/";
    private const int ProductMaxP = MaxScale; // 28 — Gate Q2 / System.Decimal scale ceiling

    private static void RunProductSignoff(JsonElement f, List<string> mismatches, Dictionary<string, object?> computed)
    {
        var input = f.GetProperty("input");

        // ---- rounding mode: the product path pins nearest/ToEven as the only V1 mode (OD-N3-1).
        // SIGNOFF-01-FIX2 R1: the property value must be a JSON string BEFORE GetString is called —
        // GetString throws InvalidOperationException on number/boolean/object/array and returns null
        // for JSON null (previously null/true/{}/[] either crashed the process or fell into the
        // string vocabulary check). Explicit null is a provided malformed value, NOT an absent
        // property: absence keeps the V1 default ToEven behavior, presence of any non-"ToEven"
        // value is a typed rejection.
        if (input.TryGetProperty("rounding_mode_token", out var roundingTokenEl))
        {
            if (roundingTokenEl.ValueKind is not JsonValueKind.String)
            {
                computed["outcome"] = "reject";
                computed["reject_reason"] = "rounding_mode_invalid";
                return;
            }
            var mode = roundingTokenEl.GetString();
            if (mode != "ToEven")
            {
                computed["outcome"] = "reject";
                computed["reject_reason"] = "rounding_mode_not_supported";
                return;
            }
        }

        // ---- author input s (OD-N2-1 L0 / OD-N3-2): typed parse/validation, fail-closed.
        // SIGNOFF-01-FIX2 R1: JSON type check BEFORE the string parser — GetString throws
        // InvalidOperationException on number/boolean/object/array, and a JSON null fed into
        // ParseExact crashed on Trim (both unhandled process exits pre-FIX2). Non-string s is a
        // stable typed rejection s_invalid (distinct from s_missing: the author DID supply s).
        if (!input.TryGetProperty("s", out var sEl))
        {
            computed["outcome"] = "reject";
            computed["reject_reason"] = "s_missing";
            EmitSVariantReasons(input, computed);
            return;
        }
        if (sEl.ValueKind is not JsonValueKind.String)
        {
            computed["outcome"] = "reject";
            computed["reject_reason"] = "s_invalid";
            EmitSVariantReasons(input, computed);
            return;
        }
        var sText = sEl.GetString()!;
        var (sv, sErr) = ParseExact(sText);
        if (sv is null)
        {
            computed["outcome"] = "reject";
            computed["reject_reason"] = $"s_{sErr}";
            EmitSVariantReasons(input, computed);
            return;
        }
        computed["s_text"] = Format(sv.Value);
        var sCross = CrossCheckDecimal(sText, sv.Value);
        if (sCross is not null)
        {
            computed["outcome"] = "cross_check_failed";
            computed["detail"] = sCross;
            return;
        }
        if (sv.Value.Coeff <= 0)
        {
            computed["outcome"] = "reject";
            computed["reject_reason"] = "s_not_positive";
            EmitSVariantReasons(input, computed);
            return;
        }

        // ---- exact half t = s/2 (OD-N2-3): nS·10^−sS / 2 = 5·nS·10^−(sS+1), then normalize
        var tHalf = new Dec(5 * sv.Value.Coeff, sv.Value.Scale + 1).Normalized();
        if (!tHalf.IsLegalDecimal)
        {
            computed["outcome"] = "reject";
            computed["reject_reason"] = "t_half_not_decimal_representable";
            EmitSVariantReasons(input, computed);
            return;
        }
        computed["t_text"] = Format(tHalf);
        computed["t_normalized_scale"] = tHalf.Normalized().Scale;

        // ---- Q = t/10 with Gate Q1 (§8.3 step 1 / OD-N3-3)
        var (q, qReject) = DeriveQ(tHalf);
        if (q is null)
        {
            computed["outcome"] = "reject";
            computed["reject_reason"] = qReject;
            return;
        }

        // ---- p* nearest/ToEven (§8.3 step 2, OD-N3-1) + defensive Gate Q2 + token (OD-N3-2)
        var (pStar, exactAtP, gateQ2Rejects) = PStar(q.Value, nearest: true);
        if (gateQ2Rejects)
        {
            computed["outcome"] = "reject";
            computed["reject_reason"] = GateQ2Scale;
            return;
        }
        computed["q_text"] = Format(q.Value);
        computed["q_scale"] = q.Value.Scale;
        computed["p_star"] = pStar;
        computed["b1_exact_boundary"] = exactAtP;
        computed["token"] = $"{ProductTokenPrefix}{pStar}";

        // ---- Extent adoption capability gate (OD-N2-4 A): REQUIRED for every successful adoption.
        // SIGNOFF-01-FIX1 P1: the pre-review code only entered this block when the "extent" property
        // existed, so a missing Extent silently left outcome=adopt with the capability gate skipped
        // (fail-open), and an extent:null input crashed the whole process. An adoption candidate must
        // now provide a well-formed Extent: present, a JSON object, four string edges that parse as
        // legal System.Decimals, and a valid rectangle (MinX < MaxX ∧ MinY < MaxY, contract §5.1) —
        // all checked BEFORE M is computed and the capability gate is executed. Any failure is a
        // stable typed rejection; only a fully valid Extent that passes the exact gate yields adopt.
        if (!input.TryGetProperty("extent", out var extentEl))
        {
            computed["outcome"] = "reject";
            computed["reject_reason"] = "extent_missing";
            return;
        }
        if (extentEl.ValueKind is not JsonValueKind.Object) // null / array / string / number
        {
            computed["outcome"] = "reject";
            computed["reject_reason"] = "extent_invalid";
            return;
        }
        var (m, extentReject) = ProductValidateExtentAndMaxEdge(extentEl);
        if (extentReject is not null)
        {
            computed["outcome"] = "reject";
            computed["reject_reason"] = extentReject;
            return;
        }
        {
            var tn = tHalf.Normalized();
            var mn = m.Normalized();
            var lhs = tn.Coeff * TwoPow53 * BigInteger.Pow(10, mn.Scale);
            var rhs = 10 * BigInteger.Abs(mn.Coeff) * BigInteger.Pow(10, tn.Scale);
            var accept = lhs >= rhs;
            var reason = lhs == rhs ? "accept_at_exact_threshold"
                : accept ? "accept" : "extent_capability_exceeded";
            computed["extent_m_text"] = Format(mn);
            computed["extent_gate"] = accept ? "accept" : "reject";
            computed["extent_gate_reason"] = reason;
            computed["extent_threshold_fraction"] = TFloorFraction(m);
            if (!accept)
            {
                computed["outcome"] = "reject";
                computed["reject_reason"] = "extent_capability_exceeded";
                return;
            }
        }
        computed["outcome"] = "adopt"; // only after a fully valid Extent passes the exact gate

        // ---- optional probe blocks (full result vectors pinned in `expected`, FIX1 style;
        //      per-probe expected annotations are compared inline like the b3/b4 probe harness)
        EmitSVariantReasons(input, computed);
        EmitTokenProbes(input, mismatches, computed);
        EmitRoundingProbes(input, mismatches, computed);
        EmitTieProbes(input, mismatches, computed, pStar);
        EmitPublicationProbes(input, mismatches, computed, q.Value, pStar);
    }

    /// Extent structural validation + M = max(|MinX|, |MaxX|, |MinY|, |MaxY|), fail-closed
    /// (SIGNOFF-01-FIX1 P1: rectangle validity is checked BEFORE M / capability gate).
    /// Deterministic order: edge presence → edge value type → typed decimal parse →
    /// System.Decimal cross-check → rectangle validity (MinX &lt; MaxX ∧ MinY &lt; MaxY, contract §5.1;
    /// the X axis is examined first, so an X-axis fault takes precedence over a Y-axis fault) → M.
    private static (Dec m, string? reject) ProductValidateExtentAndMaxEdge(JsonElement extent)
    {
        var names = new[] { "min_x", "max_x", "min_y", "max_y" };
        var edges = new Dec?[4];
        for (var i = 0; i < 4; i++)
        {
            var (v, rej) = ParseExtentEdge(extent, names[i]);
            if (rej is not null) return (default, rej);
            edges[i] = v;
        }
        var cx = Cmp(edges[0]!.Value, edges[1]!.Value);
        if (cx == 0) return (default, "extent_degenerate"); // zero width
        if (cx > 0) return (default, "extent_inverted");    // MinX > MaxX
        var cy = Cmp(edges[2]!.Value, edges[3]!.Value);
        if (cy == 0) return (default, "extent_degenerate"); // zero height
        if (cy > 0) return (default, "extent_inverted");    // MinY > MaxY
        Dec? best = null;
        foreach (var v in edges)
        {
            var mag = new Dec(BigInteger.Abs(v!.Value.Coeff), v.Value.Scale); // magnitude as a non-negative rational
            if (best is null || Cmp(mag, best.Value) > 0) best = mag;
        }
        return (best!.Value, null);
    }

    /// One edge: presence, value type, exact decimal parse, System.Decimal cross-check.
    /// Negative magnitudes and zero edges are legal here — rectangle validity is a separate,
    /// later check, so legal all-negative / mixed-sign / zero-containing rectangles pass.
    private static (Dec? value, string? reject) ParseExtentEdge(JsonElement extent, string name)
    {
        if (!extent.TryGetProperty(name, out var edgeEl))
            return (null, "extent_edge_missing");
        if (edgeEl.ValueKind is not JsonValueKind.String)
            return (null, "extent_invalid"); // edge value type incorrect (number/bool/object/array/null)
        var text = edgeEl.GetString()!;
        var (v, err) = ParseExact(text);
        if (err is null)
        {
            var cross = CrossCheckDecimal(text, v!.Value);
            if (cross is not null) return (null, "extent_edge_cross_check_failed");
        }
        if (err is "unparseable" or "empty") return (null, $"extent_edge_{err}");
        if (err is not null) return (null, "extent_edge_not_decimal_representable");
        return (v!.Value, null);
    }

    /// s_variants block: each variant must yield its own stable typed reason (SIGN-NEG-007).
    /// SIGNOFF-01-FIX2 R1: a non-string variant value (null/number/boolean/object/array) is the
    /// typed reason s_invalid, never an unhandled GetString/parse exception.
    private static void EmitSVariantReasons(JsonElement input, Dictionary<string, object?> computed)
    {
        if (!input.TryGetProperty("s_variants", out var variants)) return;
        var reasons = new List<object?>();
        foreach (var v in variants.EnumerateArray())
        {
            if (!v.TryGetProperty("s", out var sEl))
            {
                reasons.Add("s_missing");
                continue;
            }
            if (sEl.ValueKind is not JsonValueKind.String)
            {
                reasons.Add("s_invalid");
                continue;
            }
            var (sv, err) = ParseExact(sEl.GetString()!);
            if (sv is null) { reasons.Add($"s_{err}"); continue; }
            if (sv.Value.Coeff <= 0) { reasons.Add("s_not_positive"); continue; }
            reasons.Add("valid");
        }
        computed["s_variant_reasons"] = reasons;
    }

    /// Token grammar: exactly decimal-fixed/0 … decimal-fixed/28 (canonical, no leading zeros).
    /// SIGNOFF-01-FIX2 R2: digits must be ASCII '0'..'9' — the per-character range check below
    /// rejects Unicode decimal digits (Arabic-Indic ١ U+0661, Fullwidth １ U+FF11, Devanagari २
    /// U+0968, Thai ๓ U+0E53, Bengali ০ U+09E6, Mathematical Bold 𝟏 U+1D7CF …), which Python's
    /// str.isdigit()/int() would have accepted (cross-implementation divergence closed by the
    /// identical ASCII check in product_cross_check.py). No leading zeros; range 0..28.
    private static bool IsValidRepresentationToken(string? token)
    {
        if (token is null || !token.StartsWith(ProductTokenPrefix, StringComparison.Ordinal)) return false;
        var suffix = token[ProductTokenPrefix.Length..];
        if (suffix.Length == 0) return false;
        foreach (var ch in suffix)
            if (ch is < '0' or > '9') return false;
        if (suffix.Length > 1 && suffix[0] == '0') return false; // canonical: no leading zeros
        return int.TryParse(suffix, NumberStyles.None, CultureInfo.InvariantCulture, out var p)
               && p >= 0 && p <= ProductMaxP;
    }

    private static void EmitTokenProbes(JsonElement input, List<string> mismatches, Dictionary<string, object?> computed)
    {
        if (!input.TryGetProperty("token_probes", out var probes)) return;
        var results = new List<object?>();
        var idx = 0;
        foreach (var probe in probes.EnumerateArray())
        {
            // SIGNOFF-01-FIX2 R1: a non-string probe token is a reject (GetString would throw on
            // number/boolean/object/array; only JSON null yields null, which the grammar rejects) —
            // mirroring Python's isinstance guard so both implementations agree on every input.
            var tokenEl = probe.GetProperty("token");
            var res = tokenEl.ValueKind == JsonValueKind.String
                && IsValidRepresentationToken(tokenEl.GetString()) ? "accept" : "reject";
            results.Add(res);
            var want = probe.GetProperty("expected").GetString();
            if (res != want)
            {
                computed["probe_mismatch"] = true;
                mismatches.Add($"token_probe[{idx}] '{tokenEl.GetRawText()}': expected {want} got {res}");
            }
            idx++;
        }
        computed["token_probe_results"] = results;
    }

    /// Rounding-mode vocabulary: the product validator accepts exactly "ToEven" (OD-N3-1).
    /// SIGNOFF-01-FIX2 R1: a non-string probe mode is a reject, mirroring Python's == guard.
    private static void EmitRoundingProbes(JsonElement input, List<string> mismatches, Dictionary<string, object?> computed)
    {
        if (!input.TryGetProperty("rounding_probes", out var probes)) return;
        var results = new List<object?>();
        var idx = 0;
        foreach (var probe in probes.EnumerateArray())
        {
            var modeEl = probe.GetProperty("mode");
            var res = modeEl.ValueKind == JsonValueKind.String && modeEl.GetString() == "ToEven" ? "accept" : "reject";
            results.Add(res);
            var want = probe.GetProperty("expected").GetString();
            if (res != want)
            {
                computed["probe_mismatch"] = true;
                mismatches.Add($"rounding_probe[{idx}] '{modeEl.GetRawText()}': expected {want} got {res}");
            }
            idx++;
        }
        computed["rounding_probe_results"] = results;
    }

    /// Coordinate quantization at decimal-fixed/p: nearest with ties-to-even on the retained
    /// integer (magnitude-based, sign reapplied; no negative zero). Exact integer arithmetic only.
    private static (string text, bool tie) QuantizeToEven(Dec x, int p)
    {
        var xn = x.Normalized();
        var sign = xn.Coeff < 0 ? -1 : 1;
        var k = BigInteger.Abs(xn.Coeff);
        BigInteger retained;
        var tie = false;
        if (xn.Scale <= p)
        {
            retained = k * BigInteger.Pow(10, p - xn.Scale); // already on-grid
        }
        else
        {
            var div = BigInteger.Pow(10, xn.Scale - p);
            var quotient = BigInteger.DivRem(k, div, out var remainder);
            var twoRemainder = 2 * remainder;
            tie = twoRemainder == div;
            if (twoRemainder > div || (tie && !quotient.IsEven)) quotient += 1;
            retained = quotient;
        }
        return (Format(new Dec(sign * retained, p)), tie);
    }

    private static void EmitTieProbes(JsonElement input, List<string> mismatches, Dictionary<string, object?> computed, int pStar)
    {
        if (!input.TryGetProperty("tie_probes", out var probes)) return;
        var quantized = new List<object?>();
        var flags = new List<object?>();
        var idx = 0;
        foreach (var probe in probes.EnumerateArray())
        {
            var (text, tie) = QuantizeToEven(ParseExact(probe.GetProperty("x").GetString()!).value!.Value, pStar);
            quantized.Add(text);
            flags.Add(tie);
            var wantText = probe.GetProperty("expected_quantized").GetString();
            var wantTie = probe.GetProperty("expected_tie").GetBoolean();
            if (text != wantText || tie != wantTie)
            {
                computed["probe_mismatch"] = true;
                mismatches.Add($"tie_probe[{idx}] x={probe.GetProperty("x").GetString()}: expected {wantText}/{wantTie} got {text}/{tie}");
            }
            idx++;
        }
        computed["tie_quantized"] = quantized;
        computed["tie_flags"] = flags;
    }

    /// Publication probes: judged ONLY by B3 ∧ B4′ at p* (§8.3) — never by the Extent rectangle.
    /// Proves OD-N2-4 A does not imply B (Extent is not a geometry domain).
    private static void EmitPublicationProbes(JsonElement input, List<string> mismatches, Dictionary<string, object?> computed, Dec qNorm, int pStar)
    {
        if (!input.TryGetProperty("publication_probes", out var probes)) return;
        var results = new List<object?>();
        var reasons = new List<object?>();
        var idx = 0;
        foreach (var probe in probes.EnumerateArray())
        {
            var xv = ParseExact(probe.GetProperty("x").GetString()!).value!.Value;
            var (b3Ok, b3Why) = B3Check(xv, pStar);
            string res; string why;
            if (!b3Ok)
            {
                res = "not_publishable";
                why = b3Why;
            }
            else
            {
                var (b4Ok, b4Why) = B4Check(xv, pStar, qNorm);
                res = b4Ok ? "publishable" : "not_publishable";
                why = b4Why;
            }
            results.Add(res);
            reasons.Add(why);
            var want = probe.GetProperty("expected").GetString();
            if (res != want)
            {
                computed["probe_mismatch"] = true;
                mismatches.Add($"publication_probe[{idx}] x={probe.GetProperty("x").GetString()}: expected {want} got {res} ({why})");
            }
            idx++;
        }
        computed["publication_results"] = results;
        computed["publication_reasons"] = reasons;
    }

    // ---- generic comparison -------------------------------------------------------------------

    private static string JsonVal(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => $"\"{e.GetString()}\"",
        JsonValueKind.Number => e.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        _ => e.GetRawText(),
    };

    private static bool JsonEq(JsonElement expectedEl, object? actual)
    {
        switch (expectedEl.ValueKind)
        {
            case JsonValueKind.String:
            {
                var s = expectedEl.GetString()!;
                if (actual is string a) return s == a;
                if (actual is bool b && bool.TryParse(s, out var pb)) return pb == b;
                if (actual is int i && int.TryParse(s, out var pi)) return pi == i;
                return s == actual?.ToString();
            }
            case JsonValueKind.Number:
            {
                if (actual is int i2) return expectedEl.GetInt32() == i2;
                if (actual is bool b2 && (expectedEl.GetInt32() == 1) == b2) return true;
                if (actual is string s2 && int.TryParse(s2, out var pi2)) return expectedEl.GetInt32() == pi2;
                return false;
            }
            case JsonValueKind.True: return actual is bool tb && tb || "true".Equals(actual?.ToString(), StringComparison.Ordinal);
            case JsonValueKind.False: return actual is bool fb && !fb || "false".Equals(actual?.ToString(), StringComparison.Ordinal);
            case JsonValueKind.Array: // FIX1 §4.3: expected result vectors (probe_results, m_max_values, …)
            {
                if (actual is not System.Collections.IEnumerable seq || actual is string) return false;
                var items = seq.Cast<object>().ToList();
                var idx = 0;
                foreach (var item in expectedEl.EnumerateArray())
                {
                    if (idx >= items.Count || !JsonEq(item, items[idx])) return false;
                    idx++;
                }
                return idx == items.Count;
            }
            default: return false;
        }
    }
}
