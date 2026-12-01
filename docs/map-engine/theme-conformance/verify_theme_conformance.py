#!/usr/bin/env python3
"""DESIGN-THEME R1/R2 conformance verifier (design-time evidence tool; not product code).

Executes the design-only conformance vectors in DESIGN-THEME-conformance-vectors-v1.json
against DESIGN-THEME-schema-v1.json and the data protocol specified in
DESIGN-THEME-contract-v0.3.md:

  * strict source loading: UTF-8 without BOM, no lone surrogates, no duplicate member
    names, integer-literal form for integer-typed fields;
  * JSON Schema (Draft 2020-12) validation with diagnostic-code assignment (contract 7.8);
  * the one cross-rule rule JSON Schema cannot express (duplicate match key, contract 7.7 S3);
  * catalog admission: unique ThemeId, built-in origin (contract 9);
  * TDEF/1, TOVR/1 and THID/1 canonical encodings, StyleToken and background token
    (contract 8);
  * the four-level rule resolver (contract 10) and DESIGN-SCENE item/background content
    fingerprints;
  * R2-01: the byte-exact THRF/1 ResolutionFingerprint, including full fixed vectors;
  * R2-02: the four-way Application Schema Version classification and fail-closed codes;
  * R2-03: background ItemId type-identity semantics across all built-in themes;
  * R2-04: the ThemeVersion-only version-identity / rebuild policy.

Before any theme vector is evaluated, the SCENE-side encoders are cross-checked against
values published independently in DESIGN-SCENE r8 (SCN-V2, SCN-V3, SCID-V1 and its
gen-7/gen-8 ContextFingerprints). A mismatch there aborts the run: the tool would not be
able to produce trustworthy theme vectors.

Usage:
    python -I verify_theme_conformance.py
Exit code 0 only when every check passes.
"""

from __future__ import annotations

import copy
import hashlib
import json
import random
import struct
import sys
from pathlib import Path

try:
    import jsonschema
except ImportError:  # pragma: no cover - environment guard
    sys.exit("jsonschema (Draft 2020-12 support) is required: pip install jsonschema")

HERE = Path(__file__).resolve().parent
DOCS = HERE.parent
SCHEMA_PATH = DOCS / "DESIGN-THEME-schema-v1.json"
VECTORS_PATH = DOCS / "DESIGN-THEME-conformance-vectors-v1.json"

UNKNOWN_SEMANTIC = "unknown"
KIND_CODE = {"point": 1, "line": 2, "polygon": 3}
LEVEL_SEMANTIC, LEVEL_CATEGORY, LEVEL_KIND, LEVEL_DEFAULT = 1, 2, 3, 4
SCOPE_KEYWORDS = {"contains", "not", "if", "then", "else", "allOf", "anyOf", "oneOf"}

# Rejection-code priority: the first failure in this order is the reported rejection code
# (contract 7.8, table order). Lexical codes first, structure, values, rule body, document
# rules, catalog.
CODE_ORDER = [
    "theme_def_encoding_invalid",
    "theme_def_json_invalid",
    "theme_def_duplicate_key",
    "theme_def_number_lexical_invalid",
    "theme_def_type_mismatch",
    "theme_def_missing_field",
    "theme_def_unknown_field",
    "theme_def_schema_version_unsupported",
    "theme_def_id_invalid",
    "theme_def_version_invalid",
    "theme_def_display_name_invalid",
    "theme_def_color_invalid",
    "theme_def_dimension_out_of_range",
    "theme_def_geometry_kind_invalid",
    "theme_def_semantic_unknown",
    "theme_def_category_unknown",
    "theme_rule_match_invalid",
    "theme_rule_style_incomplete",
    "theme_rule_style_illegal_for_kind",
    "theme_rule_duplicate_match",
    "theme_rule_default_missing",
    "theme_rule_point_default_missing",
    "theme_catalog_duplicate_id",
    "theme_catalog_origin_not_allowed",
]
CODE_RANK = {code: rank for rank, code in enumerate(CODE_ORDER)}

# --- DESIGN-SCENE r8 published values (cross-check base; not produced by this tool) ---
SCN_V2_TOKEN = "builtin-neutral-background/v1"
SCN_V2_HEX = "10010000001d0000006275696c74696e2d6e65757472616c2d6261636b67726f756e642f7631"
SCN_V2_SHA = "e68464f8b7c1e92d92ef9971b9ab7fc899619d60a2228416acfabf0ec16a5d51"
SCN_V3_HEX = (
    "0201000000010000000200000000000000000000000000000000000000000000000000f03f"
    "000000000000f03f0001000000ff000000000000f03f0000000000000000"
)
SCN_V3_SHA = "cee855c391292ce5dcea96dbec8fa6b3d1b480187f61a2d1f1ed46e5f8ce8159"
SCID_V1_HEX = (
    "5343494401000000030201000504070608090a0b0c0d0e0f00131211101514171618191a1b1c1d1e1f"
    "000000000000000000000000022400000061616262636364642d656566662d303031312d32323333"
    "2d34343535363637373838393901160000004275696c74696e4e65757472616c5374796c652f7631"
    "160000004275696c74696e466f6e74426173656c696e652f763102000000"
)
SCID_V1_SHA = "239e8413d27bc5bd048faa08e5ea43757c4f51d70be202d64389f09dad1c434c"
SCID_V1_STYLE_TOKEN = "BuiltinNeutralStyle/v1"
CONTEXT_GEN7_SHA = "9363eb9a150f92c461bb7508d9217e389a5aa480da6be64878da247a39858808"
CONTEXT_GEN8_SHA = "061985195a686b1b1cc27c57a1bc403bd66fd9c0e42d8a51aa7a3ba349063e6f"


