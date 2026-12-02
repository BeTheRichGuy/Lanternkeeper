"""12-01 i18n: the daily translation run (희승: "Gemini로 매일매일 조금씩 각종 언어별로 한도 다될때까지").

  python -I -B tools/i18n/daily.py            # what Windows Task Scheduler runs once a day

Order (docs/specs/2026-12-01-localization.md): each language's glossary, then its strings; English first, since every other
language gets the English line as a reference. For each step: prep.py -> send.mjs through ego-browser (Gemini web, free
자동 모드) -> collect.py. It stops at Gemini's daily limit, then rebuilds the game's language files (build_runtime.py) and
appends a line to docs/text/i18n/daily_log.md. Nothing is committed: a Claude session reviews and commits.
One run at a time (lock file); a step that left nothing to do is skipped.
"""
import datetime, json, os, subprocess, sys

sys.stdout.reconfigure(encoding="utf-8")
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.normpath(os.path.join(HERE, "..", ".."))
I18N = os.path.join(REPO, "docs", "text", "i18n")
EGO = "C:/UnityClone/ego/gemini-i18n-1201/"
LOCK = EGO + "daily.lock"
ORDER = ["en", "zh-Hans", "ru", "ja", "de", "fr", "es", "pt-BR", "zh-Hant", "pl", "tr", "uk", "it"]
SPACE = 12  # the ego task space opened for this work; a new one is made if it is gone


def py(*args):
    r = subprocess.run([sys.executable, "-I", "-B", os.path.join(HERE, args[0])] + list(args[1:]), capture_output=True, text=True, encoding="utf-8")
    return (r.stdout or "") + (r.stderr or "")


def send(job):
    runner = EGO + "run-daily.mjs"
    with open(runner, "w", encoding="utf-8") as fh:
        fh.write("const all = await listTaskSpaces();\n"
                 f"globalThis.SPACE = all.find(s => s.id === {SPACE}) ? {SPACE} : 'gemini i18n daily';\n"
                 f"globalThis.JOBS = {json.dumps([job])};\nglobalThis.MAXSEND = 200;\n"
                 f"globalThis.RAW = {json.dumps(os.path.join(I18N, 'raw').replace(os.sep, '/') + '/')};\n"
                 f"await import('file:///{EGO}send.mjs');\n")
    r = subprocess.run(["ego-browser", "nodejs", "-e", f"await import('file:///{runner}')"], capture_output=True, text=True,
                       encoding="utf-8", shell=True, timeout=6 * 3600)
    out = (r.stdout or "") + (r.stderr or "")
    return out, ("LIMITED" in out)


def todo(prep_out):
    # "en strings todo 120 of 2432 batches 2 -> ..."
    try:
        return int(prep_out.split(" todo ")[1].split(" ")[0])
    except (IndexError, ValueError):
        return -1


def main():
    if os.path.exists(LOCK):
        print("another run holds", LOCK); return
    open(LOCK, "w").write(str(os.getpid()))
    log, limited = [], False
    try:
        log.append(py("extract.py").strip())
        for lang in ORDER:
            for what in ("glossary", "strings"):
                if limited:
                    break
                p = py("prep.py", lang, what)
                n = todo(p)
                if n == 0:
                    continue
                if n < 0:
                    log.append(f"{lang} {what}: prep failed: {p.strip()[-300:]}"); continue
                out, limited = send(f"{lang}-{what}")
                c = py("collect.py", lang, what).strip()
                saved = out.count("saved ")
                log.append(f"{lang} {what}: sent {saved} batches" + (" (limit)" if limited else "") + f" | {c}")
                if what == "glossary" and not limited:
                    # the strings of this language need its glossary first; a second pass picks up glossary rows that failed
                    p2 = py("prep.py", lang, "glossary")
                    if todo(p2) > 0:
                        out2, limited = send(f"{lang}-glossary")
                        log.append(f"{lang} glossary retry: {py('collect.py', lang, 'glossary').strip()}")
            if limited:
                break
        # Glossary drift per language (termcheck.py): a summary line to review, never a change.
        for lang in ORDER:
            if os.path.exists(os.path.join(I18N, f"glossary_{lang}.tsv")):
                log.append(py("termcheck.py", lang).strip())
        log.append(py("build_runtime.py").strip())
        # The day's work lands on the checkout's branch so the next session starts from it (data only, never code).
        paths = ["docs/text/i18n", "IdleARPG/Assets/_Game/Resources/Locale"]
        subprocess.run(["git", "-C", REPO, "add", "--"] + paths, capture_output=True)
        c = subprocess.run(["git", "-C", REPO, "commit", "-m", "i18n daily run: Gemini translations collected and checked", "--"] + paths,
                           capture_output=True, text=True, encoding="utf-8")
        log.append("commit: " + ((c.stdout or c.stderr or "").strip().splitlines() or ["-"])[0])
    finally:
        os.remove(LOCK)
        stamp = datetime.datetime.now().strftime("%Y-%m-%d %H:%M")
        with open(os.path.join(I18N, "daily_log.md"), "a", encoding="utf-8") as fh:
            fh.write(f"\n## {stamp}\n" + "\n".join("- " + l.replace("\n", " / ") for l in log if l) + "\n")
        print("\n".join(log))


if __name__ == "__main__":
    main()
