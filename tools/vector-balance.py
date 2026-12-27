#!/usr/bin/env python3
"""VECTOR balance math model.

Reads the game's REAL numbers (exported by the game itself, so it never drifts from the code):
  ECS-Base.exe --balance-export balance.json        (headless, no window, no sound)
and optionally simulator logs (tools/vector-sim.py output) for the level reached per wave.

  python3 tools/vector-balance.py balance.json [--sim <sim dir>] [--html report.html] [--svg chartdir] [--json flags.json]

It reports and flags:
  * DPS per weapon (single target and crowd) x RapidFire / PowerShot ranks; outliers > 1.5x or < 0.6x the median
  * what one rank of RapidFire / PowerShot is worth on each weapon (flags ranks worth < 5%)
  * cards that do nothing for a loadout (projectile-only cards with ray / pulse / mine weapons ...)
  * shots-to-kill per enemy (breakpoints: a rank that saves a whole shot is a cliff)
  * threat vs power by wave (enemy health per second the wave asks for vs the build's DPS)
  * ability casts per minute with AbilityCapacitor, ship health / damage deltas, VOLTAGE threat multipliers
Assumptions are named in the report (crowd hit counts, typical build). Stdlib only.
"""
import argparse, json, math, os, statistics
from collections import defaultdict

# How many enemies one trigger pull typically hits in a crowd (assumption, stated in the report).
CROWD_HITS = {"projectile": 1.0, "ray": 2.0, "pulse": 3.0, "mine": 2.0}
CROWD_WEAPON = {"Piercer": 2.0, "Ricochet": 1.8, "ArcGun": 1 + 2 * .62, "Splitter": 1.6, "Boomerang": 1.6, "OrbitShot": 1.0, "Lance": 2.5}

# Cards that only touch projectile rounds (ArenaShotUpgrades.ApplyToProjectile, the projectile branch of FireWeapon).
PROJECTILE_ONLY = ["SpreadShot", "PiercingRounds", "SwiftBolts", "LargerShots", "LongerRange", "BouncingShots", "CriticalShot",
                   "Execution", "Momentum", "CloseQuarters", "Knockback", "ExplosiveShots", "HomingShots", "SplittingShots", "Crossfire"]
AREA_ONLY = ["BlastRadius"]  # pulse / mine weapons and the BOMB ability


def load(path):
    with open(path, encoding="utf-8") as fh:
        return json.load(fh)


def weapon_rows(data):
    rows = []
    for w in data["weapons"]:
        per_pull = w["projectiles"] * w["burst"]
        single = [w["damageByPowerRank"][0] * per_pull / cd for cd in w["cooldownByFireRank"]]
        power = [d * per_pull / w["cooldownByFireRank"][0] for d in w["damageByPowerRank"]]
        crowd_hits = CROWD_WEAPON.get(w["id"], CROWD_HITS.get(w["kind"], 1.0))
        # Burst Shot: 3 rounds per pull, the cooldown is the whole cycle (ArenaShotUpgrades.AdvanceBurst)
        rows.append({
            "id": w["id"], "name": w["name"], "kind": w["kind"], "starter": w["starter"], "range": round(w["range"]),
            "damage": w["damageByPowerRank"][0], "cooldown": w["cooldown"], "perPull": per_pull,
            "dps": single[0], "crowdDps": single[0] * crowd_hits, "crowdHits": crowd_hits,
            "rapidStep": [(single[i + 1] / single[i] - 1) for i in range(4)],
            "powerStep": [(power[i + 1] / power[i] - 1) for i in range(4)],
            "dpsMax": w["damageByPowerRank"][4] * per_pull / w["cooldownByFireRank"][4],
            "hitDamage": w["damageByPowerRank"],
        })
    med = statistics.median(r["dps"] for r in rows)
    med_crowd = statistics.median(r["crowdDps"] for r in rows)
    for r in rows:
        r["dpsRatio"] = r["dps"] / med
        r["crowdRatio"] = r["crowdDps"] / med_crowd
    return rows, med, med_crowd


