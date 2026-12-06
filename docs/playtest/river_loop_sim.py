#!/usr/bin/env python3
"""River loop simulator for docs/plan.md sections 1-6 (The Million-Piece River).

Standard library only. World state (pour, storm rain, flood, player health) advances in
DT slices; player actions run at their exact end times, so clicks and walks are not rounded.
Plan values are the defaults. PRESETS holds named override sets.

  python3 docs/playtest/river_loop_sim.py                      # plan values, 20 seeds
  python3 docs/playtest/river_loop_sim.py --preset built       # the game as built (use this for balance)
  python3 docs/playtest/river_loop_sim.py --preset proposed    # as built plus the 2026-11-29 proposals
  python3 docs/playtest/river_loop_sim.py --seeds 100          # flagged 100-seed run
  python3 docs/playtest/river_loop_sim.py --preset recommended --seeds 100
  python3 docs/playtest/river_loop_sim.py --set POUR_BASE=20 --set STORM_RISE=1000
  python3 docs/playtest/river_loop_sim.py --sanity             # hand calc, bench vs theory, oracle bound
"""
import argparse
import math
import random
import statistics as st
from collections import Counter

# ---------------- plan constants: [agreed] / [default] ----------------
HP_START = 1_000_000                       # [agreed] Gunung Sampah HP
HP_PER_BUNDLE = 50                         # [agreed]
TOTAL_BUNDLES = HP_START // HP_PER_BUNDLE  # 20000 bundles in the mountain at the start
MIX = {"N": 0.80, "M": 0.14, "B": 0.06}   # [default] plan 6
PAY = {"N": 200, "M": 450, "B": 700}      # [default] plan 6, Rp per bundle at the right station
RIVER_CAP = 8000                           # [default] overflow = FloodFail
RIVER_START = 3000                         # [default]
POUR_BASE = 17.0                           # [default] bundles/s
POUR_FLOOR = 3000                          # [default] top-up floor: below it, pour runs at base rate
FIRST_STORM, STORM_LEN, STORM_PERIOD = 180.0, 45.0, 300.0   # [default] as built (period 180 -> 300 after playtest)
STORM_RISE = 1630.0                        # [derived] old 0.55 m rain rise / 2.70 m span * 8000 bundles
STORM_DRAIN_S = 20.0                       # [derived] old drain 0.0275 m/s over 0.55 m
HANDS_CAP, SACK_CAP, SAMPAN_CAP = 40, 150, 600   # [default] plan 4 storage (OPTION B may raise these)

# ---------------- structural options: plan value = off (see PRESETS) ----------------
POUR_EARLY = POUR_BASE     # OPTION A: pour rate at t=0 (equal to POUR_BASE = no ramp)
POUR_RAMP_T = 0.0          # OPTION A: seconds for the pour to ramp from POUR_EARLY to POUR_BASE (0 = flat)
POUR_STEP = 0.0            # OPTION A: pour *= (1 + POUR_STEP) ** storage level (sack, sampan, excavator); 0 = off

# ---------------- assumptions (plan is silent) ----------------
POUR_ABOVE = 1.0           # playtest 2026-11-29: pour multiplier at or above the floor (slower flooding)
POUR_BY_TOOL = 1           # playtest 2026-11-29: above the floor the pour follows the best tool owned
POUR_START = 0.18          # multiplier with the starting spoon (lift 1)
POUR_FULL_LIFT = 60.0      # best lift at which the multiplier reaches POUR_ABOVE
POUR_SLOW_MIN = 0.5        # ASSUMPTION: above the floor, pour = base * (0.5 + 0.5 * HP fraction)
PENGEPUL_FRAC = 0.5        # ASSUMPTION: plan model (BUILT=0) Gudang Pengepul takes every class at 50% of price
PENGEPUL_FLAT = 100        # live C# (KaliStorage.PengepulFlatPay): flat Rp 100 per bundle of any class (BUILT=1)
TRUCK_TIME = 40.0          # [default] plan 5
TRUCK_FRAC = 0.7           # [default] plan 5, truck pays 70% of station price
TRUCK_MIN_LOAD = 600       # ASSUMPTION: Optimizer calls the truck at 600 bundles aboard
SACK_PRICE = 3000          # ASSUMPTION
SAMPAN_PRICE = 40000       # ASSUMPTION (old progression sim UPG)
EXC_PRICE = 120000         # ASSUMPTION (old progression sim UPG)
GEROBAK_CAP, GEROBAK_PRICE = 1000, 400000   # game 2026-11-30 (KaliStorage): replaces sack and hands, needs the sack
EXC_CAP = 2000             # [default] plan 4
EXC_SCOOP = 300            # [default] plan 4
EXC_SCOOP_TIME = 2.0       # ASSUMPTION
EXC_REACH = 12.0           # ASSUMPTION (m radius)
EXC_CLASSES = ("N",)       # [open] plan 3: Normal only. ("N","M","B") = excavator sweeps all classes
WALK, BOAT = 8.5, 10.0     # old sim: 50/50 walk, boatSpeed 10
RIVER_AREA = 4080.0        # ASSUMPTION: 136 m river (old z span) x 30 m wide
CLICK_OVH = 0.25           # ASSUMPTION: aim and overhead per click (s)
STATION_TIME = 1.5         # old sim
SHOP_TIME = 2.0            # old sim
DUMP_TIME = 0.5            # ASSUMPTION (Q dump)
CALL_TIME = 0.5            # ASSUMPTION (E on excavator / truck call)
WAIT_TIME = 1.0            # ASSUMPTION (idle poll when nothing to do)
BIO_GRACE = 30.0           # old sim: safe carry time for biohazard
BIO_PATIENCE = 25.0        # ASSUMPTION: deliver biohazard once carried this long
PLAYER_HP = 100.0          # old sim
PRICK_DMG = 10.0           # old sim
MEDIS_HEAL = 10.0          # old sim: +10 per medical sale
REGEN = 0.8                # old sim: 0.8 HP/s regen
REGEN_BELOW = 0.61         # derived: old 1.40 m water line = 61% of the 2.70 m span
# ---------------- the game as built (preset "built"; BUILT = 0 keeps the older plan model) ----------------
BUILT = 0                   # 1 = rules of RiverGameManager / KaliStorage / KaliBundleField on 2026-11-29
JAM_DENSITY = 3.0           # bundles/m2 where the player scoops: 125 per 2 m slice over ~21 m of jammed river
RADIUS_MIN = 2.0                   # smallest scoop circle
RADIUS_K, RADIUS_MAX = 0.25, 5.0   # RiverGameManager.ScoopRadiusFor: 1.5 + sqrt(lift) * k, clamped
JAM_FULL_AT = 1000          # ASSUMPTION: below this many bundles the jam thins out in proportion
SELL_LOCK_AT = 6776         # water 1.85 m: (river + rain) at or above this, only Gudang Pengepul buys
OVERFLOW_AT = 5857          # water 1.40 m: no health regen at or above this
DROP_PAY_DELAY = 15.0       # drop boxes pay when the petugas collects
DROP_SHARE, DROP_TRUST = 1.0, 1   # map balance 2026-11-30: boxes pay 0.7 and give no trust (a player who only uses boxes)
TRUST_START, TRUST_BONUS_AT, TRUST_AUDIT_BELOW, TRUST_AUDIT_OFF = 40, 70, 25, 30
PAY_BONUS, PAY_AUDIT = 1.15, 0.75
BINS_SLOW_REFILL = 1        # as built the bins also slow the refill below the floor (0 = flood relief only)
BOOM_PRICE, BOOM_PAY, BOOM_EVERY, BOOM_GRAB = 75000, 1500, 5.0, 5
BINS_PRICE, BINS_POUR, BINS_TRUST = 30000, 0.8, 25
# Recycled materials (game 2026-12-01, KaliStorage/RiverGameManager): one plastik (N), APD (M) or logam (B) per clean
# bundle at its own station; none from Gudang Pengepul. Only these tools cost materials, on top of Rupiah. Tool costs
# doubled (approved 2026-12-01); no tool costs APD any more.
MAT_KEY = {"N": "P", "M": "A", "B": "L"}
MAT_COST = {9: (600, 0, 0), 12: (1600, 0, 80), 14: (4000, 0, 160), 17: (1000, 0, 360), 18: (800, 0, 240), 20: (1800, 0, 260)}   # (plastik, APD, logam)
GATED = (9, 12, 14, 17, 18, 20)
# Regu Warga (RiverGameManager.CrewLevels): (price, upkeep per 300 s active, trust gate, bundles/s, player share)
CREW_LEVELS = [(150000, 20000, 40, 1.0, 0.0), (750000, 50000, 60, 3.0, 0.30), (2500000, 150000, 75, 6.0, 0.50)]
CREW_APD = (0, 200, 600)    # APD consumed on hire of Lv 1, 2, 3 (RiverGameManager.CrewLevelDef.Apd); upkeep stays money only
CREW_UPKEEP_S = 300.0
# New-player model: slower, misses some clicks, shops now and then, sells some Normal at Gudang Pengepul (ASSUMPTION).
NEWCOMER_SLOW, NEWCOMER_MISS, NEWCOMER_SHOP_EVERY, NEWCOMER_PENGEPUL = 1.5, 0.2, 300.0, 0.3
# 2026-12-01 build: tool lift and Rupiah price per ToolCatalog.UnlockRupiah, and the roles that moved off Garuk (30 Nov).
GAME_LIFT_PRICE = {2: (6, 3000), 3: (4, 5000), 4: (8, 60000), 5: (16, 17000), 6: (24, 57000), 7: (40, 140000),
                   8: (4, 6000), 9: (60, 286000), 10: (16, 250000), 11: (10, 50000), 12: (120, 699000), 13: (20, 350000),
                   14: (300, 1200000), 15: (30, 500000), 16: (32, 2348000), 17: (80, 1600000), 18: (60, 900000),
                   19: (48, 3230000), 20: (120, 1600000)}
