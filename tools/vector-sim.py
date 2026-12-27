#!/usr/bin/env python3
"""VECTOR headless simulator driver: many batches in parallel processes, then a report.

Runs `ECS-Base.exe --simulate` (no window, no sound, no saves) once per batch, each batch
writing its own run logs (the same JSON lines as the real run log) into <out>/<batch>/.
Then it reads every log and reports death waves per skill, killers, pick -> outcome lift,
boss fight lengths, REWRITE use and run length (text, --json, and SVG charts with --svg).

  python3 tools/vector-sim.py run --exe <ECS-Base.exe> --out <dir> [--skills novice,average,skilled,expert]
         [--runs 20] [--procs 12] [--policy random] [--extra "--primary RayGun"] [--max-wave 40]
  python3 tools/vector-sim.py report <dir> [--json out.json] [--svg chartdir]

On WSL the exe is a Windows program: paths are handed over as Windows paths (wslpath -w).
Stdlib only.
"""
import argparse, json, os, statistics, subprocess, sys, time
from concurrent.futures import ThreadPoolExecutor
from collections import Counter, defaultdict

SKILLS = ["novice", "average", "skilled", "expert"]


def winpath(path):
    if os.name == "nt":
        return path
    try:
        return subprocess.check_output(["wslpath", "-w", os.path.abspath(path)], text=True).strip()
    except (OSError, subprocess.CalledProcessError):
        return path


def run_batches(args):
    os.makedirs(args.out, exist_ok=True)
    batches = []
    skills = [s for s in args.skills.split(",") if s]
    per = max(1, args.per_batch)
    for skill in skills:
        for start in range(0, args.runs, per):
            n = min(per, args.runs - start)
            seed = args.seed * 1000 + len(batches)
            name = f"{skill}-{args.policy}-{seed}"
            batches.append((skill, seed, n, name))
    exe = args.exe
    started = time.time()

    def one(batch):
        skill, seed, n, name = batch
        out = os.path.join(args.out, name)
        cmd = [exe, "--simulate", "--runs", str(n), "--seed", str(seed), "--skill", skill, "--policy", args.policy,
               "--out", winpath(out), "--max-wave", str(args.max_wave), "--max-minutes", str(args.max_minutes), "--label", args.label or skill]
        cmd += args.extra.split() if args.extra else []
        t0 = time.time()
        proc = subprocess.run(cmd, capture_output=True, text=True)
        summary = [l for l in proc.stdout.splitlines() if l.startswith("[sim] ") and " runs, " in l]
        return name, time.time() - t0, proc.returncode, summary[-1] if summary else proc.stdout[-300:] + proc.stderr[-300:]

    with ThreadPoolExecutor(max_workers=args.procs) as pool:
        for name, secs, code, line in pool.map(one, batches):
            print(f"{name:28s} {secs:6.1f}s exit {code}  {line}")
    wall = time.time() - started
    print(f"{len(batches)} batches, {args.runs * len(skills)} runs, {wall:.0f} s wall with {args.procs} processes")


def load_runs(root):
    runs = []
    for dirpath, _, files in os.walk(root):
        for f in sorted(files):
            if not f.endswith(".jsonl"):
                continue
            events = []
            with open(os.path.join(dirpath, f), encoding="utf-8") as fh:
                for line in fh:
                    line = line.strip()
                    if line:
                        try:
                            events.append(json.loads(line))
                        except ValueError:
                            pass
            if events and events[0].get("e") == "run_start":
                runs.append(events)
    return runs


def median(values, default=0):
    return statistics.median(values) if values else default


