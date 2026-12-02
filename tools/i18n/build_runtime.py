"""12-01 i18n: the game's language files from the checked tables.

  python -I -B tools/i18n/build_runtime.py

For each docs/text/i18n/<lang>.tsv, the ok rows become IdleARPG/Assets/_Game/Resources/Locale/<lang>.txt (`ko<TAB>target`,
\\n \\t \\\\ escaped as in the tables). A language ships only when at least SHIP of its whole strings are ok: the game
offers every language that has a file and picks the player's system language by itself, so a half-done table would show
a half-Korean game. Below the bar its file is removed and the coverage is printed.
"""
import os, sys

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
I18N = os.path.join(REPO, "docs", "text", "i18n")
OUT = os.path.join(REPO, "IdleARPG", "Assets", "_Game", "Resources", "Locale")
SHIP = 0.90


def read_tsv(path):
    lines = open(path, encoding="utf-8").read().split("\n")
    head = lines[0].split("\t")
    return [dict(zip(head, l.split("\t"))) for l in lines[1:] if l]


def main():
    os.makedirs(OUT, exist_ok=True)
    kinds = {r["sid"]: r["kind"] for r in read_tsv(os.path.join(I18N, "source.tsv"))}
    whole = sum(1 for k in kinds.values() if k == "whole")
    for f in sorted(os.listdir(I18N)):
        if not f.endswith(".tsv") or f.startswith(("glossary_", "source", "overrides_", "replace_")):
            continue
        lang = f[:-4]
        rows = [r for r in read_tsv(os.path.join(I18N, f)) if r["status"] == "ok" and r["sid"] in kinds]
        ok_whole = sum(1 for r in rows if kinds[r["sid"]] == "whole")
        cover = ok_whole / max(1, whole)
        path = os.path.join(OUT, lang + ".txt")
        if cover < SHIP:
            for p in (path, path + ".meta"):
                if os.path.exists(p):
                    os.remove(p)
            print(f"{lang}: {cover:.1%} of whole strings ok - not shipped")
            continue
        with open(path, "w", encoding="utf-8", newline="\n") as fh:
            for r in rows:
                fh.write(r["ko"] + "\t" + r["target"] + "\n")
            # The glossary as "@" lines: Loc fills templates and translates leftover words with it first.
            gpath = os.path.join(I18N, f"glossary_{lang}.tsv")
            if os.path.exists(gpath):
                for g in read_tsv(gpath):
                    if g["status"] == "ok" and g["target"]:
                        fh.write("@" + g["ko"] + "\t" + g["target"] + "\n")
        if not os.path.exists(path + ".meta"):  # Unity's text asset importer record, made once so the guid stays
            import uuid
            with open(path + ".meta", "w", encoding="utf-8", newline="\n") as fh:
                fh.write(f"fileFormatVersion: 2\nguid: {uuid.uuid4().hex}\nTextScriptImporter:\n  externalObjects: {{}}\n"
                         "  userData: \n  assetBundleName: \n  assetBundleVariant: \n")
        print(f"{lang}: {cover:.1%} ok, {len(rows)} lines -> {path}")


if __name__ == "__main__":
    main()
