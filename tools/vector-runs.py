#!/usr/bin/env python3
"""Summarize VECTOR run logs (JSON lines written by ArenaTelemetrySystem).

Usage:
  python3 tools/vector-runs.py <dir-or-files...> [--since YYYY-MM-DD] [--mode Arcade] [--json out.json] [--svg out.svg]
                                                  [--include-sandbox]

Default folder on Windows: %LOCALAPPDATA%\\VectorArena\\runs  (WSL: /mnt/c/Users/<you>/AppData/Local/VectorArena/runs).
Also reads simulator output (same format). Pure standard library.
"""
import argparse
import glob
import json
import os
import statistics
import sys
from collections import Counter, defaultdict


def load_runs(paths):
    files = []
    for p in paths:
        if os.path.isdir(p):
            files += sorted(glob.glob(os.path.join(p, "**", "*.jsonl"), recursive=True))
        else:
            files += sorted(glob.glob(p))
    runs = []
    for f in files:
        events = []
        with open(f, encoding="utf-8") as fh:
            for line in fh:
                line = line.strip()
                if not line:
                    continue
                try:
                    events.append(json.loads(line))
                except json.JSONDecodeError:
                    pass  # a crash mid-write leaves a partial last line
        if events and events[0].get("e") == "run_start":
            runs.append(Run(os.path.basename(f), events))
    return runs


class Run:
    def __init__(self, name, events):
        self.name = name
        self.events = events
        self.start = events[0]
        self.end = next((e for e in reversed(events) if e.get("e") == "run_end"), None)
        self.mode = self.start.get("mode", "?")
        self.voltage = self.start.get("voltage", 0)
        self.sandbox = bool(self.start.get("sandbox"))
        self.when = self.start.get("when", "")
        self.result = self.end.get("result") if self.end else "unfinished"
        self.wave = self.end.get("wave") if self.end else max([e.get("wave", 0) for e in events if e.get("e") == "wave_start"] or [0])
        self.duration = events[-1].get("t", 0.0)
        self.paused = sum(e.get("secs", 0.0) for e in events if e.get("e") == "resume")

    def of(self, kind):
        return [e for e in self.events if e.get("e") == kind]

    @property
    def group(self):
        if self.mode == "Story":
            return f"Story M{self.start.get('mission', '?')}"
        return f"{self.mode} V{self.voltage}"


def med(values):
    return statistics.median(values) if values else 0


def pct(n, d):
    return f"{100.0 * n / d:4.0f}%" if d else "   -"