def flags_for(data, rows):
    flags = []
    for r in rows:
        if r["dpsRatio"] > 1.5 and r["crowdRatio"] > 1.5:
            flags.append(("outlier-high", r["id"], f"{r['name']}: {r['dps']:.1f} DPS single / {r['crowdDps']:.1f} crowd = {r['dpsRatio']:.2f}x / {r['crowdRatio']:.2f}x the median"))
        if r["dpsRatio"] < .6 and r["crowdRatio"] < .6:
            flags.append(("outlier-low", r["id"], f"{r['name']}: {r['dps']:.1f} DPS single / {r['crowdDps']:.1f} crowd = {r['dpsRatio']:.2f}x / {r['crowdRatio']:.2f}x the median"))
        if r["rapidStep"][0] < .05:
            flags.append(("weak-rank", "RapidFire@" + r["id"], f"RAPID FIRE on {r['name']}: +{100 * r['rapidStep'][0]:.1f}% DPS per rank (cooldown {r['cooldown']} s, flat -0.025 s step)"))
        if r["powerStep"][0] < .05:
            flags.append(("weak-rank", "PowerShot@" + r["id"], f"POWER SHOT on {r['name']}: +{100 * r['powerStep'][0]:.1f}% DPS per rank"))
    kinds = {w["id"]: w["kind"] for w in data["weapons"]}
    dead_pairs = 0
    all_pairs = 0
    examples = []
    for p in data["weapons"]:
        for s in data["weapons"]:
            if p["id"] == s["id"]:
                continue
            all_pairs += 1
            if kinds[p["id"]] != "projectile" and kinds[s["id"]] != "projectile":
                dead_pairs += 1
                if len(examples) < 4:
                    examples.append(f"{p['name']} + {s['name']}")
    filtered = any(u.get("needs") for u in data["upgrades"])  # the game filters offers (ArenaUpgradeRelevance, 2026-12-27)
    tag = "dead-cards (filtered by the game)" if filtered else "dead-cards"
    if dead_pairs:
        flags.append((tag, "ProjectileOnly", f"{len(PROJECTILE_ONLY)} of 26 cards only change projectile rounds; with no projectile weapon "
                      f"({dead_pairs} of {all_pairs} primary/secondary pairs, e.g. {', '.join(examples)}) they {'are no longer offered' if filtered else 'are offered but do nothing'}"))
    flags.append((tag, "BlastRadius", "BLAST RADIUS only grows PULSE / MINE LAYER blasts and BOMB: dead for loadouts without them "
                  "(e.g. the starter SINGLE SHOT + RAY GUN with any ability but BOMB)" + (": no longer offered there" if filtered else "")))
    return flags


def kill_table(data, rows):
    """Shots to kill each enemy per weapon at PowerShot rank 0..4 (no crits)."""
    enemies = [(e["role"], e["health"]) for e in data["enemies"]]
    table = {}
    cliffs = []
    for r in rows:
        table[r["id"]] = {}
        for role, hp in enemies:
            shots = [math.ceil(round(hp / d, 6)) for d in r["hitDamage"]]
            table[r["id"]][role] = shots
            for rank in range(1, 5):
                if shots[rank] < shots[rank - 1] and shots[rank - 1] <= 3:
                    cliffs.append((r["id"], role, rank, shots[rank - 1], shots[rank]))
    return enemies, table, cliffs