class VerificationError(Exception):
    """The verifier could not evaluate a vector (tool or fixture defect, not a theme defect)."""


class _DuplicateKey(Exception):
    pass


class _NotJson(Exception):
    pass


class _FloatLex(float):
    """A number written with a fraction or exponent in the source text."""


# --------------------------------------------------------------------------------------
# Strict source loading (contract 7.6 / 7.8 stage 0)
# --------------------------------------------------------------------------------------

def _object_pairs(pairs):
    keys = [key for key, _ in pairs]
    if len(keys) != len(set(keys)):
        raise _DuplicateKey(keys)
    return dict(pairs)


def _reject_constant(_name):
    raise _NotJson()


def _has_lone_surrogate(value) -> bool:
    if isinstance(value, str):
        return any(0xD800 <= ord(ch) <= 0xDFFF for ch in value)
    if isinstance(value, list):
        return any(_has_lone_surrogate(item) for item in value)
    if isinstance(value, dict):
        return any(_has_lone_surrogate(key) or _has_lone_surrogate(item) for key, item in value.items())
    return False


def strict_load(source: bytes):
    """Return (document, None) or (None, lexical rejection code)."""
    if source.startswith(b"\xef\xbb\xbf"):
        return None, "theme_def_encoding_invalid"
    try:
        text = source.decode("utf-8", "strict")
    except UnicodeDecodeError:
        return None, "theme_def_encoding_invalid"
    try:
        document = json.loads(text, object_pairs_hook=_object_pairs,
                              parse_float=_FloatLex, parse_constant=_reject_constant)
    except _DuplicateKey:
        return None, "theme_def_duplicate_key"
    except (_NotJson, ValueError):
        return None, "theme_def_json_invalid"
    if _has_lone_surrogate(document):
        return None, "theme_def_encoding_invalid"
    if isinstance(document, dict):
        integer_slots = [document.get("schemaVersion")]
        identity = document.get("identity")
        if isinstance(identity, dict):
            integer_slots.append(identity.get("themeVersion"))
        if any(isinstance(slot, _FloatLex) for slot in integer_slots):
            return None, "theme_def_number_lexical_invalid"
    return document, None


# --------------------------------------------------------------------------------------
# JSON Schema validation and diagnostic-code assignment (contract 7.8)
# --------------------------------------------------------------------------------------

def _resolve_ref(root, ref: str):
    if not ref.startswith("#/"):
        raise VerificationError(f"unsupported $ref in schema: {ref}")
    node = root
    for part in ref[2:].split("/"):
        part = part.replace("~1", "/").replace("~0", "~")
        node = node[part]
    return node


def node_at(root, path):
    node = root
    for segment in path:
        if isinstance(node, dict) and "$ref" in node and (segment not in node or segment == "$ref"):
            node = _resolve_ref(root, node["$ref"])
        if segment == "$ref":
            continue
        node = node[segment]
    return node


def code_for(root, error) -> str:
    if error.validator == "type":
        return "theme_def_type_mismatch"
    # jsonschema's schema_path ends with the failing keyword; its holder is the parent node.
    holder_path = list(error.schema_path)[:-1]
    holder = node_at(root, holder_path)
    if isinstance(holder, dict) and "x-diagnostic" not in holder and "$ref" in holder:
        holder = _resolve_ref(root, holder["$ref"])
    if isinstance(holder, dict) and holder.get("x-diagnostic"):
        return holder["x-diagnostic"]
    if error.validator == "required":
        return "theme_def_missing_field"
    if error.validator == "additionalProperties":
        return "theme_def_unknown_field"
    # A constraint-scope keyword (contains/not/if/then/else/combiners) may report on its
    # subschema; the annotation then lives on the keyword-holding node.
    for index in range(len(holder_path) - 1, -1, -1):
        segment = holder_path[index]
        if not (isinstance(segment, int) or segment in SCOPE_KEYWORDS):
            break
        parent = node_at(root, holder_path[:index])
        if isinstance(parent, dict) and parent.get("x-diagnostic"):
            return parent["x-diagnostic"]
    raise VerificationError(
        f"unclassified schema error: validator={error.validator} path={list(error.schema_path)} "
        f"message={error.message[:160]}")


