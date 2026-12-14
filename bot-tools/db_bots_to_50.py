"""
Offline DAoC Living Server - raises every bot under level 50 to level 50 (hired companions excluded).

For each bot changed: Level=50, Experience=start of level 50, UnspentSpecPoints=0, and SerializedSpecs /
SerializedBuildPlan / SerializedAbilities are cleared. At the next start the server gives them an era build,
trains them on load (like the launcher's "+ Lv.50" bots) and gives them basic equipment.
Realm points, money, position and guilds are not touched.

With SERVER AND LAUNCHER CLOSED:
    python db_bots_to_50.py            (dry run, no changes)
    python db_bots_to_50.py --apply    (backup, then edit)
"""
import os, sys, shutil, sqlite3

HERE = os.path.dirname(os.path.abspath(__file__))
APPLY = "--apply" in sys.argv
EXCLUDE = set()  # names (lower case) to leave alone
XP50 = 169999999950  # GamePlayer.XPForLevel, index 49 (like the existing level 50 bots)
def _find_db():
    env = os.environ.get("OFFLINEDAOC_DB")
    if env:
        return os.path.abspath(env)
    for base in (os.path.join(HERE, "..", "playable-v0.37c-classic"), os.path.join(HERE, ".."), os.path.join(HERE, "..", "..")):
        p = os.path.abspath(os.path.join(base, "runtime", "data", "opendaoc.sqlite3.db"))
        if os.path.exists(p):
            return p
    sys.exit("Database not found. Set the OFFLINEDAOC_DB variable to the path of opendaoc.sqlite3.db")
DB = _find_db()

if not os.path.exists(DB):
    sys.exit(f"Database not found: {DB}")
if os.path.exists(DB + "-wal") and os.path.getsize(DB + "-wal") > 0:
    sys.exit("The -wal file is not empty: close server and launcher and try again.")
con = sqlite3.connect(DB, timeout=3)
try:
    con.execute("BEGIN IMMEDIATE"); con.execute("ROLLBACK")
except sqlite3.OperationalError as e:
    sys.exit(f"Database locked ({e}): close server and launcher.")
if con.execute("PRAGMA integrity_check").fetchone()[0] != "ok":
    sys.exit("integrity_check failed")

# companions hired by the player stay as they are (the player manages level, specs and abilities)
try:
    HIRED = {r[0] for r in con.execute("SELECT BotId FROM offline_hired_companions")}
except sqlite3.Error:
    HIRED = set()
rows = [r for r in con.execute("SELECT BotId, Name, Realm, Level, ClassName FROM offline_world_bots WHERE Level<50 AND IsRetired=0").fetchall()
        if r[0] not in HIRED]
todo = [r for r in rows if (r[1] or "").strip().lower() not in EXCLUDE]
skipped = [r for r in rows if (r[1] or "").strip().lower() in EXCLUDE]
print("Database:", DB)
print(f"Bots under 50: {len(rows)} | to raise to 50: {len(todo)} | excluded: {[(r[1], r[3]) for r in skipped]}")
for realm in (1, 2, 3):
    print(f"  Realm {realm}: {sum(1 for r in todo if r[2] == realm)}")
if not APPLY:
    print("\nDry run only. Nothing changed. Use --apply."); sys.exit(0)
if not todo:
    print("Nothing to do."); sys.exit(0)

# a single backup, overwritten each time (one new 140 MB copy per run used to pile up)
backup = DB + ".backup-before-bots-to-50"
shutil.copy2(DB, backup); print("Backup:", backup)

con.isolation_level = None
con.execute("BEGIN IMMEDIATE")
try:
    for r in todo:
        con.execute("UPDATE offline_world_bots SET Level=50, Experience=?, UnspentSpecPoints=0, SerializedSpecs='', "
                    "SerializedBuildPlan='', SerializedAbilities='', LastUpdateUtc=LastUpdateUtc WHERE BotId=? AND Level<50", (XP50, r[0]))
    con.execute("COMMIT")
except Exception:
    con.execute("ROLLBACK"); raise
left = len([1 for (i,) in con.execute("SELECT BotId FROM offline_world_bots WHERE Level<50 AND IsRetired=0") if i not in HIRED])
if con.execute("PRAGMA integrity_check").fetchone()[0] != "ok":
    sys.exit("WARNING: integrity_check failed, restore the backup")
con.execute("PRAGMA wal_checkpoint(TRUNCATE)")
print(f"Done. Bots still under 50: {left}. Rollback: restore the file .backup-before-bots-to-50")
