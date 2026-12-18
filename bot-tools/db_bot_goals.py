"""
Offline DAoC Living Server - goals of level 50 bots: 55% RvR, 40% PvE groups, 5% solo PvE (gank guilds and stealthers always RvR: about 70% of the level 50 population in the frontier).
Edits playable-v0.37c-classic\\runtime\\server\\bot-goals.json (read only at server start).
First backup: bot-goals.json.originale (first run only).

Usage (server stopped):
    python db_bot_goals.py                  (dry run: shows the values)
    python db_bot_goals.py --apply          (edit)
    python db_bot_goals.py --rvr 40 --apply (RvR share of the non-exempt level 50 bots; the rest is 5% solo PvE and
                                             PvE groups). The choice is saved in rvr-setup.json and reused by later runs
                                             (the installer runs this script too). RVR-SETUP.cmd asks for it.
"""
import os, sys, json, shutil

HERE = os.path.dirname(os.path.abspath(__file__))
PATH = os.path.abspath(os.path.join(HERE, "..", "playable-v0.37c-classic", "runtime", "server", "bot-goals.json"))
SETUP = os.path.join(HERE, "rvr-setup.json")
saved = {}
if os.path.exists(SETUP):
    with open(SETUP, encoding="utf-8") as f:
        saved = json.load(f)
rvr = saved.get("rvr", 55)
if "--rvr" in sys.argv:
    rvr = max(0, min(95, int(sys.argv[sys.argv.index("--rvr") + 1])))
    if "--apply" in sys.argv:
        saved["rvr"] = rvr
        with open(SETUP, "w", encoding="utf-8") as f:
            json.dump(saved, f, indent=2)
WANT = {"SoloPve": 5, "GroupPve": 95 - rvr, "RvR": rvr, "Battlegrounds": 0}

if not os.path.exists(PATH):
    sys.exit(f"File not found: {PATH}. Start the launcher/server once to create it, then run again.")
with open(PATH, encoding="utf-8-sig") as f:
    data = json.load(f)
print("File:", PATH)
print("Level 50 now:    ", data.get("Level50"))
print("Level 50 wanted: ", WANT)
if data.get("Level50") == WANT:
    print("Already done."); sys.exit(0)
if "--apply" not in sys.argv:
    print("Dry run only. Use --apply."); sys.exit(0)
backup = PATH + ".originale"
if not os.path.exists(backup):
    shutil.copy2(PATH, backup)
    print("Backup:", backup)
data["Level50"] = WANT
with open(PATH, "w", encoding="utf-8") as f:
    json.dump(data, f, indent=2)
print("Done. Takes effect at the next server start.")