def first_code(codes) -> str | None:
    return min(codes, key=CODE_RANK.__getitem__) if codes else None


# --------------------------------------------------------------------------------------
# Match keys, semantic rule S3, resolver (contract 10)
# --------------------------------------------------------------------------------------

def match_key(match: dict):
    """(level, value, kind-refinement) — the identity of a rule's match; equal keys are duplicates."""
    kind = match.get("geometryKind")
    if "semantic" in match:
        return LEVEL_SEMANTIC, match["semantic"], kind
    if "category" in match:
        return LEVEL_CATEGORY, match["category"], kind
    if kind is not None:
        return LEVEL_KIND, "", kind
    return LEVEL_DEFAULT, "", None


def _tdef_sort_key(match: dict):
    level, value, kind = match_key(match)
    return level, value.encode("utf-8"), KIND_CODE.get(kind, 0)


def canonical_rules(definition: dict):
    return sorted(definition["featureRules"], key=lambda rule: _tdef_sort_key(rule["match"]))


def duplicate_match_code(definition: dict) -> str | None:
    keys = [match_key(rule["match"]) for rule in definition["featureRules"]]
    return "theme_rule_duplicate_match" if len(keys) != len(set(keys)) else None


def resolve_style(definition: dict, semantic: str, kind: str) -> dict:
    """Four-level matching (contract 10.2). Total for every (semantic | unknown, kind)."""
    semantic_refined, semantic_plain = {}, {}
    category_refined, category_plain = {}, {}
    kind_rules, default_rule = {}, None
    for rule in definition["featureRules"]:
        match = rule["match"]
        refined = match.get("geometryKind")
        if "semantic" in match:
            (semantic_refined if refined else semantic_plain)[(match["semantic"], refined)] = rule
        elif "category" in match:
            (category_refined if refined else category_plain)[(match["category"], refined)] = rule
        elif refined:
            kind_rules[refined] = rule
        else:
            default_rule = rule
    if semantic != UNKNOWN_SEMANTIC:
        rule = semantic_refined.get((semantic, kind)) or semantic_plain.get((semantic, None))
        if rule is None:
            category = semantic.split(".", 1)[0]
            rule = category_refined.get((category, kind)) or category_plain.get((category, None))
        if rule is not None:
            return rule["style"]
    if kind in kind_rules:
        return kind_rules[kind]["style"]
    if default_rule is None:
        raise VerificationError("resolver reached level 4 without a theme-default rule")
    return default_rule["style"]


def scene_style_is_valid(style: dict, kind: str) -> bool:
    """DESIGN-SCENE V1 SceneStyle legality for the given item kind (contract 10.3)."""
    fill, stroke = style.get("fill"), style.get("stroke")
    width, radius = style.get("strokeWidth"), style.get("markerRadius")
    if (stroke is None) != (width is None):
        return False
    if kind == "point":
        return fill is None and radius is not None and radius > 0
    if kind == "line":
        return fill is None and radius is None and stroke is not None and width > 0
    return radius is None and (fill is not None or stroke is not None) and (stroke is None or width > 0)


# --------------------------------------------------------------------------------------
# Canonical encodings (contract 8): TDEF/1, TOVR/1, THID/1, tokens
# --------------------------------------------------------------------------------------

def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def enc_str(text: str) -> bytes:
    data = text.encode("utf-8", "strict")
    if not 1 <= len(data) <= 65535:
        raise VerificationError(f"string length out of SCID/1 range: {len(data)}")
    return struct.pack("<i", len(data)) + data


def enc_f64(value) -> bytes:
    value = float(value)
    if value == 0.0:
        value = 0.0  # -0.0 normalized to +0.0
    return struct.pack("<d", value)


def enc_color(color) -> bytes:
    if color is None:
        raise VerificationError("missing color")
    return bytes.fromhex(color[1:])


def style_block(style: dict) -> bytes:
    """Byte-identical layout to DESIGN-SCENE section 5.6 style block."""
    out = bytearray()
    fill, stroke = style.get("fill"), style.get("stroke")
    out.append(1 if fill is not None else 0)
    if fill is not None:
        out += enc_color(fill)
    out.append(1 if stroke is not None else 0)
    if stroke is not None:
        out += enc_color(stroke)
    out += enc_f64(style.get("strokeWidth", 0.0))
    out += enc_f64(style.get("markerRadius", 0.0))
    return bytes(out)


def encode_tdef(definition: dict) -> bytes:
    out = bytearray(b"TDEF")
    out += struct.pack("<i", 1)
    out += struct.pack("<i", definition["schemaVersion"])
    out += enc_str(definition["identity"]["themeId"])
    out += struct.pack("<q", definition["identity"]["themeVersion"])
    out += enc_color(definition["background"]["fill"])
    rules = canonical_rules(definition)
    out += struct.pack("<i", len(rules))
    for rule in rules:
        level, value, kind = match_key(rule["match"])
        out.append(level)
        if level in (LEVEL_SEMANTIC, LEVEL_CATEGORY):
            out += enc_str(value)
        out.append(KIND_CODE.get(kind, 0))
        out += style_block(rule["style"])
    return bytes(out)