def analyse(runs):
    by_skill = defaultdict(list)
    for events in runs:
        start = events[0]
        end = next((e for e in reversed(events) if e.get("e") == "run_end"), None)
        if end is None:
            continue
        picks = [e["pick"] for e in events if e.get("e") == "levelup_pick" and e.get("pick")]
        offers = [c.split("@")[0] for e in events if e.get("e") == "levelup_offer" for c in e.get("cards", [])]
        bosses = [e for e in events if e.get("e") == "boss_end"]
        boss_starts = [e for e in events if e.get("e") == "boss_start"]
        rw = Counter(e["e"] for e in events if e.get("e", "").startswith("rewrite_"))
        by_skill[start.get("skill", "?")].append({
            "wave": end.get("wave", 0), "result": end.get("result"), "killer": end.get("killer"),
            "minutes": end.get("runClock", 0) / 60.0, "hits": end.get("hits", 0),
            "picks": picks, "offers": offers, "bosses": bosses, "bossStarts": boss_starts,
            "rewrites": rw.get("rewrite_done", 0), "rewriteStarts": rw.get("rewrite_start", 0),
            "damageBy": end.get("damageBy", {}), "killsBy": end.get("killsBy", {}),
            "primary": start.get("primary"), "policy": start.get("policy"),
        })
    report = {"skills": {}}
    order = [s for s in SKILLS if s in by_skill] + sorted(s for s in by_skill if s not in SKILLS)
    for skill in order:
        rs = by_skill[skill]
        waves = [r["wave"] for r in rs]
        killers = Counter(r["killer"] or "?" for r in rs if r["result"] == "death")
        boss_secs = defaultdict(list); boss_won = Counter(); boss_fought = Counter()
        for r in rs:
            for b in r["bossStarts"]:
                boss_fought[b.get("boss")] += 1
            for b in r["bosses"]:  # boss_end is only logged when the boss dies
                boss_won[b.get("boss")] += 1
                boss_secs[b.get("boss")].append(b.get("secs", 0))
        report["skills"][skill] = {
            "runs": len(rs), "medianWave": median(waves), "meanWave": round(statistics.mean(waves), 2) if waves else 0,
            "p10": sorted(waves)[len(waves) // 10] if waves else 0, "p90": sorted(waves)[min(len(waves) - 1, len(waves) * 9 // 10)] if waves else 0,
            "deathWaves": dict(sorted(Counter(waves).items())), "killers": dict(killers.most_common()),
            "medianMinutes": round(median([r["minutes"] for r in rs]), 2),
            "results": dict(Counter(r["result"] for r in rs)),
            "bosses": {k: {"fought": boss_fought[k], "won": boss_won[k], "medianSecs": round(median(boss_secs[k]), 1)} for k in boss_fought},
            "rewritesPerRun": round(statistics.mean([r["rewrites"] for r in rs]), 2) if rs else 0,
            "rewriteStartsPerRun": round(statistics.mean([r["rewriteStarts"] for r in rs]), 2) if rs else 0,
            "lift": pick_lift(rs),
        }
    return report


def pick_lift(rs):
    """Median death wave of runs that took an upgrade vs runs that were offered it and did not.
    Only meaningful with --policy random (picks are then not chosen by the run going well)."""
    lift = {}
    names = Counter(n for r in rs for n in set(r["offers"]))
    for name, offered in names.items():
        took = [r["wave"] for r in rs if name in r["picks"]]
        skipped = [r["wave"] for r in rs if name in r["offers"] and name not in r["picks"]]
        if len(took) >= 5 and len(skipped) >= 5:
            lift[name] = {"took": len(took), "skipped": len(skipped), "tookWave": median(took), "skippedWave": median(skipped),
                          "lift": round(median(took) - median(skipped), 2)}
    return dict(sorted(lift.items(), key=lambda kv: -kv[1]["lift"]))


def print_report(report):
    for skill, s in report["skills"].items():
        print(f"== {skill}: {s['runs']} runs, death wave median {s['medianWave']} (p10 {s['p10']}, p90 {s['p90']}), "
              f"median run {s['medianMinutes']} min, REWRITE {s['rewritesPerRun']}/run")
        print("   death waves: " + " ".join(f"w{w}x{n}" for w, n in s["deathWaves"].items()))
        print("   killers: " + ", ".join(f"{k} {v}" for k, v in list(s["killers"].items())[:8]))
        print("   bosses: " + ", ".join(f"{k} won {v['won']}/{v['fought']} med {v['medianSecs']}s" for k, v in s["bosses"].items()))
        lifts = list(s["lift"].items())
        if lifts:
            print("   pick lift (median wave took - skipped): " + ", ".join(f"{k} {v['lift']:+}" for k, v in lifts[:5]) +
                  " ... " + ", ".join(f"{k} {v['lift']:+}" for k, v in lifts[-4:]))


# ---- SVG charts (no matplotlib on this machine; ffmpeg turns the SVG into a PNG) ----
COLORS = {"novice": "#7aa6c2", "average": "#3f7fbf", "skilled": "#e08a2c", "expert": "#c2423a"}


def svg_death_waves(report, path, title="Simulated runs: wave reached, by pilot skill"):
    skills = list(report["skills"].keys())
    max_wave = max([max(map(int, s["deathWaves"].keys()), default=1) for s in report["skills"].values()] + [10])
    W, H, L, R, T, B = 1600, 900, 110, 40, 110, 110
    pw, ph = W - L - R, H - T - B
    # share of runs that reached at least wave w
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" font-family="Liberation Sans, Arial, sans-serif">',
           f'<rect width="{W}" height="{H}" fill="#ffffff"/>',
           f'<text x="{L}" y="52" font-size="34" font-weight="bold" fill="#1d2433">{title}</text>',
           f'<text x="{L}" y="88" font-size="22" fill="#5a6475">Share of runs still alive at the start of each wave (Arcade, VOLTAGE 0, headless bot)</text>']
    for i in range(0, 101, 25):
        y = T + ph - ph * i / 100
        out.append(f'<line x1="{L}" y1="{y:.1f}" x2="{L + pw}" y2="{y:.1f}" stroke="#e3e6eb"/>')
        out.append(f'<text x="{L - 14}" y="{y + 7:.1f}" font-size="20" text-anchor="end" fill="#5a6475">{i}%</text>')
    for w in range(0, max_wave + 1, 5):
        x = L + pw * w / max_wave
        out.append(f'<line x1="{x:.1f}" y1="{T}" x2="{x:.1f}" y2="{T + ph}" stroke="#f0f2f5"/>')
        out.append(f'<text x="{x:.1f}" y="{T + ph + 32}" font-size="20" text-anchor="middle" fill="#5a6475">{w}</text>')
    out.append(f'<text x="{L + pw / 2}" y="{H - 30}" font-size="22" text-anchor="middle" fill="#1d2433">wave</text>')
    for k, boss_wave in enumerate(range(5, max_wave + 1, 5)):
        x = L + pw * boss_wave / max_wave
        out.append(f'<line x1="{x:.1f}" y1="{T}" x2="{x:.1f}" y2="{T + ph}" stroke="#b8bfca" stroke-dasharray="6,6"/>')
    out.append(f'<text x="{L + pw * 5 / max_wave + 8:.1f}" y="{T + 24}" font-size="18" fill="#7b8494">dashed = boss waves</text>')
    for idx, skill in enumerate(skills):
        s = report["skills"][skill]
        total = s["runs"]
        died = {int(w): n for w, n in s["deathWaves"].items()}
        pts = []
        alive = total
        for w in range(1, max_wave + 1):
            pts.append((w, alive / total if total else 0))
            alive -= died.get(w, 0)
        color = COLORS.get(skill, "#555")
        d = " ".join(f"{'M' if i == 0 else 'L'}{L + pw * w / max_wave:.1f},{T + ph - ph * v:.1f}" for i, (w, v) in enumerate(pts))
        out.append(f'<path d="{d}" fill="none" stroke="{color}" stroke-width="5"/>')
        lx, ly = L + pw - 360, T + 40 + idx * 40
        out.append(f'<rect x="{lx}" y="{ly - 16}" width="28" height="8" fill="{color}"/>')
        out.append(f'<text x="{lx + 40}" y="{ly - 6}" font-size="22" fill="#1d2433">{skill}: median wave {s["medianWave"]} ({total} runs)</text>')
    out.append("</svg>")
    with open(path, "w", encoding="utf-8") as fh:
        fh.write("\n".join(out))