def summarize(runs):
    out = {}
    lines = []
    w = lines.append
    total_play = sum(r.duration for r in runs)
    total_pause = sum(r.paused for r in runs)
    w(f"VECTOR run log summary: {len(runs)} runs, {total_play / 60:.1f} min played, {total_pause / 60:.1f} min paused")
    if runs:
        w(f"  from {min(r.when for r in runs)} to {max(r.when for r in runs)}")
    days = Counter(r.when[:10] for r in runs)
    if days:
        w("  sessions: " + ", ".join(f"{d} {n} runs" for d, n in sorted(days.items())))
    w("")

    groups = defaultdict(list)
    for r in runs:
        groups[r.group].append(r)
    w("== Runs by mode / VOLTAGE ==")
    w(f"  {'group':<14}{'runs':>5}{'med wave':>9}{'best':>6}{'med min':>8}  results")
    out["groups"] = {}
    for g in sorted(groups):
        rs = groups[g]
        waves = [r.wave for r in rs]
        res = Counter(r.result for r in rs)
        w(f"  {g:<14}{len(rs):>5}{med(waves):>9}{max(waves):>6}{med([r.duration for r in rs]) / 60:>8.1f}  " +
          ", ".join(f"{k} {v}" for k, v in res.most_common()))
        out["groups"][g] = {"runs": len(rs), "median_wave": med(waves), "best_wave": max(waves), "results": dict(res),
                            "death_waves": sorted(r.wave for r in rs if r.result == "death")}
    for g in sorted(groups):
        deaths = sorted(r.wave for r in groups[g] if r.result == "death")
        if deaths:
            hist = Counter(deaths)
            w(f"  {g} death waves: " + " ".join(f"w{k}x{v}" for k, v in sorted(hist.items())))
    w("")

    deaths = [r for r in runs if r.result in ("death", "failed") and r.end]
    killers = Counter(r.end.get("killer", "?") for r in deaths)
    w("== What killed you (last hit) ==")
    for k, v in killers.most_common(10):
        w(f"  {k:<22}{v:>4}  {pct(v, len(deaths))}")
    out["killers"] = dict(killers)
    w("")

    hit_n, hit_d = Counter(), Counter()
    for r in runs:
        for e in r.of("hit"):
            hit_n[e.get("src", "?")] += 1
            hit_d[e.get("src", "?")] += e.get("dmg", 0)
    total_hits = sum(hit_n.values())
    w(f"== Damage taken by source ({total_hits} hits) ==")
    for k, v in hit_d.most_common(12):
        w(f"  {k:<22}{hit_n[k]:>5} hits {v:>6.0f} dmg  {pct(hit_n[k], total_hits)}")
    out["damage_sources"] = {k: {"hits": hit_n[k], "damage": hit_d[k]} for k in hit_n}
    w("")

    wave_secs, wave_hits = defaultdict(list), defaultdict(list)
    for r in runs:
        if r.mode == "Story":
            continue
        for e in r.of("wave_clear"):
            wave_secs[e["wave"]].append(e.get("secs", 0))
            wave_hits[e["wave"]].append(e.get("hits", 0))
    if wave_secs:
        w("== Waves (cleared): median seconds / hits taken ==")
        row = []
        for wv in sorted(wave_secs):
            row.append(f"w{wv} {med(wave_secs[wv]):.0f}s/{statistics.mean(wave_hits[wv]):.1f}")
        for i in range(0, len(row), 8):
            w("  " + "  ".join(row[i:i + 8]))
        out["waves"] = {wv: {"median_secs": med(wave_secs[wv]), "mean_hits": statistics.mean(wave_hits[wv]), "n": len(wave_secs[wv])} for wv in wave_secs}
        w("")

    offered, picked, think = Counter(), Counter(), []
    for r in runs:
        for e in r.of("levelup_offer") + r.of("levelup_reroll"):
            for c in e.get("cards", []):
                offered[c.split("@")[0]] += 1
        for e in r.of("levelup_pick"):
            if e.get("pick"):
                picked[e["pick"]] += 1
            think.append(e.get("think", 0))
    if offered:
        w(f"== Level-up picks ({sum(picked.values())} picks, median think {med(think):.1f} s) ==")
        rates = sorted(offered, key=lambda k: -(picked[k] / offered[k]))
        for k in rates:
            w(f"  {k:<20} offered {offered[k]:>4}  picked {picked[k]:>4}  rate {pct(picked[k], offered[k])}")
        out["picks"] = {k: {"offered": offered[k], "picked": picked[k]} for k in offered}
        w("")

    fights = defaultdict(lambda: {"fights": 0, "won": 0, "secs": [], "hits": []})
    for r in runs:
        open_fights = {}
        for e in r.events:
            kind = e.get("e")
            if kind == "boss_start":
                open_fights[e["boss"]] = (e["t"], 0)
                fights[e["boss"]]["fights"] += 1
            elif kind == "hit":
                for b, (t0, n) in list(open_fights.items()):
                    open_fights[b] = (t0, n + 1)
            elif kind == "boss_end" and e["boss"] in open_fights:
                t0, n = open_fights.pop(e["boss"])
                f = fights[e["boss"]]
                f["won"] += 1
                f["secs"].append(e.get("secs", e["t"] - t0))
                f["hits"].append(n)
    if fights:
        w("== Bosses ==")
        for b, f in sorted(fights.items()):
            w(f"  {b:<10} fights {f['fights']:>3}  won {f['won']:>3}  median {med(f['secs']):>5.0f} s  hits taken {med(f['hits']):.0f}")
        out["bosses"] = {b: {"fights": f["fights"], "won": f["won"], "median_secs": med(f["secs"])} for b, f in fights.items()}
        w("")

    story = [r for r in runs if r.mode == "Story"]
    if story:
        missions = defaultdict(list)
        for r in story:
            missions[(r.start.get("mission", 0), r.start.get("missionId") or r.start.get("missionName", "?"))].append(r)
        w(f"== Story missions ({len(story)} attempts) ==")
        w(f"  {'mission':<22}{'tries':>6}{'clear':>6}{'fail':>5}{'left':>5}{'med time':>9}{'par':>6}{'hits':>6}{'ships':>6}  medals")
        out["story"] = {}
        for (num, mid), rs in sorted(missions.items()):
            res = Counter(r.result for r in rs)
            clears = [r for r in rs if r.result == "complete"]
            times = [(r.end.get("time") if r.end and "time" in r.end else r.duration) for r in clears]
            par = next((r.start.get("par") for r in rs if r.start.get("par")), 0) or 0
            hits = [r.end.get("hits", 0) for r in rs if r.end]
            ships = [r.end.get("shipsLost", 0) for r in rs if r.end]
            medals = Counter(m for r in clears for m in (r.end.get("medals") or []))
            left = res.get("left", 0) + res.get("abandoned", 0) + res.get("restart", 0) + res.get("unfinished", 0)
            label = f"M{num} {mid}"[:21]
            w(f"  {label:<22}{len(rs):>6}{len(clears):>6}{res.get('failed', 0):>5}{left:>5}"
              f"{(med(times) if times else 0):>8.0f}s{par:>5.0f}s{(statistics.mean(hits) if hits else 0):>6.1f}{sum(ships):>6}  "
              + (" ".join(f"{k} x{v}" for k, v in sorted(medals.items())) or "-"))
            out["story"][mid] = {"mission": num, "attempts": len(rs), "clears": len(clears), "results": dict(res),
                                 "median_time": med(times) if times else None, "par": par,
                                 "mean_hits": statistics.mean(hits) if hits else 0, "ships_lost": sum(ships), "medals": dict(medals)}
        w("  (time = mission clock of cleared attempts; hits = mean per attempt; ships = ships lost in all attempts)")
        w("")

    rw = Counter()
    for r in runs:
        for k in ("rewrite_start", "rewrite_done", "rewrite_cancel", "rewrite_reject", "ally_lost"):
            rw[k] += len(r.of(k))
    if sum(rw.values()):
        w("== REWRITE ==")
        w(f"  channels {rw['rewrite_start']}  done {rw['rewrite_done']}  cancelled {rw['rewrite_cancel']}  refused {rw['rewrite_reject']}"
          f"  allies lost {rw['ally_lost']}  ({rw['rewrite_done'] / max(1, len(runs)):.1f} rewrites per run)")
        out["rewrite"] = dict(rw)
        w("")

    kills = Counter()
    for r in runs:
        if r.end:
            for k, v in r.end.get("killsBy", {}).items():
                kills[k] += v
    if kills:
        tot = sum(kills.values())
        w(f"== Kills by weapon / ability ({tot}) ==")
        for k, v in kills.most_common(14):
            w(f"  {k:<18}{v:>6}  {pct(v, tot)}")
        out["kills_by"] = dict(kills)
        w("")

    kits = Counter((r.start.get("primary"), r.start.get("secondary"), r.start.get("ability"), r.start.get("ship")) for r in runs if r.mode != "Story")
    if kits:
        w("== Loadouts used ==")
        for (p, s, a, sh), v in kits.most_common(8):
            rs = [r for r in runs if (r.start.get("primary"), r.start.get("secondary"), r.start.get("ability"), r.start.get("ship")) == (p, s, a, sh)]
            w(f"  {p}/{s}/{a} {sh}: {v} runs, median wave {med([r.wave for r in rs])}")
    return lines, out


