"""12-01 i18n: how often a translated line misses the glossary's word for a game term it carries.

  python -I -B tools/i18n/termcheck.py <lang> [--detail]

For each glossary term (docs/text/i18n/glossary_<lang>.tsv), the OK lines of <lang>.tsv whose Korean holds the term (and
no longer glossary term containing it) are counted, and those whose translation lacks the glossary rendering. Terms
with at least 3 misses and over 30% missed are listed: lines translated before the glossary, or a reply that drifted
(English 12-01: 각인 Imprint/Sigil/Brand, 도감 Codex/Bestiary). Fix with replace_<lang>.tsv or overrides_<lang>.tsv.
Prints one summary line (daily.py logs it); --detail adds two examples per term.
"""
import os, sys

sys.stdout.reconfigure(encoding="utf-8")
I18N = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "docs", "text", "i18n")


def rows(path):
    if not os.path.exists(path):
        return []
    lines = open(path, encoding="utf-8").read().split("\n")[1:]
    return [l.split("\t") for l in lines if l.count("\t") >= 3]


INFLECTED = {"ru", "uk", "pl", "tr", "de", "it", "es", "fr", "pt-BR"}


def has(lang, line, term):
    """The term in the line; for an inflected language each word by its stem (Атака / Атаки, 12-01 ru run)."""
    line, term = line.lower(), term.lower()
    if lang not in INFLECTED:
        return term in line
    return all(w[:max(3, len(w) - 2)] in line for w in term.split())


def main():
    lang, detail = sys.argv[1], "--detail" in sys.argv
    gl = {f[2]: f[3] for f in rows(os.path.join(I18N, f"glossary_{lang}.tsv")) if f[1] == "ok" and f[3]}
    table = [f for f in rows(os.path.join(I18N, f"{lang}.tsv")) if f[1] == "ok"]
    drift = []
    for ko, target in gl.items():
        if len(ko) < 2:
            continue  # one-syllable terms sit inside too many other words
        longer = [k for k in gl if k != ko and ko in k]
        n, misses = 0, []
        for f in table:
            if ko in f[2] and not any(l in f[2] for l in longer):
                n += 1
                if not has(lang, f[3], target):
                    misses.append(f)
        if len(misses) >= 3 and len(misses) > 0.3 * n:
            drift.append((ko, target, len(misses), n, misses[:2]))
    drift.sort(key=lambda d: -d[2])
    print(f"{lang} terms: {len(drift)} of {len(gl)} drift" + ("" if not drift else
          " (" + ", ".join(f"{ko}={t} {m}/{n}" for ko, t, m, n, _ in drift[:8]) + ")"))
    if detail:
        for ko, t, m, n, ex in drift:
            for f in ex:
                print(f"  {ko}={t}: {f[2][:50]} => {f[3][:80]}")
    # Skill names (Sim/SkillData.cs): each line is translated on its own, so a modifier's line may name its skill another
    # way (English 12-01: "Rain of Arrows" for Arrow Rain, "Venom Dart" for Venom Arrow).
    where = {f[4]: f[3] for f in (l.split("\t") for l in open(os.path.join(I18N, "source.tsv"), encoding="utf-8").read().split("\n")[1:]) if len(f) >= 5}
    by_ko = {f[2]: f[3] for f in table}
    names = {ko: t for ko, t in by_ko.items() if "Sim/SkillData.cs" in where.get(ko, "") and 2 <= len(ko) <= 9 and t}
    off = []
    for ko, name in names.items():
        longer = [k for k in names if k != ko and ko in k]
        n = sum(1 for k in by_ko if k != ko and ko in k and not any(l in k for l in longer))
        m = [k for k in by_ko if k != ko and ko in k and not any(l in k for l in longer) and not has(lang, by_ko[k], name)]
        if len(m) >= 2 and len(m) > 0.3 * n:
            off.append((ko, name, len(m), n, m[:2]))
    off.sort(key=lambda d: -d[2])
    print(f"{lang} skill names: {len(off)} of {len(names)} drift" + ("" if not off else
          " (" + ", ".join(f"{ko}={t} {m}/{n}" for ko, t, m, n, _ in off[:8]) + ")"))
    if detail:
        for ko, t, m, n, ex in off:
            for k in ex:
                print(f"  {ko}={t}: {k[:50]} => {by_ko[k][:80]}")


if __name__ == "__main__":
    main()
