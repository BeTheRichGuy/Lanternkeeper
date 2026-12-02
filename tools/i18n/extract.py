"""12-01 i18n: every Hangul string literal the player can see, from the current game source, as translation keys.

Writes docs/text/i18n/source.tsv: sid, kind, count, where, text
  sid   stable id from the text (sha1, 8 hex): re-running keeps ids for unchanged strings
  kind  whole     the literal is a complete string at run time (a label, a sentence): the key as it is shown
        template  a $"..{expr}.." interpolation turned into {0} {1} ..: needs Loc.F in code before it is shown translated
        fragment  joined with + to other text at run time: translated only once the code makes it a template
  text  the run-time value (C# escapes resolved) written with \\n \\t \\\\ escapes
Skips comments, Debug.Log, Tests, Editor, DebugPanel (F1 test panel), GlossaryMarks word lists, as the text polish did.
Run: python -I -B tools/i18n/extract.py
"""
import collections, hashlib, os, re, sys

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
ROOT = os.path.join(REPO, "IdleARPG", "Assets", "_Game")
OUT = os.path.join(REPO, "docs", "text", "i18n")
STR = re.compile(r'(\$@|@\$|\$|@)?"((?:[^"\\]|\\.)*)"')
HANGUL = re.compile("[가-힣]")
SKIP_FILES = {"DebugPanel.cs", "GlossaryMarks.cs"}
PARTICLES = {"이", "가", "을", "를", "은", "는", "와", "과", "으로", "로", "이나", "나", "이랑", "랑", "아", "야", "이여", "여", "의", "에", "에게", "도", "만", "으", "이(가)", "을(를)", "은(는)", "와(과)", "(으)로", "께", "(이)", "(가)", "(을)", "(를)", "(은)", "(는)", "(와)", "(과)"}


def unescape(s):
    out, i = [], 0
    while i < len(s):
        c = s[i]
        if c == "\\" and i + 1 < len(s):
            n = s[i + 1]
            if n == "u" and i + 5 < len(s):
                out.append(chr(int(s[i + 2:i + 6], 16))); i += 6; continue
            out.append({"n": "\n", "t": "\t", "r": "\r", "0": "\0", '"': '"', "\\": "\\", "'": "'"}.get(n, n)); i += 2; continue
        out.append(c); i += 1
    return "".join(out)


def template(s):
    """$"a {x} b {y:0}" -> 'a {0} b {1}' ({{ }} kept as single braces)."""
    parts, n, i = [], 0, 0
    while i < len(s):
        if s.startswith("{{", i): parts.append("{"); i += 2; continue
        if s.startswith("}}", i): parts.append("}"); i += 2; continue
        if s[i] == "{":
            depth, j = 1, i + 1
            while j < len(s) and depth:
                depth += {"{": 1, "}": -1}.get(s[j], 0); j += 1
            parts.append("{%d}" % n); n += 1; i = j; continue
        parts.append(s[i]); i += 1
    return "".join(parts)


def esc(s):
    return s.replace("\\", "\\\\").replace("\n", "\\n").replace("\t", "\\t").replace("\r", "\\r")


def sid(text):
    return hashlib.sha1(text.encode("utf-8")).hexdigest()[:8]


def kind_of(kinds):
    if kinds["whole"]:
        return "whole"  # used whole somewhere: translatable as a key now
    return "template" if any(k.startswith("template") for k in kinds) else "fragment"