def definition_fingerprint(definition: dict) -> bytes:
    return hashlib.sha256(encode_tdef(definition)).digest()


OVERRIDE_FINGERPRINT = hashlib.sha256(b"TOVR" + struct.pack("<i", 1)).digest()


def encode_thid(theme_id: str, theme_version: int, definition_fp: bytes, resolver_version: int,
                override_fp: bytes) -> bytes:
    out = bytearray(b"THID")
    out += struct.pack("<i", 1)
    out += enc_str(theme_id)
    out += struct.pack("<q", theme_version)
    out += definition_fp
    out += struct.pack("<i", resolver_version)
    out += override_fp
    return bytes(out)


def style_token(definition: dict, resolver_version: int) -> str:
    digest = hashlib.sha256(encode_thid(definition["identity"]["themeId"],
                                        definition["identity"]["themeVersion"],
                                        definition_fingerprint(definition),
                                        resolver_version,
                                        OVERRIDE_FINGERPRINT)).digest()
    return "theme-style/1/" + digest.hex()


def background_token(definition: dict) -> str:
    return "theme-background/1/" + definition["background"]["fill"][1:]


def scene_background_fingerprint(token: str) -> str:
    body = token.encode("utf-8")
    return sha256(bytes([16]) + struct.pack("<I", 1) + struct.pack("<I", len(body)) + body)


def scene_line_fingerprint(points, style: dict) -> str:
    out = bytearray([2]) + struct.pack("<I", 1) + struct.pack("<I", 1) + struct.pack("<I", len(points))
    for x, y in points:
        out += enc_f64(x) + enc_f64(y)
    out += style_block(style)
    return sha256(bytes(out))


def scene_point_fingerprint(position, style: dict) -> str:
    out = bytearray([1]) + struct.pack("<I", 1) + enc_f64(position[0]) + enc_f64(position[1])
    out += style_block(style)
    return sha256(bytes(out))


# --------------------------------------------------------------------------------------
# R2-01: THRF/1 ResolutionFingerprint (contract 10.4)
# --------------------------------------------------------------------------------------

THRF_FIELD_ORDER = ("header", "encodingVersion", "resolverVersion", "semantic", "kind",
                    "definitionFingerprint", "styleBlock")

APPLICATION_SCHEMA_INVALID = "PackageIssueCode.ApplicationSchemaVersionInvalid"
APPLICATION_SCHEMA_UNSUPPORTED = "PackageIssueCode.ApplicationSchemaUnsupported"


def encode_thrf_fields(definition_fp: bytes, semantic: str, kind: str,
                       style: dict, resolver_version: int) -> dict:
    """The seven byte-exact fields of THRF/1, in stream order (contract 10.4)."""
    if kind not in KIND_CODE:
        raise VerificationError(f"unsupported THRF geometry kind: {kind}")
    return {
        "header": b"THRF",
        "encodingVersion": struct.pack("<i", 1),
        "resolverVersion": struct.pack("<i", resolver_version),
        "semantic": enc_str(semantic),
        "kind": bytes([KIND_CODE[kind]]),
        "definitionFingerprint": definition_fp,
        "styleBlock": style_block(style),
    }


def encode_thrf(fields: dict) -> bytes:
    return b"".join(fields[name] for name in THRF_FIELD_ORDER)


def resolution_fingerprint(definition_fp: bytes, semantic: str, kind: str,
                           style: dict, resolver_version: int) -> str:
    return sha256(encode_thrf(encode_thrf_fields(definition_fp, semantic, kind,
                                                 style, resolver_version)))


def is_canonical_version_text(value) -> bool:
    """Contract 12.2: `0` or `[1-9][0-9]*` over ASCII digits; no trimming or repair."""
    if not isinstance(value, str) or not value or not value.isascii():
        return False
    if any(not ("0" <= char <= "9") for char in value):
        return False
    return value == "0" or value[0] != "0"


def classify_application_schema_version(key_present: bool, value, current: int):
    """Return (outcome, stable code, numeric version); never falls back on illegal text."""
    if not key_present:
        return "upgrade", None, 0
    if not is_canonical_version_text(value):
        return "invalid", APPLICATION_SCHEMA_INVALID, None
    current_text = str(current)
    if len(value) > len(current_text) or (len(value) == len(current_text) and value > current_text):
        return "unsupported", APPLICATION_SCHEMA_UNSUPPORTED, None
    numeric = int(value)
    return ("current" if numeric == current else "upgrade"), None, numeric