def svg_bars(rows, path, title, subtitle, unit="", color="#3f7fbf"):
    """Horizontal bars: rows = [(label, value)]; negative values go left of the zero line."""
    W = 1600
    H = max(400, 150 + 44 * len(rows))
    L, R = 560, 160
    vmin = min([0] + [v for _, v in rows]); vmax = max([0] + [v for _, v in rows]) or 1
    span = (vmax - vmin) or 1
    pw = W - L - R
    zero = L + pw * (0 - vmin) / span
    out = [f'<svg xmlns="http://www.w3.org/2000/svg" width="{W}" height="{H}" font-family="Liberation Sans, Arial, sans-serif">',
           f'<rect width="{W}" height="{H}" fill="#ffffff"/>',
           f'<text x="40" y="52" font-size="34" font-weight="bold" fill="#1d2433">{title}</text>',
           f'<text x="40" y="88" font-size="22" fill="#5a6475">{subtitle}</text>',
           f'<line x1="{zero:.1f}" y1="110" x2="{zero:.1f}" y2="{H - 20}" stroke="#9aa3b0"/>']
    for i, (label, v) in enumerate(rows):
        y = 120 + i * 44
        x0 = L + pw * (min(v, 0) - vmin) / span
        w = pw * abs(v) / span
        fill = color if v >= 0 else "#c2423a"
        out.append(f'<text x="{L - 16}" y="{y + 25}" font-size="22" text-anchor="end" fill="#1d2433">{label}</text>')
        out.append(f'<rect x="{x0:.1f}" y="{y + 6}" width="{max(w, 1.5):.1f}" height="28" fill="{fill}"/>')
        tx = (x0 + w + 10) if v >= 0 else (x0 - 10)
        anchor = "start" if v >= 0 else "end"
        out.append(f'<text x="{tx:.1f}" y="{y + 27}" font-size="20" text-anchor="{anchor}" fill="#1d2433">{v:g}{unit}</text>')
    out.append("</svg>")
    with open(path, "w", encoding="utf-8") as fh:
        fh.write("\n".join(out))