GAME_TOOLS = {**{f"TOOL.{i}.{f}": v for i, (lift, price) in GAME_LIFT_PRICE.items() for f, v in (("lift", lift), ("price", price))},
              **{"TOOL.11.role": "Ganco", "TOOL.15.role": "Capit", "TOOL.18.role": "Capit", "TOOL.19.role": "Ganco", "TOOL.20.role": "Capit",
                 "TOOL.11.reach": 8.0, "TOOL.11.cooldown": 0.32, "TOOL.17.reach": 12.6, "TOOL.17.cooldown": 0.17}}
IDLE_NOT_BEFORE = 1250.0    # an idle river must not flood sooner than today (about 21.7 minutes)
QUESTS_ON = 1               # Careful and Optimizer do the five quests
QUEST_CASH = {"belajar": 2000, "jarum": 6000, "kail": 5000, "bola": 4000, "gotong": 15000}
QUEST_TIMES = {"jarum": 300.0, "kail": 240.0, "bola": 360.0}   # ASSUMPTION: when they finish
# Sampan is left out of the buy lists: its hold only works while aboard and no sale point is in reach of the water.
# Excavator left out as with sampan: as built its hold works only aboard and the model has no scoop, so it is only a cost.
BUILT_CAREFUL_BUY = [2, 11, "sack", 4, 10, 6, "crew1", 8, 9, 12, 13, 14, "crew2", 18, 17, 7, 15, 20, "crew3"]
BUILT_OPTIMIZER_BUY = [2, 11, "sack", 10, 6, "crew1", 8, 9, 14, 13, "crew2", 17, 7, "crew3"]   # needle-proof #10 early
GRANTS = {5: 150.0, 16: 360.0, 19: 600.0}  # ASSUMPTION: egg tool times (s); quests pay cash since the 2026-11-29 playtest
RUN_CAP = 1800.0           # plan: hard cap
DT = 0.25                  # world step (s)
SAMPLE_T = (0, 120, 240, 360, 480, 600, 720, 900, 1200)

# ---------------- tools ----------------
# idx: (role, lift [plan 3], source, reach m [ToolCatalog], cooldown s [ToolCatalog],
#       medical prick chance after the 0.5 scale [ToolCatalog], Kopdes price Rp [ToolCatalog])
TOOLS = {
    1: ("Serok", 1, "start", 4.2, 0.45, 0.00, 0),
    2: ("Serok", 3, "Kopdes", 4.5, 0.42, 0.00, 3000),
    3: ("Capit", 1, "Kopdes", 4.8, 0.39, 0.25, 5000),
    4: ("Capit", 2, "Kopdes", 5.0, 0.38, 0.12, 22000),
    5: ("Serok", 8, "easter", 5.2, 0.36, 0.00, 9000),
    6: ("Serok", 12, "Kopdes", 6.2, 0.34, 0.00, 18000),
    7: ("Serok", 20, "Kopdes", 6.8, 0.32, 0.00, 30000),
    8: ("Ganco", 1, "Kopdes", 7.0, 0.34, 0.00, 6000),
    9: ("Serok", 30, "Kopdes", 7.4, 0.32, 0.00, 45000),
    10: ("Capit", 4, "Kopdes", 7.8, 0.28, 0.00, 55000),
    11: ("Garuk", 8, "Kopdes", 5.5, 0.40, 0.00, 6000),
    12: ("Serok", 60, "Kopdes", 8.8, 0.26, 0.00, 75000),
    13: ("Ganco", 5, "Kopdes", 9.0, 0.30, 0.00, 65000),
    14: ("Serok", 150, "Kopdes", 9.6, 0.25, 0.00, 120000),
    15: ("Garuk", 25, "Kopdes", 9.8, 0.24, 0.00, 50000),
    16: ("Ganco", 12, "easter", 10.4, 0.24, 0.00, 150000),
    17: ("Ganco", 16, "Kopdes", 11.2, 0.22, 0.00, 210000),
    18: ("Garuk", 60, "Kopdes", 11.6, 0.20, 0.00, 110000),
    19: ("Garuk", 80, "easter", 12.2, 0.18, 0.00, 180000),
    20: ("Garuk", 200, "Kopdes", 13.0, 0.16, 0.00, 280000),
}
KOPDES = [i for i, v in TOOLS.items() if v[2] == "Kopdes"]
STORAGE = ("sack", "sampan", "excavator")
STATION_FOR = {"B": "karantina", "M": "medis", "N": "bank"}

# z along river (m), lateral walk (m), accepted classes. Geometry from the old simulator (removed).
# ASSUMPTION: player collects at the river point z=0; lateral offset counted once per leg.
STATIONS = {
    "river": (0.0, 0.0, ""),
    "bank": (58.0, 30.0, "N"),
    "medis": (0.0, 37.0, "M"),
    "karantina": (-31.0, 30.0, "B"),
    "pengepul": (70.0, 22.0, "NMB"),
    "kopdes": (46.0, 30.0, ""),
}

# ---------------- player buy lists (Kopdes targets, storage by name) ----------------
# Policy: Serok/Garuk first (cheap N lift), sack, sampan, then Capit 4 (Capit 3 prick 25% per click is lethal).
SLOT3 = 0                  # 1 = three tool slots (preset slot3)
CAREFUL_USES_EXC = 0       # OPTION E (test): 1 = careful also buys (in CAREFUL_BUY) and uses the excavator
CAREFUL_BUY = [2, 11, "sack", "sampan", 4, 10, 6, 8, 9, 12, 13, 14, 18, 17, 7, 15, 20]
# Policy: cheap N lift, sack, sampan, Capit 4 + Serok 12, excavator once the N lift is in place.
OPTIMIZER_BUY = [2, 11, "sack", "sampan", 4, 6, "excavator", 8, 9, 14, 15, 17, 7, 20]
DROP_NEAR = {"STATION.bank.z": 6, "STATION.bank.l": 10, "STATION.medis.z": 0, "STATION.medis.l": 8, "STATION.karantina.z": -6, "STATION.karantina.l": 8}   # OPTION B: bank, medis and karantina clustered at the river edge (mobile drop point)
def stretched(price):
    return int(round(6000 * (price / 6000) ** 1.75, -3)) if price > 6000 else price


def dearer(price):
    """Second step (friction fix): bigger bags earn faster, so later tools and the excavator cost 40% more."""
    return int(round(price * 1.4, -3)) if price > 6000 else price