# --------------------------------------------------------------------------------------
# PresentationContext / SceneContentIdentity integration (DESIGN-SCENE 6.2.3)
# --------------------------------------------------------------------------------------

def _splice_style_token(token: str) -> bytes:
    """SCID-V1 stream with its StyleToken member replaced by `token`."""
    old = enc_str(SCID_V1_STYLE_TOKEN)
    new = enc_str(token)
    stream = bytes.fromhex(SCID_V1_HEX)
    if stream.count(old) != 1:
        raise VerificationError("SCID-V1 base stream does not contain the StyleToken member exactly once")
    return stream.replace(old, new)


def scene_content_identity(token: str) -> str:
    return sha256(_splice_style_token(token))


def context_fingerprint(token: str, viewport_generation: int) -> str:
    """ContextFingerprint schema 1 of the SCID-V1 base context with the given StyleToken and generation."""
    scid = _splice_style_token(token)
    stream = struct.pack("<i", 1) + scid[8:-4] + struct.pack("<q", viewport_generation) + scid[-4:]
    return sha256(stream)


# --------------------------------------------------------------------------------------
# Catalog admission (contract 9)
# --------------------------------------------------------------------------------------

def catalog_rejection(entries) -> str | None:
    """entries: iterable of (origin, definition). Returns the first catalog-level rejection code."""
    seen = set()
    for origin, definition in entries:
        if origin != "builtin":
            return "theme_catalog_origin_not_allowed"
        theme_id = definition["identity"]["themeId"]
        if theme_id in seen:
            return "theme_catalog_duplicate_id"
        seen.add(theme_id)
    return None


# --------------------------------------------------------------------------------------
# Execution
# --------------------------------------------------------------------------------------

class Report:
    def __init__(self):
        self.failures = 0
        self.count = 0

    def check(self, identifier: str, ok: bool, detail: str = "") -> bool:
        self.count += 1
        if not ok:
            self.failures += 1
        print(f"{'PASS' if ok else 'FAIL'}  {identifier}  {detail}")
        return ok


def _to_source(vector: dict) -> bytes:
    if "source" in vector:
        return vector["source"].encode("utf-8", "surrogatepass")
    if "file" in vector:
        return (DOCS / vector["file"]).read_bytes()
    return json.dumps(vector["definition"], ensure_ascii=False, allow_nan=False).encode("utf-8")


def validate_source(schema, validator, source: bytes):
    document, lexical = strict_load(source)
    if lexical:
        return lexical, [lexical], None
    codes = [code_for(schema, error) for error in validator.iter_errors(document)]
    if not codes:
        duplicate = duplicate_match_code(document)
        if duplicate:
            codes.append(duplicate)
    return first_code(codes), sorted(set(codes), key=CODE_RANK.__getitem__), document


def load_vectors() -> dict:
    vectors = json.loads(VECTORS_PATH.read_bytes().decode("utf-8"))
    if vectors["resolverVersion"] != 1:
        raise VerificationError("this verifier implements resolver version 1 only")
    return vectors


