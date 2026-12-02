"""12-01 i18n: Gemini prompt batches for one language.

  python -I -B tools/i18n/prep.py <lang> glossary   -> the game's terms first (docs/text/terms.tsv), one fixed rendering each
  python -I -B tools/i18n/prep.py <lang> strings    -> every whole/template string of docs/text/i18n/source.tsv not yet done

Rows already OK in docs/text/i18n/<lang>.tsv (or glossary_<lang>.tsv) are skipped, so a re-run after collect.py prepares only
what is left (missing, bad format). Prompts go to C:/UnityClone/ego/gemini-i18n-1201/prompts/<lang>-<what>/batch_NNN.txt with
manifest.json (batch -> sids). Colour/bold tags travel as ⟦c=..⟧ ⟦/c⟧ ⟦b⟧ ⟦/b⟧ markers (the web reply drops real tags).
Non-English languages get the English translation as a reference column once en.tsv has it.
"""
import datetime, json, os, re, sys

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
I18N = os.path.join(REPO, "docs", "text", "i18n")
OUTROOT = "C:/UnityClone/ego/gemini-i18n-1201/prompts/"
BATCH = {"glossary": 130, "strings": 90}

LANGS = {
    "en": ("English", "US English spelling. Title Case only for proper nouns and window titles."),
    "zh-Hans": ("Simplified Chinese (zh-CN)", "Use the established Diablo/ARPG terms of the Chinese release (普通/魔法/稀有/传奇...). Full-width punctuation in sentences, keep the given symbols."),
    "ru": ("Russian", "Use established Russian ARPG terms. Mind case agreement with numbers; avoid forms that break with {0}: prefer 'Убито: {0}' style."),
    "ja": ("Japanese", "Use established Japanese ARPG terms (katakana for rarities where usual). です/ます in help text, plain style in lore."),
    "de": ("German", "Use established German ARPG terms. Keep labels compact; prefer short compounds."),
    "fr": ("French", "Use established French ARPG terms. Non-breaking-space rules may be ignored; keep symbols as given."),
    "es": ("Spanish (Spain)", "Use established Spanish ARPG terms; neutral wording understood in Latin America too."),
    "pt-BR": ("Brazilian Portuguese", "Use established Brazilian ARPG terms."),
    "zh-Hant": ("Traditional Chinese (zh-TW)", "Use Taiwan terms and characters, not a character-by-character conversion of Simplified."),
    "pl": ("Polish", "Use established Polish ARPG terms; avoid number agreement traps with {0}."),
    "tr": ("Turkish", "Use established Turkish ARPG terms; avoid suffix traps with {0} (write 'Seviye: {0}')."),
    "uk": ("Ukrainian", "Use established Ukrainian ARPG terms."),
    "it": ("Italian", "Use established Italian ARPG terms."),
}


def enc(s):
    s = re.sub(r"<color=([^>]*)>", r"⟦c=\1⟧", s)
    return s.replace("</color>", "⟦/c⟧").replace("<b>", "⟦b⟧").replace("</b>", "⟦/b⟧")


def read_tsv(path):
    if not os.path.exists(path):
        return []
    lines = open(path, encoding="utf-8").read().split("\n")
    head = lines[0].split("\t")
    return [dict(zip(head, l.split("\t"))) for l in lines[1:] if l]


def main():
    lang, what = sys.argv[1], sys.argv[2]
    name, note = LANGS[lang]
    guide = open(os.path.join(I18N, "translation_guide.md"), encoding="utf-8").read()
    if what == "glossary":
        done = {r["sid"] for r in read_tsv(os.path.join(I18N, f"glossary_{lang}.tsv")) if r.get("status") == "ok"}
        # curated terms only: the auto-mined ones are common words ("있습니다"), harmful as mandatory renderings
        rows = [{"sid": "g%03d" % i, "ctx": r["category"], "text": r["term"]}
                for i, r in enumerate(read_tsv(os.path.join(REPO, "docs", "text", "terms.tsv")), 1) if r["category"] not in ("auto", "retired")]
        task = (f"Below is the glossary of a Korean game. Give each term ONE fixed {name} rendering for the whole game. "
                "Columns: id, category, Korean term" + (", English rendering (reference)" if lang != "en" else "") + ". "
                "Category tells system words (stat, rarity, element, menu) from proper nouns (class, skill, place, boss, rune).")
    else:
        done = {r["sid"] for r in read_tsv(os.path.join(I18N, f"{lang}.tsv")) if r.get("status") == "ok"}
        rows = [{"sid": r["sid"], "ctx": r["kind"] + " " + r["where"].split(" ")[0], "text": r["text"]}
                for r in read_tsv(os.path.join(I18N, "source.tsv")) if r["kind"] in ("whole", "template")]
        task = (f"Translate the Korean game text below into {name}. Columns: id, context (kind and source file), Korean text"
                + (", English translation (reference for meaning only)" if lang != "en" else "") + ".")
    en = {}
    if lang != "en":
        src = f"glossary_en.tsv" if what == "glossary" else "en.tsv"
        en = {r["sid"]: r["target"] for r in read_tsv(os.path.join(I18N, src)) if r.get("status") == "ok"}
    gloss = ""
    if what == "strings":
        g = read_tsv(os.path.join(I18N, f"glossary_{lang}.tsv"))
        curated = {"g%03d" % i for i, r in enumerate(read_tsv(os.path.join(REPO, "docs", "text", "terms.tsv")), 1) if r["category"] not in ("auto", "retired")}
        pairs = [f"{r['ko']} = {r['target']}" for r in g if r.get("status") == "ok" and r["sid"] in curated]
        if pairs:
            gloss = "\n\nGLOSSARY (mandatory):\n" + "\n".join(pairs)
    todo = [r for r in rows if r["sid"] not in done]
    out = OUTROOT + f"{lang}-{what}/"
    os.makedirs(out, exist_ok=True)
    for f in os.listdir(out):
        if f.startswith("batch_"):
            os.remove(out + f)
    n = BATCH[what]
    manifest = {}
    for b in range(0, len(todo), n):
        chunk = todo[b:b + n]
        num = b // n + 1
        lines = []
        for r in chunk:
            cols = [r["sid"], r["ctx"], enc(r["text"])]
            if lang != "en":
                cols.append(enc(en.get(r["sid"], "")))
            lines.append("\t".join(cols))
        body = (guide + f"\n\nTARGET LANGUAGE: {name}. {note}\n\n" + task + gloss +
                "\n\nOutput only `id<TAB>translation` lines, same order, every id.\n\n" + "\n".join(lines) + "\n")
        open(out + "batch_%03d.txt" % num, "w", encoding="utf-8", newline="\n").write(body)
        manifest[num] = [r["sid"] for r in chunk]
    # a round mark keeps each prep's replies apart (send.mjs names them <round>_batch_NNN.txt; collect reads them in order)
    json.dump({"round": datetime.datetime.now().strftime("%m%d%H%M"), "batches": manifest}, open(out + "manifest.json", "w", encoding="utf-8"))
    print(lang, what, "todo", len(todo), "of", len(rows), "batches", len(manifest), "->", out)


if __name__ == "__main__":
    main()