def wave_threat(data, levels_by_wave):
    """Enemy health per second a wave sends (spawn rate x mix-weighted health) vs a typical build's DPS."""
    hp = {e["role"]: e["health"] for e in data["enemies"]}
    mixes = data["waves"]["roleMix"]
    out = []
    elapsed = 0.0
    for row in data["waves"]["byWave"][:40]:
        wave = row["wave"]
        clock = min(600, (elapsed + 8 * wave))
        mix = min(mixes, key=lambda m: abs(m["clock"] - clock))["mix"]
        mean_hp = sum(hp.get(role, 3) * share for role, share in mix.items())
        hp_per_sec = mean_hp / row["interval"]
        wave_hp = mean_hp * row["spawns"]
        level = levels_by_wave.get(wave)
        out.append({"wave": wave, "spawns": row["spawns"], "interval": row["interval"], "meanHp": mean_hp,
                    "hpPerSec": hp_per_sec, "waveHp": wave_hp, "boss": row["boss"], "level": level})
        elapsed += row["spawns"] * row["interval"] + data["waves"]["intermission"]
    return out


def typical_power(data, level):
    """Starter SINGLE SHOT + RAY GUN DPS if a third of the level-ups go to RapidFire / PowerShot (capped at 4 each)."""
    w = {x["id"]: x for x in data["weapons"]}
    ss, ray = w["SingleShot"], w["RayGun"]
    fire = min(4, int(level / 3 + .5)); power = min(4, int(level / 3))
    single = ss["damageByPowerRank"][power] / ss["cooldownByFireRank"][fire]
    ray_dps = ray["damageByPowerRank"][power] / ray["cooldownByFireRank"][fire] * .6  # secondary held ~60% of the time
    return single + ray_dps


def sim_levels(sim_dir):
    levels = defaultdict(list)
    for dirpath, _, files in os.walk(sim_dir):
        for f in files:
            if not f.endswith(".jsonl"):
                continue
            with open(os.path.join(dirpath, f), encoding="utf-8") as fh:
                for line in fh:
                    if '"wave_start"' in line:
                        try:
                            e = json.loads(line)
                        except ValueError:
                            continue
                        levels[e["wave"]].append(e.get("level", 0))
    return {w: statistics.median(v) for w, v in levels.items() if len(v) >= 3}


# ---------------- SVG ----------------
FONT = 'font-family="Liberation Sans, Arial, sans-serif"'
INK, MUTED, GRID = "#1d2433", "#5a6475", "#e3e6eb"
BLUE, ORANGE, RED, GREEN = "#3f7fbf", "#e08a2c", "#c2423a", "#4f9a5b"


def svg_open(w, h, title, subtitle):
    return [f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" {FONT}>', f'<rect width="{w}" height="{h}" fill="#fff"/>',
            f'<text x="40" y="52" font-size="34" font-weight="bold" fill="{INK}">{title}</text>',
            f'<text x="40" y="88" font-size="22" fill="{MUTED}">{subtitle}</text>']


def svg_weapon_dps(rows, med, path):
    rows = sorted(rows, key=lambda r: -r["dps"])
    W, H = 1600, 160 + 52 * len(rows)
    L, R = 260, 120
    vmax = max(max(r["dps"], r["crowdDps"]) for r in rows) * 1.05
    pw = W - L - R
    out = svg_open(W, H, "Weapon DPS as primary (no upgrades)", "Blue = one target, orange = into a crowd (assumed hits per pull in the report). Band = 0.6x to 1.5x the median.")
    x_lo, x_hi = L + pw * .6 * med / vmax, L + pw * min(1.5 * med, vmax) / vmax
    out.append(f'<rect x="{x_lo:.1f}" y="110" width="{x_hi - x_lo:.1f}" height="{H - 140}" fill="#eef3f9"/>')
    xm = L + pw * med / vmax
    out.append(f'<line x1="{xm:.1f}" y1="110" x2="{xm:.1f}" y2="{H - 30}" stroke="#9aa3b0" stroke-dasharray="5,5"/>')
    out.append(f'<text x="{xm + 6:.1f}" y="128" font-size="18" fill="{MUTED}">median {med:.1f}</text>')
    for i, r in enumerate(rows):
        y = 140 + i * 52
        out.append(f'<text x="{L - 14}" y="{y + 26}" font-size="22" text-anchor="end" fill="{INK}">{r["name"]}</text>')
        out.append(f'<rect x="{L}" y="{y + 4}" width="{pw * r["dps"] / vmax:.1f}" height="20" fill="{BLUE}"/>')
        out.append(f'<rect x="{L}" y="{y + 26}" width="{pw * r["crowdDps"] / vmax:.1f}" height="14" fill="{ORANGE}"/>')
        out.append(f'<text x="{L + pw * max(r["dps"], r["crowdDps"]) / vmax + 8:.1f}" y="{y + 28}" font-size="18" fill="{INK}">{r["dps"]:.1f} / {r["crowdDps"]:.1f}</text>')
    out.append("</svg>")
    open(path, "w", encoding="utf-8").write("\n".join(out))