def main():
    rows = collections.OrderedDict()
    for dp, dn, fn in os.walk(ROOT):
        if os.sep + "Tests" in dp or os.sep + "Editor" in dp:
            continue
        for f in sorted(fn):
            if not f.endswith(".cs") or f in SKIP_FILES:
                continue
            rel = os.path.relpath(os.path.join(dp, f), ROOT).replace("\\", "/")
            src = open(os.path.join(dp, f), encoding="utf-8-sig").read()
            src_lines = src.split("\n")
            lits, pos = [], 0  # (start, end, line, prefix, raw) in file offsets
            for ln, line in enumerate(src.split("\n"), 1):
                code = line
                if "//" in line and line.count('"') % 2 == 0 and line.find("//") > line.rfind('"'):
                    code = line[:line.find("//")]
                st = code.strip()
                if not (st.startswith("//") or st.startswith("*") or "Debug.Log" in code):
                    for m in STR.finditer(code):
                        lits.append((pos + m.start(), pos + m.end(), ln, m.group(1) or "", m.group(2)))
                pos += len(line) + 1
            # Literals joined only by + (a paragraph written over several lines) are one string at run time.
            chains, cur = [], []
            for lit in lits:
                if cur and re.fullmatch(r"\s*\+\s*", src[cur[-1][1]:lit[0]]):
                    cur.append(lit)
                else:
                    if cur: chains.append(cur)
                    cur = [lit]
            if cur: chains.append(cur)
            for chain in chains:
                if not any(HANGUL.search(c[4]) for c in chain):
                    continue
                if any("[가-힣]" in c[4] for c in chain):
                    continue  # a regex in the code (Loc), never shown
                parts, holes_used, interp = [], 0, False
                for (_, _, _, prefix, raw) in chain:
                    t = unescape(raw) if "@" not in prefix else raw.replace('""', '"')
                    if "$" in prefix and re.search(r"(?<!\{)\{(?!\{)", t):
                        t = template(t)
                        # renumber this piece's holes after the earlier pieces'
                        t = re.sub(r"\{(\d+)\}", lambda m: "{%d}" % (int(m.group(1)) + holes_used), t)
                        holes_used += len(re.findall(r"\{\d+\}", t))
                        interp = True
                    parts.append(t)
                before, after = src[:chain[0][0]].rstrip(), src[chain[-1][1]:].lstrip()
                joined = before.endswith("+") or after.startswith("+")
                members = [("".join(parts), chain[0][2])] if not joined else \
                    [(p, c[2]) for p, c in zip(parts, chain) if HANGUL.search(p)]
                for text, ln in members:
                    word_line = any(f in src_lines[ln - 1] for f in ("TierName", "MedalName"))  # 은 = silver there
                    if (text.strip() in PARTICLES or text.strip("() ") in PARTICLES) and not word_line:
                        continue  # a particle the code picks for a name: dropped in other languages (Loc.Particles)
                    kind = ("template" if interp and "{" in text else "whole") if not joined else "fragment"
                    if joined and len(chain) == 1 and interp:
                        kind = "template+fragment"
                    r = rows.setdefault(text, {"kinds": collections.Counter(), "where": []})
                    r["kinds"][kind] += 1
                    r["where"].append(f"{rel}:{ln}")
    os.makedirs(OUT, exist_ok=True)
    # Pieces a build check saw left Korean (Loc "-locmissing"): numbers already {0} {1}, translated like any template.
    runtime = os.path.join(OUT, "runtime_missing.txt")
    if os.path.exists(runtime):
        for line in open(runtime, encoding="utf-8").read().split("\n"):
            text = line.strip()
            if not text or not HANGUL.search(text) or text in rows or text.strip("() ") in PARTICLES:
                continue
            r = rows.setdefault(text, {"kinds": collections.Counter(), "where": []})
            r["kinds"]["template" if re.search(r"\{\d+\}", text) else "whole"] += 1
            r["where"].append("runtime")
    seen = {}
    with open(os.path.join(OUT, "source.tsv"), "w", encoding="utf-8", newline="\n") as fh:
        fh.write("sid\tkind\tcount\twhere\ttext\n")
        for text, r in rows.items():
            s = sid(text)
            assert s not in seen, ("sid clash", text, seen[s])
            seen[s] = text
            where = " ".join(r["where"][:3]) + (f" +{len(r['where']) - 3}" if len(r["where"]) > 3 else "")
            fh.write(f"{s}\t{kind_of(r['kinds'])}\t{sum(r['kinds'].values())}\t{where}\t{esc(text)}\n")
    c = collections.Counter(kind_of(r["kinds"]) for r in rows.values())
    print(len(rows), "distinct strings", dict(c), "hangul chars", sum(len(HANGUL.findall(t)) for t in rows))


if __name__ == "__main__":
    main()