def run() -> int:
    report = Report()
    schema = json.loads(SCHEMA_PATH.read_bytes().decode("utf-8"))
    jsonschema.Draft202012Validator.check_schema(schema)
    validator = jsonschema.Draft202012Validator(schema)
    vectors = load_vectors()
    resolver_version = vectors["resolverVersion"]

    print("== A. Encoder cross-check against DESIGN-SCENE r8 published values ==")
    report.check("SCN-V2 background", scene_background_fingerprint(SCN_V2_TOKEN) == SCN_V2_SHA)
    report.check("SCN-V3 line", sha256(bytes.fromhex(SCN_V3_HEX)) == SCN_V3_SHA
                 and scene_line_fingerprint([(0.0, 0.0), (1.0, 1.0)],
                                            {"stroke": "#000000ff", "strokeWidth": 1.0}) == SCN_V3_SHA)
    report.check("SCID-V1 digest", sha256(bytes.fromhex(SCID_V1_HEX)) == SCID_V1_SHA
                 and len(bytes.fromhex(SCID_V1_HEX)) == 151)
    report.check("SCID-V1 identity splice is identity-preserving",
                 scene_content_identity(SCID_V1_STYLE_TOKEN) == SCID_V1_SHA)
    report.check("SCID-V1 ContextFingerprint gen 7 / gen 8",
                 context_fingerprint(SCID_V1_STYLE_TOKEN, 7) == CONTEXT_GEN7_SHA
                 and context_fingerprint(SCID_V1_STYLE_TOKEN, 8) == CONTEXT_GEN8_SHA)
    report.check("TOVR/1 override fingerprint pin",
                 OVERRIDE_FINGERPRINT.hex() == vectors["pinned"]["overrideFingerprint"],
                 OVERRIDE_FINGERPRINT.hex())
    if report.failures:
        print("Encoder cross-check failed; theme vectors would not be trustworthy. Aborting.")
        return 2

    print("== B. Positive definitions ==")
    documents = {}
    for vector in vectors["positive"]:
        code, _, document = validate_source(schema, validator, _to_source(vector))
        documents[vector["id"]] = document
        report.check(vector["id"], code is None, f"{vector['name']} -> {code or 'admitted'}")

    print("== C. Negative definitions (one stable rejection code each) ==")
    covered = set()
    for vector in vectors["negative"]:
        code, _, _ = validate_source(schema, validator, _to_source(vector))
        covered.add(code)
        report.check(vector["id"], code == vector["expectCode"],
                     f"{vector['name']} -> {code} (expected {vector['expectCode']})")
    for lexical_code in ("theme_def_encoding_invalid", "theme_def_json_invalid",
                         "theme_def_duplicate_key", "theme_def_number_lexical_invalid"):
        report.check(f"code coverage {lexical_code}", lexical_code in covered)

    print("== D. Catalog admission ==")
    for vector in vectors["catalogNegative"]:
        entries = []
        ok = True
        for entry in vector["entries"]:
            code, _, document = validate_source(
                schema, validator, json.dumps(entry["definition"], allow_nan=False).encode("utf-8"))
            if code is not None:
                ok = False
            entries.append((entry["origin"], document))
        code = catalog_rejection(entries) if ok else "definition-invalid"
        report.check(vector["id"], code == vector["expectCode"],
                     f"{vector['name']} -> {code} (expected {vector['expectCode']})")

    print("== E. Identity vectors (TDEF/1, THID/1, StyleToken) ==")
    computed = {}
    for vector in vectors["identityVectors"]:
        if "file" in vector:
            source = (DOCS / vector["file"]).read_bytes()
        else:
            source = json.dumps(vector["definition"], allow_nan=False).encode("utf-8")
        code, _, document = validate_source(schema, validator, source)
        if code is not None:
            report.check(vector["id"], False, f"definition rejected: {code}")
            continue
        tdef = encode_tdef(document)
        identity = definition_fingerprint(document)
        thid = encode_thid(document["identity"]["themeId"], document["identity"]["themeVersion"],
                           identity, vector["resolverVersion"], OVERRIDE_FINGERPRINT)
        actual = {
            "tdefHex": tdef.hex(),
            "tdefLength": len(tdef),
            "definitionFingerprint": identity.hex(),
            "thidHex": thid.hex(),
            "styleToken": "theme-style/1/" + hashlib.sha256(thid).hexdigest(),
            "backgroundToken": background_token(document),
        }
        computed[vector["id"]] = (document, actual)
        expect = vector.get("expect", {})
        mismatch = [f"{key}: {actual[key]} != {value}" for key, value in expect.items() if actual[key] != value]
        for other_id, relation in vector.get("expectRelation", {}).items():
            if other_id not in computed:
                mismatch.append(f"relation target {other_id} not computed before {vector['id']}")
                continue
            other = computed[other_id][1]
            for key, same in relation.items():
                if (actual[key] == other[key]) != same:
                    mismatch.append(f"{key} {'==' if same else '!='} {other_id} violated")
        report.check(vector["id"], not mismatch, f"{vector['name']} -> {actual['styleToken']}"
                     + ("" if not mismatch else " | " + "; ".join(mismatch)))

    print("== F. Background tokens ==")
    for vector in vectors["backgroundVectors"]:
        if vector["themeVector"] not in computed:
            report.check(vector["id"], False, "theme vector missing")
            continue
        token = computed[vector["themeVector"]][1]["backgroundToken"]
        fingerprint = scene_background_fingerprint(token)
        expect = vector["expect"]
        report.check(vector["id"], token == expect["token"] and fingerprint == expect["sceneContentFingerprint"],
                     f"{token} -> {fingerprint}")

    print("== G. Context identity integration (SCID-V1 base context, generations 7 and 8) ==")
    for vector in vectors["integrationVectors"]:
        if vector["themeVector"] not in computed:
            report.check(vector["id"], False, "theme vector missing")
            continue
        token = computed[vector["themeVector"]][1]["styleToken"]
        scid7, scid8 = scene_content_identity(token), scene_content_identity(token)
        ctx7, ctx8 = context_fingerprint(token, 7), context_fingerprint(token, 8)
        expect = vector["expect"]
        ok = (scid7 == expect["sceneContentIdentity"] == scid8
              and ctx7 == expect["contextFingerprintGeneration7"]
              and ctx8 == expect["contextFingerprintGeneration8"])
        report.check(vector["id"], ok, f"SCID {scid7} | ctx(7) {ctx7} | ctx(8) {ctx8}")

    print("== H. Item style resolution and item content fingerprints (SCN-V3 geometry) ==")
    for vector in vectors["itemVectors"]:
        if vector["themeVector"] not in computed:
            report.check(vector["id"], False, "theme vector missing")
            continue
        document = computed[vector["themeVector"]][0]
        style = resolve_style(document, vector["semantic"], vector["kind"])
        actual_style = {
            "fill": style.get("fill"), "stroke": style.get("stroke"),
            "strokeWidth": style.get("strokeWidth", 0.0), "markerRadius": style.get("markerRadius", 0.0),
        }
        expect = vector["expect"]
        if vector["kind"] == "line":
            fingerprint = scene_line_fingerprint([(0.0, 0.0), (1.0, 1.0)], style)
        else:
            fingerprint = scene_point_fingerprint((0.0, 0.0), style)
        report.check(vector["id"], actual_style == expect["sceneStyle"]
                     and fingerprint == expect["sceneContentFingerprint"],
                     f"{vector['semantic']}/{vector['kind']} -> {actual_style}")

    print("== I. Resolver totality, SCENE-validity and order independence (built-in themes) ==")
    semantics = [entry for entry in schema["$defs"]["match"]["properties"]["semantic"]["enum"]] + [UNKNOWN_SEMANTIC]
    for vector in vectors["identityVectors"]:
        if "file" not in vector or vector["id"] not in computed:
            continue
        document = computed[vector["id"]][0]
        total, valid, stable = 0, True, True
        rng = random.Random(20261201)
        for semantic in semantics:
            for kind in ("point", "line", "polygon"):
                style = resolve_style(document, semantic, kind)
                total += 1
                valid = valid and scene_style_is_valid(style, kind)
                shuffled = copy.deepcopy(document)
                rng.shuffle(shuffled["featureRules"])
                stable = stable and resolve_style(shuffled, semantic, kind) == style \
                    and encode_tdef(shuffled) == encode_tdef(document)
        report.check(f"{vector['id']} totality", total == (len(semantics) * 3), f"{total} (semantic, kind) pairs")
        report.check(f"{vector['id']} SCENE-valid styles", valid)
        report.check(f"{vector['id']} rule-order independence", stable)

    print("== J. Built-in set pins ==")
    file_vectors = [v["id"] for v in vectors["identityVectors"] if "file" in v]
    builtin_ids = [computed[identifier][0]["identity"]["themeId"]
                   for identifier in file_vectors if identifier in computed]
    report.check("built-in ThemeIds",
                 len(builtin_ids) == len(file_vectors) and builtin_ids == vectors["pinned"]["builtinThemeIds"],
                 ", ".join(builtin_ids) if len(builtin_ids) == len(file_vectors)
                 else "a built-in definition was not admitted")

    print("== K. ResolutionFingerprint fixed vectors (THRF/1, R2-01) ==")
    pinned_kinds = vectors["pinned"]["thrfKindCodes"]
    report.check("THRF/1 fixed kind code map", pinned_kinds == {"point": 1, "line": 2, "polygon": 3}
                 and pinned_kinds == KIND_CODE, str(pinned_kinds))
    for vector in vectors["resolutionFingerprintVectors"]:
        theme_vector = vector["themeVector"]
        if theme_vector not in computed:
            report.check(vector["id"], False, f"theme vector {theme_vector} missing")
            continue
        document = computed[theme_vector][0]
        semantic, kind = vector["semantic"], vector["kind"]
        style = resolve_style(document, semantic, kind)
        style_view = {"fill": style.get("fill"), "stroke": style.get("stroke"),
                      "strokeWidth": style.get("strokeWidth", 0.0),
                      "markerRadius": style.get("markerRadius", 0.0)}
        fields = encode_thrf_fields(definition_fingerprint(document), semantic, kind,
                                    style, vector["resolverVersion"])
        expect = vector["expect"]
        enc_ok = (len(fields) == len(expect["fieldEncodings"])
                  and all(fields[key].hex() == value for key, value in expect["fieldEncodings"].items()))
        stream = encode_thrf(fields)
        declared = bytes.fromhex(expect["streamHex"])
        declared_reassembly = b"".join(bytes.fromhex(expect["fieldEncodings"][key])
                                       for key in THRF_FIELD_ORDER)
        digest = sha256(declared)
        ok = (style_view == expect["resolvedStyle"] and enc_ok
              and len(stream) == expect["streamLength"] and stream == declared
              and declared_reassembly == declared and digest == expect["resolutionFingerprint"])
        report.check(vector["id"], ok,
                     f"{semantic}/{kind} -> {digest}" + ("" if ok else " | published bytes do not hash to the pinned fingerprint"))

    print("== L. Application Schema Version classification (R2-02) ==")
    current_version = vectors["pinned"]["applicationSchemaVersionCurrent"]
    report.check("ASV ledger key pin", vectors["pinned"]["applicationSchemaVersionKey"]
                 == "application_schema_version")
    outcomes = set()
    for vector in vectors["applicationSchemaVersionVectors"]:
        outcome, code, numeric = classify_application_schema_version(
            vector["keyPresent"], vector["value"], current_version)
        outcomes.add(outcome)
        ok = outcome == vector["expectOutcome"] and code == vector["expectCode"]
        report.check(vector["id"], ok,
                     f"value={ascii(vector['value'])} -> {outcome}/{code} (numeric={numeric})")
    for outcome in ("upgrade", "current", "invalid", "unsupported"):
        report.check(f"ASV outcome coverage {outcome}", outcome in outcomes)
    illegal = [vector for vector in vectors["applicationSchemaVersionVectors"]
               if vector["expectOutcome"] == "invalid"]
    report.check("ASV fail-closed: illegal values never fall back to 0 or upgrade",
                 all(classify_application_schema_version(vector["keyPresent"], vector["value"],
                                                         current_version)[:2]
                     == ("invalid", APPLICATION_SCHEMA_INVALID) for vector in illegal),
                 f"{len(illegal)} illegal vectors")
    report.check("ASV fail-closed: newer canonical versions are refused, never downgraded",
                 all(classify_application_schema_version(vector["keyPresent"], vector["value"],
                                                         current_version)[:2]
                     == ("unsupported", APPLICATION_SCHEMA_UNSUPPORTED)
                     for vector in vectors["applicationSchemaVersionVectors"]
                     if vector["expectOutcome"] == "unsupported"))

    print("== M. Background ItemId type identity (R2-03) ==")
    item_id = vectors["pinned"]["backgroundItemId"]
    background_vectors = vectors["backgroundVectors"]
    report.check("BG ItemId pinned constant and used by all themes",
                 item_id == "scene.item.background.neutral.v1"
                 and len(background_vectors) == 3
                 and all(vector.get("itemId") == item_id for vector in background_vectors),
                 item_id)
    tokens = [vector["expect"]["token"] for vector in background_vectors]
    fingerprints = [vector["expect"]["sceneContentFingerprint"] for vector in background_vectors]
    report.check("BG same ItemId resolves to different presentations",
                 len(set(tokens)) == len(set(fingerprints)) == len(background_vectors) == 3)
    report.check("BG ItemId is not a theme identity",
                 not any(theme_id in item_id for theme_id in vectors["pinned"]["builtinThemeIds"]))

    print("== N. ThemeVersion-only rebuild policy (R2-04) ==")
    tvo = vectors["themeVersionOnlyVector"]
    from_document = computed[tvo["fromThemeVector"]][0]
    to_document = computed[tvo["toThemeVector"]][0]
    probe = tvo["resolutionFingerprintProbe"]
    all_semantics = list(schema["$defs"]["match"]["properties"]["semantic"]["enum"]) + [UNKNOWN_SEMANTIC]
    styles_equal = all(resolve_style(from_document, semantic, kind)
                       == resolve_style(to_document, semantic, kind)
                       for semantic in all_semantics for kind in ("point", "line", "polygon"))
    background_equal = background_token(from_document) == background_token(to_document)
    fingerprint_differs = definition_fingerprint(from_document) != definition_fingerprint(to_document)
    token_differs = style_token(from_document, resolver_version) != style_token(to_document, resolver_version)
    rf_from = resolution_fingerprint(definition_fingerprint(from_document), probe["semantic"],
                                     probe["kind"], resolve_style(from_document, probe["semantic"],
                                                                  probe["kind"]),
                                     probe["resolverVersion"])
    rf_to = resolution_fingerprint(definition_fingerprint(to_document), probe["semantic"],
                                   probe["kind"], resolve_style(to_document, probe["semantic"],
                                                                probe["kind"]),
                                   probe["resolverVersion"])
    policy = tvo["expect"]
    report.check(f"{tvo['id']} resolved styles identical", styles_equal == policy["resolvedStylesIdentical"])
    report.check(f"{tvo['id']} background token identical", background_equal == policy["backgroundTokenIdentical"])
    report.check(f"{tvo['id']} DefinitionFingerprint differs", fingerprint_differs == policy["definitionFingerprintDiffers"])
    report.check(f"{tvo['id']} StyleToken differs", token_differs == policy["styleTokenDiffers"])
    report.check(f"{tvo['id']} ResolutionFingerprint differs", (rf_from != rf_to) == policy["resolutionFingerprintDiffers"])
    report.check(f"{tvo['id']} declared non-visual rebuild policy",
                 policy["visualContentChanged"] is False and policy["domainStateChanged"] is False
                 and policy["geometryChanged"] is False and policy["worldStateChanged"] is False
                 and policy["sceneSnapshotRebuilds"] == 1)

    print(f"\n{report.count - report.failures}/{report.count} checks passed.")
    return 1 if report.failures else 0


if __name__ == "__main__":
    try:
        sys.exit(run())
    except VerificationError as error:
        print(f"VERIFIER ERROR: {error}")
        sys.exit(2)
    except (KeyError, IndexError, TypeError, AttributeError) as error:
        print(f"VERIFIER ERROR (malformed fixture?): {type(error).__name__}: {error}")
        sys.exit(2)