def svg_rank_value(rows, path):
    rows = sorted(rows, key=lambda r: -r["rapidStep"][0])
    W, H = 1600, 170 + 46 * len(rows)
    L, R = 260, 140
    vmax = max(max(r["rapidStep"][0], r["powerStep"][0]) for r in rows) * 100 * 1.1
    pw = W - L - R
    out = svg_open(W, H, "What one upgrade rank is worth, per weapon", "DPS gain of the first rank. Blue = RAPID FIRE, orange = POWER SHOT. Red line = 5% (a card should do at least this).")
    x5 = L + pw * 5 / vmax
    out.append(f'<line x1="{x5:.1f}" y1="110" x2="{x5:.1f}" y2="{H - 30}" stroke="{RED}" stroke-width="2"/>')
    for i, r in enumerate(rows):
        y = 130 + i * 46
        a, b = 100 * r["rapidStep"][0], 100 * r["powerStep"][0]
        out.append(f'<text x="{L - 14}" y="{y + 24}" font-size="22" text-anchor="end" fill="{INK}">{r["name"]}</text>')
        out.append(f'<rect x="{L}" y="{y + 4}" width="{pw * a / vmax:.1f}" height="17" fill="{BLUE}"/>')
        out.append(f'<rect x="{L}" y="{y + 23}" width="{pw * b / vmax:.1f}" height="17" fill="{ORANGE}"/>')
        out.append(f'<text x="{L + pw * max(a, b) / vmax + 8:.1f}" y="{y + 28}" font-size="18" fill="{INK}">+{a:.1f}% / +{b:.1f}%</text>')
    out.append("</svg>")
    open(path, "w", encoding="utf-8").write("\n".join(out))