def write_svgs(report, folder):
    os.makedirs(folder, exist_ok=True)
    svg_death_waves(report, os.path.join(folder, "sim-death-waves.svg"))
    killers = Counter()
    for s in report["skills"].values():
        killers.update(s["killers"])
    total = sum(killers.values()) or 1
    svg_bars([(k, round(100 * v / total, 1)) for k, v in killers.most_common(14)], os.path.join(folder, "sim-killers.svg"),
             "Simulated runs: what landed the last hit", f"All skills, {total} deaths", unit="%")
    for skill, s in report["skills"].items():
        if s["lift"]:
            rows = [(k, v["lift"]) for k, v in s["lift"].items()]
            svg_bars(rows, os.path.join(folder, f"sim-lift-{skill}.svg"), f"Pick lift ({skill} bot, random picks)",
                     "Median wave reached: runs that took the card minus runs that were offered it and passed", unit=" w")


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = ap.add_subparsers(dest="cmd", required=True)
    r = sub.add_parser("run")
    r.add_argument("--exe", required=True); r.add_argument("--out", required=True)
    r.add_argument("--skills", default=",".join(SKILLS)); r.add_argument("--runs", type=int, default=20)
    r.add_argument("--per-batch", type=int, default=5); r.add_argument("--procs", type=int, default=max(1, (os.cpu_count() or 4) // 2))
    r.add_argument("--policy", default="random"); r.add_argument("--seed", type=int, default=1)
    r.add_argument("--max-wave", type=int, default=40); r.add_argument("--max-minutes", type=float, default=30)
    r.add_argument("--extra", default=""); r.add_argument("--label", default="")
    p = sub.add_parser("report")
    p.add_argument("dir"); p.add_argument("--json"); p.add_argument("--svg")
    args = ap.parse_args()
    if args.cmd == "run":
        run_batches(args)
        return
    report = analyse(load_runs(args.dir))
    print_report(report)
    if args.json:
        with open(args.json, "w", encoding="utf-8") as fh:
            json.dump(report, fh, indent=1)
    if args.svg:
        write_svgs(report, args.svg)


if __name__ == "__main__":
    main()
