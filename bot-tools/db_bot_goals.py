"""
Offline DAoC Living Server - goals of level 50 bots: 55% RvR, 40% PvE groups, 5% solo PvE (gank guilds and stealthers always RvR: about 70% of the level 50 population in the frontier).
Edits playable-v0.37c-classic\\runtime\\server\\bot-goals.json (read only at server start).
First backup: bot-goals.json.originale (first run only).

Usage (server stopped):
    python db_bot_goals.py           (dry run: shows the values)
    python db_bot_goals.py --apply   (edit)
"""
import os, sys, json, shutil

HERE = os.path.dirname(os.path.abspath(__file__))
PATH = os.path.abspath(os.path.join(HERE, "..", "playable-v0.37c-classic", "runtime", "server", "bot-goals.json"))
WANT = {"SoloPve": 5, "GroupPve": 40, "RvR": 55, "Battlegrounds": 0}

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