def svg_threat(threat, data, path):
    W, H, L, R, T, B = 1600, 900, 120, 60, 120, 100
    pw, ph = W - L - R, H - T - B
    pts = [(t["wave"], t["hpPerSec"], typical_power(data, t["level"]) if t["level"] is not None else None) for t in threat]
    vmax = max(max(p[1] for p in pts), max((p[2] or 0) for p in pts)) * 1.1
    wmax = max(p[0] for p in pts)
    out = svg_open(W, H, "Threat vs power by wave", "Red = enemy health per second a wave sends. Blue = starter weapons DPS at the simulated level (RAPID FIRE / POWER SHOT only, flat once both hit rank 4).")
    for i in range(0, 6):
        v = vmax * i / 5; y = T + ph - ph * i / 5
        out.append(f'<line x1="{L}" y1="{y:.1f}" x2="{L + pw}" y2="{y:.1f}" stroke="{GRID}"/>')
        out.append(f'<text x="{L - 12}" y="{y + 7:.1f}" font-size="20" text-anchor="end" fill="{MUTED}">{v:.0f}</text>')
    for w in range(5, wmax + 1, 5):
        x = L + pw * (w - 1) / (wmax - 1)
        out.append(f'<line x1="{x:.1f}" y1="{T}" x2="{x:.1f}" y2="{T + ph}" stroke="#b8bfca" stroke-dasharray="6,6"/>')
        out.append(f'<text x="{x:.1f}" y="{T + ph + 32}" font-size="20" text-anchor="middle" fill="{MUTED}">{w}</text>')
    out.append(f'<text x="{L + pw / 2}" y="{H - 30}" font-size="22" text-anchor="middle" fill="{INK}">wave (dashed = boss waves)</text>')

    def path_of(idx, color):
        d = []
        for w, a, b in pts:
            v = a if idx == 1 else b
            if v is None:
                continue
            d.append(f"{'M' if not d else 'L'}{L + pw * (w - 1) / (wmax - 1):.1f},{T + ph - ph * v / vmax:.1f}")
        if d:
            out.append(f'<path d="{" ".join(d)}" fill="none" stroke="{color}" stroke-width="5"/>')
    path_of(1, RED); path_of(2, BLUE)
    out.append("</svg>")
    open(path, "w", encoding="utf-8").write("\n".join(out))


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("balance"); ap.add_argument("--sim"); ap.add_argument("--html"); ap.add_argument("--svg"); ap.add_argument("--json")
    args = ap.parse_args()
    data = load(args.balance)
    rows, med, med_crowd = weapon_rows(data)
    flags = flags_for(data, rows)
    enemies, table, cliffs = kill_table(data, rows)
    levels = sim_levels(args.sim) if args.sim else {}
    threat = wave_threat(data, levels)

    lines = []
    p = lines.append
    p(f"VECTOR balance model ({data.get('game', 'VECTOR')} export v{data.get('version')})")
    p(f"Player: {data['player']['maxHealth']} HP, speed {data['player']['moveSpeed']}, dash cooldown {data['player']['dashCooldown']} s, hit i-frames {data['player']['hitInvulnerable']} s")
    p("")
    p(f"== Weapons as primary (median DPS {med:.2f} single, {med_crowd:.2f} crowd) ==")
    p(f"  {'weapon':16s} {'kind':10s} {'dmg':>5s} {'cd':>5s} {'DPS':>6s} {'crowd':>6s} {'ratio':>6s} {'range':>6s} {'max DPS':>8s}  rapid/power +% per rank")
    for r in sorted(rows, key=lambda r: -r["dps"]):
        p(f"  {r['name']:16s} {r['kind']:10s} {r['damage']:5.2f} {r['cooldown']:5.2f} {r['dps']:6.2f} {r['crowdDps']:6.2f} {r['dpsRatio']:6.2f} {r['range']:6d} {r['dpsMax']:8.2f}  "
          f"{100 * r['rapidStep'][0]:4.1f}% / {100 * r['powerStep'][0]:4.1f}%")
    p("  crowd hits per pull assumed: " + ", ".join(f"{k} {v}" for k, v in CROWD_HITS.items()) + "; " + ", ".join(f"{k} {v:.2f}" for k, v in CROWD_WEAPON.items()))
    p("")
    p("== Flags ==")
    for kind, key, text in flags:
        p(f"  [{kind}] {text}")
    p("")
    p("== Shots to kill (PowerShot rank 0 -> 4) for the starter weapons ==")
    for wid in ("SingleShot", "RayGun"):
        p(f"  {wid}: " + "  ".join(f"{role} {'/'.join(map(str, table[wid][role]))}" for role, _ in enemies))
    p("  breakpoints (a PowerShot rank that saves a whole shot on an enemy needing <= 3):")
    by_weapon = defaultdict(list)
    for wid, role, rank, a, b in cliffs:
        by_weapon[wid].append(f"{role} r{rank} {a}->{b}")
    for wid, items in by_weapon.items():
        p(f"    {wid}: " + ", ".join(items))
    p("")
    p("== Threat vs power by wave (enemy HP/s sent vs starter build DPS at the simulated level) ==")
    for t in threat[:30]:
        power = typical_power(data, t["level"]) if t["level"] is not None else None
        ratio = f"{t['hpPerSec'] / power:5.2f}" if power else "  -  "
        p(f"  w{t['wave']:<3d} spawns {t['spawns']:3d} every {t['interval']:.2f}s  mean hp {t['meanHp']:5.2f}  {t['hpPerSec']:6.2f} hp/s  wave hp {t['waveHp']:6.1f}"
          f"  level {t['level'] if t['level'] is not None else '-'}  build DPS {power if power else 0:5.2f}  threat/power {ratio}{'  BOSS' if t['boss'] else ''}")
    p("")
    p("== Abilities: casts per minute at AbilityCapacitor rank 0..3 (step -0.8 s, floor 3 s) ==")
    step = data["tuning"]["ArenaProgressionSystem"]["AbilityCapacitorStep"]
    for a in data["abilities"]:
        cds = [max(3.0, a["cooldown"] - step * r) for r in range(4)]
        p(f"  {a['name']:16s} cd {a['cooldown']:5.1f}s  " + " ".join(f"{60 / c:4.1f}" for c in cds) + f"   (+{100 * (cds[0] / cds[1] - 1):.0f}% first rank)")
    p("")
    p("== Ships ==")
    for s in data["ships"]:
        p(f"  {s['Name']:8s} health {data['player']['maxHealth'] + s['healthDelta']:3d}  {s['Rule']}")
    p("")
    p("== VOLTAGE (each tier keeps the ones below) ==")
    threat_mult = 1.0
    for v in data["voltage"]:
        for e in v["effects"]:
            if e["stat"] == "wave-size":
                threat_mult *= e["value"]
            if e["stat"] == "spawn-interval":
                threat_mult /= e["value"]
        p(f"  {v['tier']:2d} {v['name']:16s} reward x{v['reward']:.2f}  enemy HP/s x{threat_mult:.2f}  {v['text']}")
    p("")
    p("== Evolutions ==")
    for e in data["evolutions"]:
        cats = [c.get("Upgrade") or c.get("Weapon") or c.get("Ability") for c in e["Catalysts"]]
        p(f"  {e['Name']:14s} base {e['Base']:16s} catalysts {', '.join(str(c) for c in cats)}")
    text = "\n".join(lines)
    print(text)

    if args.svg:
        os.makedirs(args.svg, exist_ok=True)
        svg_weapon_dps(rows, med, os.path.join(args.svg, "balance-weapon-dps.svg"))
        svg_rank_value(rows, os.path.join(args.svg, "balance-rank-value.svg"))
        svg_threat(threat, data, os.path.join(args.svg, "balance-threat-power.svg"))
    if args.json:
        with open(args.json, "w", encoding="utf-8") as fh:
            json.dump({"weapons": rows, "flags": [{"kind": k, "key": key, "text": t} for k, key, t in flags],
                       "cliffs": cliffs, "threat": threat}, fh, indent=1)
    if args.html:
        charts = ""
        if args.svg:
            for name in ("balance-weapon-dps.svg", "balance-rank-value.svg", "balance-threat-power.svg"):
                svg = open(os.path.join(args.svg, name), encoding="utf-8").read()
                charts += f'<div class="chart">{svg.replace("width=\"1600\"", "width=\"100%\"", 1)}</div>'
        esc = text.replace("&", "&amp;").replace("<", "&lt;")
        html = f"""<!DOCTYPE html><html><head><meta charset="utf-8"><title>VECTOR balance model</title>
<style>body{{font-family:Arial,sans-serif;max-width:1200px;margin:24px auto;color:#1d2433}}pre{{background:#f6f7f9;padding:16px;overflow:auto;font-size:13px}}.chart svg{{height:auto}}</style></head>
<body><h1>VECTOR balance model</h1><p>Generated from the game's own numbers (<code>--balance-export</code>). Crowd hit counts and the typical build are assumptions.</p>
{charts}<pre>{esc}</pre></body></html>"""
        with open(args.html, "w", encoding="utf-8") as fh:
            fh.write(html)


if __name__ == "__main__":
    main()