def to_svg(lines, path):
    height = 18 * len(lines) + 30
    width = max(60, max((len(l) for l in lines), default=60)) * 8.4 + 40
    esc = lambda s: s.replace("&", "&amp;").replace("<", "&lt;").replace(">", "&gt;")
    body = "\n".join(f'<text x="20" y="{24 + i * 18}" xml:space="preserve">{esc(l)}</text>' for i, l in enumerate(lines))
    with open(path, "w", encoding="utf-8") as fh:
        fh.write(f'<svg xmlns="http://www.w3.org/2000/svg" width="{width:.0f}" height="{height}">'
                 f'<rect width="100%" height="100%" fill="#0d1117"/>'
                 f'<g font-family="DejaVu Sans Mono, Consolas, monospace" font-size="14" fill="#d7e3f4">{body}</g></svg>')


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("paths", nargs="+")
    ap.add_argument("--since")
    ap.add_argument("--mode")
    ap.add_argument("--include-sandbox", action="store_true")
    ap.add_argument("--json")
    ap.add_argument("--svg")
    a = ap.parse_args()
    runs = load_runs(a.paths)
    if not a.include_sandbox:
        runs = [r for r in runs if not r.sandbox]
    if a.since:
        runs = [r for r in runs if r.when >= a.since]
    if a.mode:
        runs = [r for r in runs if r.mode.lower() == a.mode.lower()]
    if not runs:
        print("no runs found")
        return 1
    lines, out = summarize(runs)
    print("\n".join(lines))
    if a.json:
        with open(a.json, "w", encoding="utf-8") as fh:
            json.dump(out, fh, indent=1)
    if a.svg:
        to_svg(lines, a.svg)
    return 0


if __name__ == "__main__":
    sys.exit(main())