PRESETS = {
    "plan": {},
    "min": {**DROP_NEAR, "STORM_RISE": 1100, "EXC_ALL": 1, "SAMPAN_PRICE": 25000},          # fewest changes
    "adopted": {**DROP_NEAR, "STORM_RISE": 1100, "EXC_ALL": 1}, "rec": {**DROP_NEAR, "STORM_RISE": 1100, "EXC_ALL": 1, "SAMPAN_PRICE": 25000, "SAMPAN_CAP": 1000},
    "built": {**DROP_NEAR, "BUILT": 1, "STORM_RISE": 1122, "POUR_ABOVE": 0.5, "STATION.kopdes.z": 5, "STATION.kopdes.l": 25,
              "HANDS_CAP": 100, "SACK_CAP": 500, "SAMPAN_CAP": 1200, "EXC_CAP": 3000, "SAMPAN_PRICE": 166000,
              "EXC_PRICE": 1589000, **GAME_TOOLS,
              # RiverGameManager 2026-12-01: 1,000,000 HP at 20 HP a bundle = 50,000 bundles, pour 30/s, medical prick 4 HP.
              "TOTAL_BUNDLES": 50000, "POUR_BASE": 30, "PRICK_DMG": 4, "POUR_START": 0.102, "POUR_ABOVE": 0.28333,
              "POUR_FULL_LIFT": 120, "RUN_CAP": 5400},
    # 2026-11-29 proposal for a 30-45 minute game: 40,000 bundles (25 HP each), tools lift twice as much, 30/s refill,
    # and prices above Rp 6,000 stretched to 6000 * (price / 6000) ** 1.75 so upgrades last the whole run.
    # POUR_START / POUR_ABOVE keep the pour at the floor (and so the flood speed) as it is today.
    "proposed": {**DROP_NEAR, "BUILT": 1, "STORM_RISE": 1122, "STATION.kopdes.z": 5, "STATION.kopdes.l": 25, "RUN_CAP": 5400,
                 "TOTAL_BUNDLES": 50000, "POUR_BASE": 30, "PRICK_DMG": 4,
                 "HANDS_CAP": 100, "SACK_CAP": 500, "SAMPAN_CAP": 1200, "EXC_CAP": 3000, "POUR_START": 0.102, "POUR_ABOVE": 0.28333, "POUR_FULL_LIFT": 120,
                 **{f"TOOL.{i}.lift": v[1] * 2 for i, v in TOOLS.items() if i != 1},
                 **{f"TOOL.{i}.price": dearer(stretched(v[6])) for i, v in TOOLS.items() if v[6]},
                 "SAMPAN_PRICE": stretched(40000), "EXC_PRICE": dearer(stretched(120000)),
                 "BOOM_PRICE": stretched(75000), "BINS_PRICE": stretched(30000),
                 **{f"QUEST_CASH.{k}": v for k, v in (("belajar", 10000), ("jarum", 35000), ("kail", 30000),
                                                      ("bola", 25000), ("gotong", 80000))}},
    # 2026-11-30: slot 4 (Garuk) removed. #15 #18 #20 become Capit, #11 #19 become Ganco; both ladders lift more.
    "slot3": {},
    "alt": {**DROP_NEAR, "STORM_RISE": 1000, "EXC_ALL": 1, "SAMPAN_PRICE": 25000, "SAMPAN_CAP": 1000, "HANDS_CAP": 60},
}
SLOT3_BUY = ([2, "sack", 4, 10, 6, 8, 11, 9, 12, 13, 14, "excavator", 15, 18, 17, 7, 20],
             [2, "sack", 10, 6, "excavator", 8, 9, 14, 13, 15, 17, 7])
PRESETS["slot3"].update(PRESETS["proposed"])
for i, (role, lift, price) in {3: ("Capit", 4, 5000), 4: ("Capit", 8, 81000), 10: ("Capit", 16, 406000),
                               15: ("Capit", 30, 900000), 18: ("Capit", 60, 2000000), 20: ("Capit", 120, 4500000),
                               8: ("Ganco", 4, 6000), 11: ("Ganco", 10, 60000), 13: ("Ganco", 20, 543000),
                               16: ("Ganco", 32, 2348000), 19: ("Ganco", 48, 3230000), 17: ("Ganco", 80, 4231000)}.items():
    PRESETS["slot3"].update({f"TOOL.{i}.role": role, f"TOOL.{i}.lift": lift, f"TOOL.{i}.price": price})
PRESETS["slot3"]["SLOT3"] = 1
PRESETS["slot3"].update({"TOOL.11.reach": 8.0, "TOOL.11.cooldown": 0.32, "TOOL.17.reach": 12.6, "TOOL.17.cooldown": 0.17})
_SNAP = {k: v for k, v in globals().items() if k.isupper()}
_SNAP_TABLES = (dict(TOOLS), dict(GRANTS), dict(STATIONS))
_SNAP_QUESTS = dict(QUEST_CASH)


def reset_defaults():
    globals().update(_SNAP)
    QUEST_CASH.clear(); QUEST_CASH.update(_SNAP_QUESTS)
    TOOLS.clear(); TOOLS.update(_SNAP_TABLES[0])
    GRANTS.clear(); GRANTS.update(_SNAP_TABLES[1])
    STATIONS.clear(); STATIONS.update(_SNAP_TABLES[2])


def area_frac(reach):
    return min(1.0, math.pi * reach * reach / RIVER_AREA)


def travel(s, a, b):
    za, la, _ = STATIONS[a]
    zb, lb, _ = STATIONS[b]
    boat = s.sampan and "karantina" not in (a, b)
    return abs(za - zb) / (BOAT if boat else WALK) + (la + lb) / WALK


# ---------------- tool and storage helpers ----------------
def target_done(s, tgt):
    if isinstance(tgt, str) and tgt.startswith("crew"):
        return s.crew >= int(tgt[4:])
    if tgt == "sack":
        return s.sack
    if tgt == "gerobak":
        return s.gerobak
    if tgt == "sampan":
        return s.sampan
    if tgt == "excavator":
        return s.exc
    if tgt == "boom":
        return s.boom
    if tgt == "bins":
        return s.bins
    held = s.slots[TOOLS[tgt][0]]
    return held is not None and TOOLS[held][1] >= TOOLS[tgt][1]


def price_of(s, tgt):
    if isinstance(tgt, str) and tgt.startswith("crew"):
        return CREW_LEVELS[int(tgt[4:]) - 1][0]
    if tgt == "sack":
        return SACK_PRICE
    if tgt == "gerobak":
        return GEROBAK_PRICE
    if tgt == "sampan":
        return SAMPAN_PRICE
    if tgt == "excavator":
        return EXC_PRICE
    if tgt == "boom":
        return BOOM_PRICE
    if tgt == "bins":
        return BINS_PRICE
    role = TOOLS[tgt][0]
    held = s.slots[role]
    trade = TOOLS[held][6] // 2 if held and held != tgt else 0   # plan 3: 50% trade-in
    return TOOLS[tgt][6] - trade


def is_crew(tgt):
    return isinstance(tgt, str) and tgt.startswith("crew")


def mats_ok(s, tgt):
    if is_crew(tgt):                     # the hire's APD (Lv 2 and 3); not built, no APD is tracked
        return not BUILT or s.mat["A"] >= CREW_APD[int(tgt[4:]) - 1]
    return all(s.mat[k] >= amt for k, amt in zip("PAL", MAT_COST.get(tgt, (0, 0, 0))))


def trust_ok(s, tgt):
    return s.trust >= CREW_LEVELS[int(tgt[4:]) - 1][2] if is_crew(tgt) else True


def affordable(s, tgt):
    """Rupiah, the material cost (built only), the crew's APD (built only) and the crew's trust gate."""
    if price_of(s, tgt) > s.rp:
        return False
    if is_crew(tgt):
        return trust_ok(s, tgt) and mats_ok(s, tgt)
    return mats_ok(s, tgt) if BUILT and isinstance(tgt, int) else True


