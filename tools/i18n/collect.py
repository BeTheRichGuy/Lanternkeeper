"""12-01 i18n: read Gemini replies for one language, check them, merge into the language table.

  python -I -B tools/i18n/collect.py <lang> glossary|strings

Reads docs/text/i18n/raw/<lang>-<what>/batch_*.txt (saved by send.mjs) with the manifest of the prompts, turns the ⟦c=..⟧
markers back into tags and checks each row against its Korean source: same count of tags, \\n, {n}, digits and the
symbols the guide fixes. Writes docs/text/i18n/<lang>.tsv (or glossary_<lang>.tsv): sid, status, ko, target
  status ok | bad:<what differs> | missing   (only ok rows reach the game; prep.py prepares the rest again)
Earlier ok rows are kept unless a newer reply replaces them with another ok row.
"""
import collections, json, os, re, sys

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
I18N = os.path.join(REPO, "docs", "text", "i18n")
PROMPTS = "C:/UnityClone/ego/gemini-i18n-1201/prompts/"
CHECKS = [r"<color=", r"</color>", r"<b>", r"</b>", r"\\n", "★", "◆", "•", "→", "×", "−", r"\+", "%", r"\[", r"\]"]
HANGUL = re.compile("[가-힣]")


def dec(s):
    s = re.sub(r"⟦c=([^⟧]*)⟧", r"<color=\1>", s)
    return s.replace("⟦/c⟧", "</color>").replace("⟦b⟧", "<b>").replace("⟦/b⟧", "</b>")


def read_tsv(path):
    if not os.path.exists(path):
        return []
    lines = open(path, encoding="utf-8").read().split("\n")
    head = lines[0].split("\t")
    return [dict(zip(head, l.split("\t"))) for l in lines[1:] if l]


def bad(ko, tr, lang):
    if not tr.strip():
        return "empty"
    times = ko.count("배")  # "2배" may read "doubles", "1.5배" "1.5x"
    for c in CHECKS:
        n_ko, n_tr = len(re.findall(c, ko)), len(re.findall(c, tr))
        if c == "×" and n_ko <= n_tr <= n_ko + times:
            continue
        if c == r"\+" and n_ko <= n_tr <= n_ko + ko.count("이상"):  # "희귀 이상" -> "Rare+"
            continue
        if n_ko != n_tr:
            return c.replace("\\", "")
    if sorted(re.findall(r"\{\d+\}", ko)) != sorted(re.findall(r"\{\d+\}", tr)):
        return "placeholder"
    plain = lambda t: re.sub(r"\{\d+\}|<color=[^>]*>", "", t)
    src_n, tr_n = collections.Counter(re.findall(r"\d+", plain(ko))), collections.Counter(re.findall(r"\d+", plain(tr)))
    must = collections.Counter(re.findall(r"\d+(?![\d.]*\s*배)", plain(ko)))  # a number before 배 may become a word
    small = lambda c: collections.Counter({k: v for k, v in c.items() if not (k.isdigit() and int(k) <= 10)})
    # small numbers move between figures and words ("넷" -> "4", "1레벨마다" -> "each level"); larger ones must match
    if small(tr_n - src_n) or small(must - tr_n):
        return "digits"
    if HANGUL.search(tr):
        return "hangul"
    return None


def main():
    lang, what = sys.argv[1], sys.argv[2]
    raw = os.path.join(I18N, "raw", f"{lang}-{what}")
    if what == "glossary":
        src = {"g%03d" % i: r["term"] for i, r in enumerate(read_tsv(os.path.join(REPO, "docs", "text", "terms.tsv")), 1) if r["category"] not in ("auto", "retired")}
        table = os.path.join(I18N, f"glossary_{lang}.tsv")
    else:
        src = {r["sid"]: r["text"] for r in read_tsv(os.path.join(I18N, "source.tsv")) if r["kind"] in ("whole", "template")}
        table = os.path.join(I18N, f"{lang}.tsv")
    rows = {r["sid"]: r for r in read_tsv(table)}
    got = {}
    if os.path.isdir(raw):
        for f in sorted(os.listdir(raw)):
            body = open(os.path.join(raw, f), encoding="utf-8").read()
            body = re.sub(r"([^\n])((?:g\d{3}|[0-9a-f]{8})\t)", r"\1\n\2", body)  # rows the page ran together
            for line in body.split("\n"):
                m = re.match(r"^\s*((?:g\d{3}|[0-9a-f]{8}))\t(.*?)\s*$", line)
                if m and m.group(1) in src:
                    got[m.group(1)] = dec(m.group(2))
    stats = {"ok": 0, "bad": 0, "missing": 0}
    for sid, ko in src.items():
        old = rows.get(sid)
        if sid in got:
            tr = got[sid]
            # The web reply trims a fragment's spaces ("현재 " -> "Current"): the source's own spaces come back.
            lead, trail = ko[:len(ko) - len(ko.lstrip(" "))], ko[len(ko.rstrip(" ")):]
            tr = lead + tr.strip(" ") + trail
            if HANGUL.search(ko) is None and tr == ko:
                problem = None
            else:
                problem = bad(ko, tr, lang)
            if problem is None:
                rows[sid] = {"sid": sid, "status": "ok", "ko": ko, "target": tr}
            elif not old or old.get("status") != "ok":
                rows[sid] = {"sid": sid, "status": "bad:" + problem, "ko": ko, "target": tr}
        elif not old:
            rows[sid] = {"sid": sid, "status": "missing", "ko": ko, "target": ""}
    # Term fixes (docs/text/i18n/replace_<lang>.tsv: from<TAB>to, whole words): a reply that used another rendering of a
    # glossary name before the glossary existed is brought in line.
    # Chinese and Japanese have no spaces between words: there \w is every character, so the plain text is replaced.
    edge = (lambda s: re.escape(s)) if lang.startswith(("zh", "ja")) else (lambda s: r"(?<!\w)" + re.escape(s) + r"(?!\w)")
    reps = [(re.compile(edge(o["from"])), o["to"]) for o in read_tsv(os.path.join(I18N, f"replace_{lang}.tsv"))]
    for r in rows.values():
        if r["status"] == "ok" and reps:
            for rx, to in reps:
                r["target"] = rx.sub(to, r["target"])
    # Reviewed by hand (docs/text/i18n/overrides_<lang>.tsv: ko<TAB>target): always wins over a reply.
    for o in read_tsv(os.path.join(I18N, f"overrides_{lang}.tsv")):
        for sid, ko in src.items():
            if ko == o["ko"]:
                rows[sid] = {"sid": sid, "status": "ok", "ko": ko, "target": o["target"]}
    stats = {"ok": 0, "bad": 0, "missing": 0}
    for sid in src:
        r = rows[sid]
        stats["ok" if r["status"] == "ok" else "missing" if r["status"] == "missing" else "bad"] += 1
    with open(table, "w", encoding="utf-8", newline="\n") as fh:
        fh.write("sid\tstatus\tko\ttarget\n")
        for sid in src:
            r = rows[sid]
            fh.write(f"{sid}\t{r['status']}\t{r['ko']}\t{r['target']}\n")
    bads = {}
    for r in rows.values():
        if r["status"].startswith("bad:"):
            bads[r["status"]] = bads.get(r["status"], 0) + 1
    print(lang, what, stats, "of", len(src), bads)


if __name__ == "__main__":
    main()
