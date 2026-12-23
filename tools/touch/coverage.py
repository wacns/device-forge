"""What the test fingers saw and touched, put together (docs/TESTING.md line 4).

    python tools/touch/coverage.py [Logs] [--prefix touch_] [--all]

Reads coverage_*.tsv of every run folder (Client/TouchDriver.Cover.cs writes them). Lists each kind of control that was on a
screen and that no player touched; one with a line in reasons.txt is listed apart. Exit code 1 when one is left without a reason.
"""
import argparse
import pathlib
import re
import sys

HERE = pathlib.Path(__file__).resolve().parent


def reasons(path):
    out = {}
    for line in path.read_text(encoding="utf-8").splitlines():
        if line.startswith("#") or "\t" not in line:
            continue
        name, why = line.split("\t", 1)
        out[name.strip()] = why.strip()
    return out


NEWS = re.compile(r"^\? .*@ #(sheet|modal-overlay)/.*(VisualElement/){3}VisualElement$|^\? .*#wire-strip$")


def kind(name):
    """Every news line is the same kind of row, and so is every countdown on Home."""
    if name.startswith("timer-"):
        return "timer-*"
    return "news-row" if NEWS.match(name) else name


def collect(logs, prefix):
    seen = {}
    runs = 0
    for folder in sorted(p for p in logs.iterdir() if p.is_dir() and p.name.startswith(prefix)):
        files = sorted(folder.glob("coverage_*.tsv"))
        runs += bool(files)
        for f in files:
            for line in f.read_text(encoding="utf-8", errors="replace").splitlines():
                parts = line.split("\t")
                if len(parts) < 4 or not parts[1].isdigit() or not parts[2].isdigit():
                    continue
                parts[0] = kind(parts[0])
                e = seen.setdefault(parts[0], {"seen": 0, "touched": 0, "where": parts[3], "by": set()})
                e["seen"] += int(parts[1])
                e["touched"] += int(parts[2])
                if int(parts[2]):
                    e["by"].add(folder.name)
    return seen, runs


def main():
    a = argparse.ArgumentParser()
    a.add_argument("logs", nargs="?", default=str(HERE.parent.parent / "Logs"))
    a.add_argument("--prefix", default="touch_")
    a.add_argument("--all", action="store_true", help="also list what was touched, and by which player")
    args = a.parse_args()
    logs = pathlib.Path(args.logs)
    if not logs.is_dir():
        print("no folder", logs)
        return 2
    seen, runs = collect(logs, args.prefix)
    if not seen:
        print("no coverage files under", logs)
        return 2
    why = reasons(HERE / "reasons.txt")
    left = {k: v for k, v in seen.items() if v["touched"] == 0}
    open_ = {k: v for k, v in left.items() if k not in why}
    print(f"{runs} players saw {len(seen)} kinds of controls and touched {len(seen) - len(left)}.")
    for title, part in (("NEVER TOUCHED, no reason given", open_), ("never touched, with a reason", {k: v for k, v in left.items() if k in why})):
        if not part:
            continue
        print(f"\n{title}: {len(part)}")
        for k in sorted(part, key=lambda n: (part[n]["where"], n)):
            print(f"  {part[k]['where'] or '-':<28} {k}" + (f"   ({why[k]})" if k in why else ""))
    unnamed = sorted(k for k in seen if k.startswith("? "))
    if unnamed:
        print(f"\ncontrols without a name: {len(unnamed)}")
        for k in unnamed:
            print(f"  {seen[k]['where'] or '-':<28} {k[2:]}")
    if args.all:
        print("\ntouched:")
        for k in sorted(seen):
            if seen[k]["touched"]:
                print(f"  {k:<40} {seen[k]['touched']:>5}  {', '.join(sorted(seen[k]['by']))}")
    return 1 if open_ else 0


if __name__ == "__main__":
    sys.exit(main())