def buy(s, tgt):
    s.rp -= price_of(s, tgt)
    if BUILT and isinstance(tgt, int):   # materials are consumed in full; trade-in credit covers Rupiah only
        for k, amt in zip("PAL", MAT_COST.get(tgt, (0, 0, 0))):
            s.mat[k] -= amt
    if BUILT and is_crew(tgt):
        s.mat["A"] -= CREW_APD[int(tgt[4:]) - 1]
    s.buy_t.setdefault(tgt, s.t)
    s.buy_pct.setdefault(tgt, 1 - s.hp_units / TOTAL_BUNDLES)
    if isinstance(tgt, str) and tgt.startswith("crew"):
        s.crew = int(tgt[4:])
    elif tgt == "sack":
        s.sack = True
    elif tgt == "gerobak":
        s.gerobak = True
    elif tgt == "sampan":
        s.sampan = True
    elif tgt == "excavator":
        s.exc = True
    elif tgt == "boom":
        s.boom = True
    elif tgt == "bins":
        s.bins = True
        s.trust = min(100, s.trust + BINS_TRUST)
    else:
        s.slots[TOOLS[tgt][0]] = tgt
    if isinstance(tgt, str):
        s.storage_t.setdefault(tgt, s.t)


# ---------------- world ----------------
class Sim:
    def __init__(self, seed, flood_on=True, bench=None):
        self.rng = random.Random(seed)
        self.t = 0.0
        self.end = None
        self.flood_on = flood_on
        self.grants_on = bench is None
        self.river = {c: round(RIVER_START * MIX[c]) for c in "NMB"}
        self.stock_c = {c: round(TOTAL_BUNDLES * MIX[c]) - self.river[c] for c in "NMB"}
        self.slots = {"Serok": 1, "Capit": None, "Ganco": None, "Garuk": None}   # plan 3: one slot per role
        self.sack = self.sampan = self.exc = self.gerobak = False
        if bench:
            self.river = dict(bench["river"])
            self.stock_c = {c: 0 for c in "NMB"}
            self.slots.update(bench.get("slots", {}))
            self.sack = bench.get("sack", False)
            self.gerobak = bench.get("gerobak", False)
            self.sampan = bench.get("sampan", False)
            self.exc = bench.get("exc", False)
        self.hp_units = sum(self.river.values()) + sum(self.stock_c.values())   # HP / 50
        self.carried = {c: 0 for c in "NMB"}
        self.exc_load = {c: 0 for c in "NMB"}
        self.truck = None                      # (pay time, load by class)
        self.rp = 0
        self.rain = 0.0
        self.pour_acc = 0.0
        self.health = PLAYER_HP
        self.bio_t = 0.0
        self.pos = "river"
        self.granted = set()
        self.next_decide = 0.0
        self.trust, self.audit = TRUST_START, False
        self.pending = []                      # (pay time, rupiah) waiting in drop boxes
        self.boom = self.bins = False
        self.boom_t = 0.0
        self.quests_on = False
        self.quests = set()
        self.delivered = {c: 0 for c in "NMB"}
        self.gotong = 0
        self.acct = {"walk": 0.0, "click": 0.0, "wait": 0.0}
        self.storage_t = {}
        self.sold = 0
        self.paid_units = 0
        self.pricks = 0
        self.dot = 0.0
        self.refused = 0
        self.dumped = 0
        self.trucks = 0
        self.paid = 0.0
        self.samples = [(0.0, self.stock_c["M"] + self.river["M"], self.stock_c["B"] + self.river["B"])]
        self.last_sample = 0.0
        self.mark = None
        self.mat = {"P": 0, "A": 0, "L": 0}     # plastik, APD, logam (built only)
        self.crew = 0                           # Regu Warga level hired (0..3)
        self.crew_carry = self.crew_money = self.crew_mat = self.crew_up = 0.0
        self.crew_unpaid = False
        self.buy_t, self.buy_pct, self.mat_wait = {}, {}, {}   # time and mountain % at each purchase; seconds short of materials
        self.check()

    # --- derived quantities ---
    def river_n(self):
        return sum(self.river.values())

    def stock(self):
        return sum(self.stock_c.values())

    def carried_n(self):
        return sum(self.carried.values())

    def exc_n(self):
        return sum(self.exc_load.values())

    def hold_cap(self):
        if BUILT:                              # on foot: gerobak, else sack, else hands; the excavator hold is aboard only
            return GEROBAK_CAP if self.gerobak else (SACK_CAP if self.sack else HANDS_CAP)
        return SAMPAN_CAP if self.sampan else (SACK_CAP if self.sack else HANDS_CAP)   # boat replaces hands/sack (plan 4)

    def above_scale(self):
        if not POUR_BY_TOOL:
            return POUR_ABOVE
        serok = self.slots.get("Serok")
        lift = EXC_SCOOP if self.exc else (TOOLS[serok][1] if serok else 1)
        progress = min(1.0, math.log(max(1, lift)) / math.log(POUR_FULL_LIFT))
        return POUR_START + (POUR_ABOVE - POUR_START) * progress

    def pour_rate(self):
        rate = POUR_EARLY + (POUR_BASE - POUR_EARLY) * min(1.0, self.t / POUR_RAMP_T) if POUR_RAMP_T > 0 else POUR_BASE
        return rate * (1 + POUR_STEP) ** (self.sack + self.sampan + self.exc + self.gerobak)

    def best_tool(self, c):
        roles = {"N": ("Serok", "Garuk"), "M": ("Capit",), "B": ("Ganco",)}[c]
        best = None
        for r in roles:
            i = self.slots[r]
            if i and (best is None or TOOLS[i][1] > TOOLS[best][1]):
                best = i
        return best

    def grab(self, c):
        """Bundles one click takes: min(lift, free hold, bundles in reach). Returns (tool, n)."""
        tool = self.best_tool(c)
        if tool is None or self.river[c] == 0:
            return None, 0
        lift, reach = TOOLS[tool][1], TOOLS[tool][3]
        if BUILT:                              # one click only sweeps a circle of this radius around the aim
            radius = min(RADIUS_MAX, max(RADIUS_MIN, 1.5 + math.sqrt(lift) * RADIUS_K))
            n = max(1, self.river_n())
            density = JAM_DENSITY * min(1.0, n / JAM_FULL_AT)
            in_reach = min(self.river[c], math.ceil(density * math.pi * radius * radius * self.river[c] / n))
        else:
            in_reach = min(self.river[c], math.ceil(self.river[c] * area_frac(reach)))   # ASSUMPTION: uniform density
        return tool, max(0, min(lift, self.hold_cap() - self.carried_n(), in_reach))

    # --- conservation-checked moves ---
    def take(self, c, n, into):
        before = self.hp_units
        assert 0 < n <= self.river[c]
        self.river[c] -= n
        self.hp_units -= n                        # HP drops ONLY here (pickup)
        into[c] += n
        assert self.hp_units == before - n

    def give_back(self, c, n):                    # Q dump: bundles return to the river, HP restored
        before = self.hp_units
        self.river[c] += n
        self.hp_units += n
        self.carried[c] -= n
        self.dumped += n
        assert self.hp_units == before + n

    def check(self):
        assert self.hp_units == self.stock() + self.river_n(), "HP/50 != mountain stock + river"
        assert min(self.river.values()) >= 0 and min(self.stock_c.values()) >= 0

    def draw_stock(self):
        r = self.rng.randrange(self.stock())
        cum = 0
        for c in "NMB":
            cum += self.stock_c[c]
            if r < cum:
                break
        self.stock_c[c] -= 1
        return c

    def sell(self, where, strict=False, only="BMN"):
        accepts = STATIONS[where][2]
        for c in "BMN":
            n = self.carried[c]
            if c not in only:
                continue
            if not n or c not in accepts:
                if n and strict:
                    self.refused += n          # careless: stays aboard, then Q-dumped
                continue
            mult = PENGEPUL_FRAC if where == "pengepul" else 1.0
            if BUILT:
                self.pay_built(where, c, n)
            else:
                self.rp += int(n * PAY[c] * mult)
            self.sold += n
            self.paid_units += n
            self.carried[c] = 0
            if c == "M" and where == "medis":
                self.health = min(PLAYER_HP, self.health + MEDIS_HEAL)
            if c == "B" and where == "karantina":
                self.bio_t = 0.0

    def sell_locked(self):
        return BUILT and self.river_n() + self.rain >= SELL_LOCK_AT

    def trust_add(self, d):
        self.trust = max(0, min(100, self.trust + d))
        if self.trust < TRUST_AUDIT_BELOW:
            self.audit = True
        elif self.trust >= TRUST_AUDIT_OFF:
            self.audit = False

    def pay_built(self, where, c, n):
        step = min(10, max(1, n // 5))
        if where == "pengepul":
            self.rp += n * PENGEPUL_FLAT
            if c != "N":
                self.trust_add(-step)
            return
        mult = PAY_BONUS if self.trust >= TRUST_BONUS_AT else (PAY_AUDIT if self.audit else 1.0)
        self.pending.append((self.t + DROP_PAY_DELAY, round(round(n * PAY[c] * mult) * DROP_SHARE)))
        self.trust_add(step if DROP_TRUST else 0)
        self.delivered[c] += n
        self.mat[MAT_KEY[c]] += n                  # one material per clean bundle at its own station
        if "belajar" in self.quests:
            self.gotong += n

    def storm(self):
        return self.t >= FIRST_STORM and (self.t - FIRST_STORM) % STORM_PERIOD < STORM_LEN

    # Regu Warga (RiverGameManager.TickCrew): removes Normal bundles from the river while running; upkeep per 300 s
    # of active time, paid from Rupiah, else the crew stops until it is paid. Share pays Rupiah and plastik.
    def crew_tick(self, dt):
        price, upkeep, gate, bps, share = CREW_LEVELS[self.crew - 1]
        if self.crew_unpaid and self.rp >= upkeep and not self.storm() and self.trust >= gate:
            self.rp -= upkeep                    # the period that came due while unpaid is settled now
            self.crew_up -= CREW_UPKEEP_S
            self.crew_unpaid = False
        running = not self.storm() and self.trust >= gate and not self.crew_unpaid
        if running:
            self.crew_up += dt
            if self.crew_up >= CREW_UPKEEP_S:
                if self.rp >= upkeep:
                    self.rp -= upkeep
                    self.crew_up -= CREW_UPKEEP_S
                else:
                    self.crew_unpaid = True
                    running = False
        if not running:
            return
        self.crew_carry += bps * dt
        whole = int(self.crew_carry)
        self.crew_carry -= whole
        k = min(whole, self.river["N"])
        if k <= 0:
            return
        self.river["N"] -= k                     # the mountain loses their HP, as with the boom
        self.hp_units -= k
        if share > 0:
            mult = PAY_BONUS if self.trust >= TRUST_BONUS_AT else (PAY_AUDIT if self.audit else 1.0)
            self.crew_money += share * k * PAY["N"] * mult
            pay = int(self.crew_money)
            self.rp += pay
            self.crew_money -= pay
            self.crew_mat += share * k
            m = int(self.crew_mat)
            self.mat["P"] += m
            self.crew_mat -= m

    def quest(self, name, done):
        if done and name not in self.quests:
            self.quests.add(name)
            self.rp += QUEST_CASH[name]

    def dump(self):
        for c in "NMB":
            if self.carried[c]:
                self.give_back(c, self.carried[c])

    def scoop(self):
        avail = sum(self.river[c] for c in EXC_CLASSES)
        reach_n = min(avail, math.ceil(avail * area_frac(EXC_REACH)))
        room = min(EXC_SCOOP, EXC_CAP - self.exc_n(), reach_n)
        took = 0
        for c in EXC_CLASSES:
            k = min(room - took, self.river[c])
            if k > 0:
                self.take(c, k, self.exc_load)
                took += k
        return took

    def call_truck(self):
        self.truck = (self.t + TRUCK_TIME, dict(self.exc_load))
        self.exc_load = {c: 0 for c in "NMB"}
        self.trucks += 1

    def pay_truck(self):
        _, load = self.truck
        self.truck = None
        self.rp += int(sum(load[c] * PAY[c] for c in load) * TRUCK_FRAC)
        self.paid_units += sum(load.values())
        self.paid += sum(load[c] * PAY[c] for c in load) * TRUCK_FRAC

    def advance(self, dt):
        self.t += dt
        if self.grants_on:
            for i, when in GRANTS.items():
                if i not in self.granted and self.t >= when:
                    self.granted.add(i)
                    role = TOOLS[i][0]
                    held = self.slots[role]
                    if held is None or TOOLS[i][1] > TOOLS[held][1]:
                        self.slots[role] = i
        k = (self.t - FIRST_STORM) % STORM_PERIOD
        if self.t >= FIRST_STORM and k < STORM_LEN:
            self.rain = STORM_RISE * k / STORM_LEN
        else:
            self.rain = max(0.0, self.rain - STORM_RISE / STORM_DRAIN_S * dt)
        if self.truck and self.t >= self.truck[0]:
            self.pay_truck()
        if self.pending:
            self.rp += sum(v for when, v in self.pending if when <= self.t)
            self.pending = [x for x in self.pending if x[0] > self.t]
        if self.quests_on:
            self.quest("belajar", min(self.delivered.values()) >= 5)
            self.quest("gotong", self.gotong >= 60)
            for name, when in QUEST_TIMES.items():
                self.quest(name, self.t >= when)
        if self.boom:
            self.boom_t += dt
            if self.boom_t >= BOOM_EVERY:
                self.boom_t = 0.0
                self.rp += BOOM_PAY
                k = min(BOOM_GRAB, self.river["N"])
                if k:
                    self.river["N"] -= k           # the boom lifts jammed trash: the mountain loses its HP
                    self.hp_units -= k
        if self.crew:
            self.crew_tick(dt)
        if self.stock() > 0:
            frac = self.hp_units / TOTAL_BUNDLES
            rate = self.pour_rate()
            above = self.river_n() >= POUR_FLOOR
            if above:
                rate *= self.above_scale() * (POUR_SLOW_MIN + (1 - POUR_SLOW_MIN) * frac)
            if self.bins and (above or BINS_SLOW_REFILL):
                rate *= BINS_POUR
            self.pour_acc += rate * dt
            n = min(int(self.pour_acc), self.stock())
            self.pour_acc -= n
            for _ in range(n):
                self.river[self.draw_stock()] += 1     # pouring does not touch HP
        else:
            self.pour_acc = 0.0
        if self.end is None and self.flood_on and self.river_n() + self.rain >= RIVER_CAP:
            self.end = "FloodFail"
        if self.carried["B"] > 0:
            self.bio_t += dt
            if self.bio_t >= BIO_GRACE:
                d = min(4.0, 1.5 + 0.5 * (self.carried["B"] - 1)) * dt   # old bio_dot
                self.health -= d
                self.dot += d
        else:
            self.bio_t = max(0.0, self.bio_t - 3 * dt)
            if self.river_n() + self.rain < (OVERFLOW_AT if BUILT else REGEN_BELOW * RIVER_CAP):
                self.health = min(PLAYER_HP, self.health + REGEN * dt)
        if self.end is None and self.health <= 0:
            self.end = "HealthFail"
        # win: all HP picked up AND every bundle sold (excavator load and truck in transit count)
        # (as built the run is won the moment the last bundle is picked up, sold or not)
        if self.end is None and self.hp_units == 0 and (BUILT or (self.carried_n() == 0 and self.exc_n() == 0 and self.truck is None)):
            self.end = "Win"
        if self.t - self.last_sample >= 60.0:
            self.last_sample = self.t
            self.samples.append((self.t, self.stock_c["M"] + self.river["M"], self.stock_c["B"] + self.river["B"]))
        self.check()


# ---------------- players ----------------
def careless_options(s):
    opts = [i for i in KOPDES if not target_done(s, i)]
    opts += [x for x in ("sack", "sampan", "excavator") + (("boom", "bins") if BUILT else ()) if not target_done(s, x)]
    if BUILT and s.crew < len(CREW_LEVELS):
        opts.append(f"crew{s.crew + 1}")
    return opts


class Player:
    """idle: never acts. careless: random buys, all to Bank Sampah. careful: list buys, correct stations.
    optimizer: storage first, excavator + truck. oracle: ideal, instant (sanity bound).
    bench_n / bench_exc: fixed kit for measuring the theoretical rates."""

    def __init__(self, kind):
        self.kind = kind
        self.uses_exc = not BUILT and (kind == "optimizer" or (kind == "careful" and CAREFUL_USES_EXC))   # no scoop or truck in game
        lists = SLOT3_BUY if SLOT3 else (BUILT_CAREFUL_BUY, BUILT_OPTIMIZER_BUY) if BUILT else (CAREFUL_BUY, OPTIMIZER_BUY)
        self.buy_list = {"careful": lists[0], "optimizer": lists[1], "newcomer": lists[0], "dumper": lists[0]}.get(kind, [])
        self.next_shop = 0.0                   # newcomer: next Kopdes visit (buys only now and then)

    def go(self, s, dest):
        if s.pos == dest:
            return 0.0
        d = travel(s, s.pos, dest)
        s.pos = dest
        return d

    def next_buy(self, s):
        # strict list order: the player saves for the next item (see CAREFUL_BUY / OPTIMIZER_BUY)
        for tgt in self.buy_list:
            if not target_done(s, tgt):
                return tgt
        return None

    def shop(self, s):
        while True:
            tgt = self.next_buy(s)
            if tgt is None or not affordable(s, tgt):
                break
            buy(s, tgt)

    def careless_shop(self, s):
        while True:
            opts = [o for o in careless_options(s) if affordable(s, o)]
            if not opts:
                break
            buy(s, s.rng.choice(opts))

    def deliver(self, s):
        d = 0.0
        if self.kind == "newcomer" and s.carried["N"] and s.rng.random() < NEWCOMER_PENGEPUL:
            d += self.go(s, "pengepul")          # some Normal goes to Gudang Pengepul: half price, no materials
            s.sell("pengepul", only="N")
            d += STATION_TIME
        if self.kind in ("careless",):
            route = ["bank"]
        elif self.kind == "dumper" or s.sell_locked():
            route = ["pengepul"]
        else:
            route = [STATION_FOR[c] for c in "BMN" if s.carried[c]]
        for where in route:
            d += self.go(s, where)
            s.sell(where, strict=self.kind == "careless")
            d += STATION_TIME
        if self.kind == "careless" and s.carried_n():
            s.dump()                           # refused M/B go back to the river via Q
            d += DUMP_TIME
            if s.river["N"] == 0 and s.stock_c["N"] == 0 and s.end is None:
                s.end = "Stuck"                # only M/B left and Bank Sampah refuses them: can never win
        d += self.go(s, "river")
        return d, "walk"

    def decide(self, s):
        k = self.kind
        if k == "idle":
            return DT, "wait"
        if k == "oracle":
            return self.oracle(s)
        if k == "bench_n":
            if s.carried_n() >= s.hold_cap():
                return self.deliver(s)
            tool, n = s.grab("N")
            d = self.go(s, "river")
            s.take("N", n, s.carried)
            return d + TOOLS[tool][4] + CLICK_OVH, "click"
        if k == "bench_exc":
            if s.truck is None and s.exc_n() > 0:
                s.call_truck()
                return CALL_TIME, "walk"
            if s.scoop():
                return EXC_SCOOP_TIME, "click"
            return WAIT_TIME, "wait"

        # shopping trip: walk to Kopdes, buy, then carry on
        if k == "careless":
            if any(affordable(s, o) for o in careless_options(s)):
                d = self.go(s, "kopdes")
                self.careless_shop(s)
                return d + SHOP_TIME, "walk"
        elif self.next_buy(s) is not None and affordable(s, self.next_buy(s)) and (k != "newcomer" or s.t >= self.next_shop):
            d = self.go(s, "kopdes")
            self.shop(s)
            self.next_shop = s.t + NEWCOMER_SHOP_EVERY
            return d + SHOP_TIME, "walk"

        # biohazard on board past its patience: deliver first, before any excavator work (else DoT kills)
        if s.carried["B"] > 0 and s.bio_t >= BIO_PATIENCE:
            return self.deliver(s)

        # excavator (Optimizer): truck call, then scoops while the hold has room
        if self.uses_exc and s.exc:
            # call at TRUCK_MIN_LOAD, or for the remainder once no normal trash is left for the scoop
            last = s.river["N"] == 0 and s.stock_c["N"] == 0
            if s.truck is None and s.exc_n() > 0 and (s.exc_n() >= min(TRUCK_MIN_LOAD, EXC_CAP) or last):
                d = self.go(s, "river")
                s.call_truck()
                return d + CALL_TIME, "walk"
            # scoop only while a full scoop is left (small pour trickles are hand work; otherwise M/B starve)
            if s.exc_n() < EXC_CAP and sum(s.river[c] for c in EXC_CLASSES) >= EXC_SCOOP:
                d = self.go(s, "river")
                if s.scoop():
                    return d + EXC_SCOOP_TIME, "click"
                if d > 0:
                    return d, "walk"

        # with a big hold, go and sell as soon as the load pays for the next item
        tgt = self.next_buy(s)
        if BUILT and tgt is not None and s.carried_n() >= 40:
            short = price_of(s, tgt) - s.rp - sum(v for _, v in s.pending)
            if 0 < short <= sum(s.carried[c] * PAY[c] for c in "NMB"):
                return self.deliver(s)

        # deliver when full, or biohazard has been carried too long
        if s.carried_n() >= s.hold_cap() or (s.carried["B"] > 0 and s.bio_t >= BIO_PATIENCE):
            return self.deliver(s)

        # collect one click
        # keep the mix of what is left aboard: take the class furthest below its share of the trash still in the
        # mountain (ties: B, M, N). Early that is the plan 80/14/6; late, only the classes still left are chased.
        # Equal counts instead would make the slow B/M tools cap the whole hold.
        order = sorted("BMN", key=lambda c: (s.carried[c] / max(1, s.river[c] + s.stock_c[c]), "BMN".index(c)))
        if k == "careless":
            order = s.rng.sample(["N", "M", "B"], 3)
        elif s.carried_n() < 0.8 * s.hold_cap() and any(s.river[c] and s.best_tool(c) for c in "NM"):
            order = [c for c in order if c != "B"]   # biohazard only at the end of a load: short carry, no DoT
        for c in order:
            tool, n = s.grab(c)
            if tool is not None and n > 0:
                d = self.go(s, "river")
                if self.kind == "newcomer" and s.rng.random() < NEWCOMER_MISS:
                    return d + TOOLS[tool][4] + CLICK_OVH, "click"   # aim missed: the time is spent, nothing taken
                s.take(c, n, s.carried)
                if c == "M" and s.rng.random() < TOOLS[tool][5]:   # prick once per click
                    s.health -= PRICK_DMG
                    s.pricks += 1
                return d + TOOLS[tool][4] + CLICK_OVH, "click"
        if s.carried_n() > 0:
            return self.deliver(s)
        return WAIT_TIME, "wait"

    def oracle(self, s):
        # ideal: removes and sells instantly, keeping the river just under the top-up floor while stock lasts
        target = max(0, s.river_n() - (POUR_FLOOR - 1)) if s.stock() > 0 else s.river_n()
        for c in "NMB":
            m = min(target, s.river[c])
            if m:
                s.take(c, m, s.carried)
                s.carried[c] = 0
                s.sold += m
                s.paid_units += m
                target -= m
        return DT, "wait"


# ---------------- run loop ----------------
def run(kind, seed, flood_on=True, bench=None, cap=None):
    cap = RUN_CAP if cap is None else cap     # a preset may raise the cap
    s = Sim(seed, flood_on, bench)
    p = Player(kind)
    if BUILT:
        if kind not in ("careful", "optimizer", "dumper"):
            s.grants_on = False                # easter eggs and quests need a player who goes and gets them
        s.quests_on = bool(QUESTS_ON) and kind in ("careful", "optimizer", "dumper")
    while s.end is None:
        if s.t >= cap:
            s.end = "Cap"
            break
        if bench and s.mark is None and s.t >= 100.0:
            s.mark = (s.t, s.paid_units)
        if s.t >= s.next_decide:
            tgt = p.next_buy(s) if BUILT else None
            waiting = BUILT and tgt is not None and s.rp >= price_of(s, tgt) and trust_ok(s, tgt) and not mats_ok(s, tgt)
            dur, k = p.decide(s)
            if kind == "newcomer":
                dur *= NEWCOMER_SLOW
            if waiting:                        # Rupiah is there, the next tool is not (materials)
                s.mat_wait[tgt] = s.mat_wait.get(tgt, 0.0) + dur
            s.acct[k] += dur
            s.next_decide = s.t + max(dur, 1e-6)
        s.advance(min(DT, s.next_decide - s.t, cap - s.t) or 1e-9)
    return s


def at(samples, T, idx):
    v = samples[0][idx]
    for smp in samples:
        if smp[0] <= T:
            v = smp[idx]
        else:
            break
    return v


def fmt_med(xs):
    return f"{st.median(xs):.0f}s" if xs else "never"


def summarize(label, kind, seeds):
    runs = [run(kind, i) for i in range(seeds)]
    ends = Counter(r.end for r in runs)
    wins = [r.t for r in runs if r.end == "Win"]
    floods = [r.t for r in runs if r.end == "FloodFail"]
    left = [r.hp_units for r in runs if r.end in ("FloodFail", "HealthFail")]
    total_t = sum(r.t for r in runs)
    share = {k: sum(r.acct[k] for r in runs) / total_t for k in ("walk", "click", "wait")}
    print(f"\n== {label}  ({seeds} seeds)")
    print(f"  endings: {dict(ends)}   win rate {len(wins)/seeds:.0%}")
    print(f"  win time median {fmt_med(wins)} (min {min(wins):.0f}s)" if wins else "  win time median never")
    print(f"  flood median {fmt_med(floods)} | bundles left at loss (median) "
          f"{st.median(left):.0f}" if left else "  no losses")
    for k in ("sack", "sampan", "excavator"):
        ts = [r.storage_t[k] for r in runs if k in r.storage_t]
        print(f"  reached {k:<10} median {fmt_med(ts):>7}  ({len(ts)}/{seeds} runs)")
    print(f"  time share: walk {share['walk']:.0%}  click {share['click']:.0%}  wait {share['wait']:.0%}")
    print("  medical / biohazard left (mountain+river, median):")
    print("    t(s)   " + " ".join(f"{T:>6}" for T in SAMPLE_T))
    print("    M      " + " ".join(f"{st.median(at(r.samples, T, 1) for r in runs):>6.0f}" for T in SAMPLE_T))
    print("    B      " + " ".join(f"{st.median(at(r.samples, T, 2) for r in runs):>6.0f}" for T in SAMPLE_T))
    print(f"  pricks median {st.median(r.pricks for r in runs):.0f} | refused {st.median(r.refused for r in runs):.0f} "
          f"| dumped {st.median(r.dumped for r in runs):.0f} | trucks {st.median(r.trucks for r in runs):.0f}")
    return runs


def sanity(seeds):
    print("== SANITY 1: idle flood, hand calculation vs sim")
    t0 = (RIVER_CAP - RIVER_START) / POUR_BASE
    print(f"  no storm:      (RIVER_CAP - RIVER_START) / POUR_BASE = ({RIVER_CAP}-{RIVER_START})/{POUR_BASE} = {t0:.1f} s")
    ts = (RIVER_CAP - RIVER_START + STORM_RISE * FIRST_STORM / STORM_LEN) / (POUR_BASE + STORM_RISE / STORM_LEN)
    if FIRST_STORM <= ts <= FIRST_STORM + STORM_LEN:
        print(f"  with storm 1:  solve R0 + P*t + RISE*(t-180)/45 = CAP -> t = {ts:.1f} s (inside the 180-225 s ramp)")
    else:
        print(f"  with storm 1:  no flood in the ramp; flood stays at {t0:.1f} s")
    simt = [run("idle", i).t for i in range(min(seeds, 5))]
    print(f"  sim idle flood times (first {len(simt)} seeds): " + ", ".join(f"{x:.2f}" for x in simt))

    print("\n== SANITY 2: theoretical bundles/s per storage level vs bench sim (no flood, river 9000, t 100-700 s)")
    levels = [("L0 hands + Sendok (tool 1)", False, False, 1, 40),
              ("L1 sack + Gayung (tool 2)", True, False, 2, 150),
              ("L2 sampan + Saringan (tool 6)", True, True, 6, 600)]
    for name, sack, sampan, tool, cap in levels:
        lift, cd = TOOLS[tool][1], TOOLS[tool][4]
        one_way = 58.0 / (BOAT if sampan else WALK) + 30.0 / WALK
        theory = cap / ((cap / lift) * (cd + CLICK_OVH) + 2 * one_way + STATION_TIME)
        r = run("bench_n", 0, flood_on=False, bench={"river": {"N": 40000, "M": 0, "B": 0},
                "slots": {"Serok": tool}, "sack": sack, "sampan": sampan}, cap=2100.0)
        t0_, u0_ = r.mark
        sim = (r.paid_units - u0_) / (r.t - t0_)
        print(f"  {name:<32} theory {theory:6.2f}/s   sim {sim:6.2f}/s")
    r = run("bench_exc", 0, flood_on=False, bench={"river": {"N": 40000, "M": 0, "B": 0},
            "slots": {"Serok": 1}, "exc": True}, cap=2100.0)
    t0_, u0_ = r.mark
    theory = min(EXC_CAP / TRUCK_TIME, EXC_SCOOP / EXC_SCOOP_TIME)
    print(f"  {'L3 excavator (truck)':<32} theory {theory:6.2f}/s   sim {(r.paid_units - u0_) / (r.t - t0_):6.2f}/s")

    print("\n== SANITY 3: perfect-player upper bound (oracle removes and sells instantly)")
    o = run("oracle", 0)
    print(f"  bound = (TOTAL - RIVER_START) / POUR_BASE = ({TOTAL_BUNDLES}-{RIVER_START})/{POUR_BASE} "
          f"= {(TOTAL_BUNDLES - RIVER_START) / POUR_BASE:.1f} s")
    print(f"  oracle: end {o.end} at {o.t:.1f} s")


def apply_overrides(d):
    """Keys: CONSTANT | TOOL.<id>.<lift|price|cooldown|reach> | GRANT.<id> (seconds, -1 = none) | STATION.<name>.<z|l>."""
    for k, v in d.items():
        if k.startswith("TOOL."):
            _, i, field = k.split(".")
            i = int(i)
            role, lift, src, reach, cd, prick, price = TOOLS[i]
            if field == "role":
                role = v
            elif field == "lift":
                lift = int(v)
            elif field == "price":
                price = int(v)
            elif field == "cooldown":
                cd = float(v)
            elif field == "reach":
                reach = float(v)
            else:
                raise SystemExit(f"unknown tool field {field}")
            TOOLS[i] = (role, lift, src, reach, cd, prick, price)
        elif k.startswith("GRANT."):
            i = int(k.split(".")[1])
            if v < 0:
                GRANTS.pop(i, None)
            else:
                GRANTS[i] = float(v)
        elif k.startswith("QUEST_CASH."):
            name = k.split(".")[1]
            if name not in QUEST_CASH:
                raise SystemExit(f"unknown quest {name}")
            QUEST_CASH[name] = int(v)
        elif k.startswith("STATION."):
            _, name, field = k.split(".")
            z, l, acc = STATIONS[name]
            if field == "z":
                z = float(v)
            elif field == "l":
                l = float(v)
            else:
                raise SystemExit(f"unknown station field {field}")
            STATIONS[name] = (z, l, acc)
        elif k == "EXC_ALL":                      # plan [open] 3: 1 = excavator sweeps N, M and B (not only N)
            globals()["EXC_CLASSES"] = ("N", "M", "B") if v >= 1 else ("N",)
        else:
            if k not in globals() or not k.isupper():
                raise SystemExit(f"unknown constant {k}")
            cur = globals()[k]
            globals()[k] = int(v) if isinstance(cur, int) and float(v).is_integer() else float(v)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--seeds", type=int, default=20)
    ap.add_argument("--preset", default="plan", choices=sorted(PRESETS))
    ap.add_argument("--set", action="append", default=[], metavar="NAME=VALUE")
    ap.add_argument("--sanity", action="store_true")
    ap.add_argument("--table", nargs="*", metavar="PRESET", help="result table for these presets (default: all)")
    args = ap.parse_args()
    if args.table is not None:
        table(args.table or list(PRESETS), args.seeds)
        return
    apply_overrides(PRESETS[args.preset])
    overrides = {}
    for item in args.set:
        k, v = item.split("=", 1)
        overrides[k] = float(v)
    apply_overrides(overrides)
    print(f"preset={args.preset} overrides={overrides or '{}'} seeds={args.seeds}")
    if args.sanity:
        if BUILT:
            raise SystemExit("--sanity hand-checks the plan model only; run it without a built or proposed preset")
        sanity(args.seeds)
        return
    results = {}
    kinds = [("Idle (AFK)", "idle"), ("Careless", "careless"), ("Careful", "careful"), ("Optimizer", "optimizer")]
    if BUILT:
        kinds += [("Newcomer", "newcomer"), ("Dumper", "dumper")]
    for label, kind in kinds:
        results[kind] = summarize(label, kind, args.seeds)
    if BUILT:
        print_gated(results, args.seeds)
    print("\n== TARGETS")
    for line in targets_text(results, args.seeds):
        print(line)


def print_gated(res, seeds):
    print("\n== GATED TOOLS (bought in % of runs; median time and mountain % left at purchase; median minutes short of materials)")
    print(f"  {'player':<10}{'tool':>6}{'bought':>8}{'t(s)':>7}{'mtn%':>6}{'mat min':>9}")
    for kind in ("careful", "optimizer", "newcomer", "dumper"):
        for tool in GATED:
            bought = [r for r in res[kind] if tool in r.buy_t]
            ts = [r.buy_t[tool] for r in bought]
            pcts = [100 * (1 - r.buy_pct[tool]) for r in bought]
            waits = [r.mat_wait.get(tool, 0.0) / 60 for r in bought]
            print(f"  {kind:<10}{'#' + str(tool):>6}{len(bought) / seeds:>8.0%}"
                  f"{(f'{st.median(ts):.0f}' if ts else '-'):>7}{(f'{st.median(pcts):.0f}' if pcts else '-'):>6}"
                  f"{(f'{st.median(waits):.1f}' if waits else '-'):>9}")
        lv = [sum(1 for r in res[kind] if f"crew{n}" in r.buy_t) / seeds for n in (1, 2, 3)]
        print(f"  {kind:<10} Regu Warga bought Lv1 {lv[0]:.0%}  Lv2 {lv[1]:.0%}  Lv3 {lv[2]:.0%}")
        if BUILT:   # minutes a hire waited with Rupiah and trust ready but APD short (median of runs that hired it)
            apd = {n: [r.mat_wait.get(f"crew{n}", 0.0) / 60 for r in res[kind] if f"crew{n}" in r.buy_t] for n in (2, 3)}
            print("  " + f"{kind:<10} APD delay Lv2 " + (f"{st.median(apd[2]):.1f}" if apd[2] else "-") + " min, Lv3 "
                  + (f"{st.median(apd[3]):.1f}" if apd[3] else "-") + " min")


def collect(seeds):
    kinds = ("idle", "careless", "careful", "optimizer") + (("newcomer", "dumper") if BUILT else ())
    return {kind: [run(kind, i) for i in range(seeds)] for kind in kinds}


def gated_delay_s(res):
    """Worst median wait (s) short of materials, over gated tools that careful or optimizer buy in half the runs."""
    worst = 0.0
    for kind in ("careful", "optimizer"):
        for tool in GATED:
            bought = [r for r in res[kind] if tool in r.buy_t]
            if len(bought) * 2 >= len(res[kind]):
                worst = max(worst, st.median(r.mat_wait.get(tool, 0.0) for r in bought))
    return worst


def target_window():
    return (1680, 2700) if BUILT else (720, 1200)    # as built: bots in 28-45 minutes (real players are slower)


def verdict(res, seeds):
    """Target check, one dict per preset (used by the table and by the text report)."""
    def wins(kind):
        return [r.t for r in res[kind] if r.end == "Win"]
    def med(xs):
        return st.median(xs) if xs else None
    idle = [r.t for r in res["idle"] if r.end == "FloodFail"]
    v = {"idle": med(idle), "careless_win": len(wins("careless")) / seeds,
         "capped": sum(1 for k in res for r in res[k] if r.end == "Cap")}
    for kind in ("careful", "optimizer"):
        v[kind + "_win"] = len(wins(kind)) / seeds
        v[kind + "_med"] = med(wins(kind))
    lo, hi = target_window()
    if BUILT:       # a careless player may sit at the cap; only the thinking players must finish
        v["capped"] = sum(1 for k in ("careful", "optimizer") for r in res[k] if r.end == "Cap")
    v["ok"] = {
        "idle": v["idle"] is not None and (v["idle"] >= IDLE_NOT_BEFORE if BUILT else 240 <= v["idle"] <= 330),
        "careful": v["careful_win"] >= 0.5 and v["careful_med"] is not None and lo <= v["careful_med"] <= hi,
        "optimizer": v["optimizer_win"] >= 0.5 and v["optimizer_med"] is not None and lo <= v["optimizer_med"] <= hi,
        "careless": v["careless_win"] < 0.5,
        "cap": v["capped"] == 0,
    }
    if BUILT:
        v["newcomer_win"] = len(wins("newcomer")) / seeds
        v["dumper_t9"] = sum(1 for r in res["dumper"] if 9 in r.buy_t) / seeds
        v["mat_delay"] = gated_delay_s(res)
        v["ok"]["newcomer"] = v["newcomer_win"] >= 0.5
        v["ok"]["dumper"] = v["dumper_t9"] <= 0.1
        v["ok"]["mat_delay"] = v["mat_delay"] <= 180
    v["pass"] = all(v["ok"].values())
    return v


def targets_text(results, seeds):
    v = verdict(results, seeds)
    ok = lambda b: "PASS" if b else "FAIL"
    f = lambda x: "never" if x is None else f"{x:.0f}"
    lo, hi = target_window()
    idle_goal = f"at least {IDLE_NOT_BEFORE:.0f} s" if BUILT else "in 240-330 s"
    extra = []
    if BUILT:
        extra = [f"  newcomer (sorts right, slow): win rate {v['newcomer_win']:.0%} (>=50%)  {ok(v['ok']['newcomer'])}",
                 f"  dumper (all to Pengepul): buys #09 in {v['dumper_t9']:.0%} of runs (<=10%)  {ok(v['ok']['dumper'])}",
                 f"  materials: worst gated median wait {v['mat_delay'] / 60:.1f} min (<=3 min)  {ok(v['ok']['mat_delay'])}"]
    return [
        f"  idle flood median {idle_goal}: {f(v['idle'])} s  {ok(v['ok']['idle'])}",
        f"  careful: win rate {v['careful_win']:.0%} (>=50%), median win {f(v['careful_med'])} s ({lo}-{hi})  {ok(v['ok']['careful'])}",
        f"  optimizer: win rate {v['optimizer_win']:.0%} (>=50%), median win {f(v['optimizer_med'])} s ({lo}-{hi})  {ok(v['ok']['optimizer'])}",
        f"  careless mostly loses: win rate {v['careless_win']:.0%}  {ok(v['ok']['careless'])}",
        f"  no run past {RUN_CAP:.0f} s cap: {v['capped']} capped  {ok(v['ok']['cap'])}",
    ] + extra


def table(names, seeds):
    print(f"{'preset':<22}{'idle':>7}{'carefulW':>10}{'carMed':>8}{'optW':>7}{'optMed':>8}{'carlessW':>10}{'cap':>5}  pass")
    for name in names:
        reset_defaults()
        apply_overrides(PRESETS[name])
        v = verdict(collect(seeds), seeds)
        f = lambda x: "-" if x is None else f"{x:.0f}"
        print(f"{name:<22}{f(v['idle']):>7}{v['careful_win']:>10.0%}{f(v['careful_med']):>8}"
              f"{v['optimizer_win']:>7.0%}{f(v['optimizer_med']):>8}{v['careless_win']:>10.0%}{v['capped']:>5}  "
              f"{'PASS' if v['pass'] else 'fail'}")
    reset_defaults()


if __name__ == "__main__":
    main()
