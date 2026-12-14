"""
Brings back the bots retired by the "newcomer stream" (Activity "Retired from play..."): IsRetired=0.
Nothing else changes (level, items, money and RP stay as they were).

Usage:  python db_unretire_bots.py <runtime\\data folder>            (dry run: shows how many and which)
        python db_unretire_bots.py <runtime\\data folder> --apply    (apply, after a backup)

SERVER STOPPED.
"""
import os, shutil, sqlite3, sys

if len(sys.argv) < 2:
    sys.exit(__doc__)
DATA = os.path.abspath(sys.argv[1])
APPLY = "--apply" in sys.argv
DB = os.path.join(DATA, "opendaoc.sqlite3.db")
if not os.path.exists(DB):
    sys.exit(f"Database not found: {DB}")

con = sqlite3.connect(DB, timeout=3)
rows = con.execute("SELECT BotId, Name, Realm, ClassName, Level FROM offline_world_bots "
                   "WHERE IsRetired=1 AND Activity LIKE 'Retired from play%' ORDER BY Realm, BotId").fetchall()
print(f"Retired bots to bring back: {len(rows)}")
for bot_id, name, realm, cls, level in rows[:20]:
    print(f"  {bot_id} {name} realm={realm} {cls} {level}")
if len(rows) > 20:
    print("  ...")
if not rows:
    sys.exit(0)
if not APPLY:
    sys.exit("Dry run: nothing changed. Add --apply to apply.")
if os.path.exists(DB + "-wal") and os.path.getsize(DB + "-wal") > 0:
    sys.exit("The -wal file is not empty: close server and launcher and try again.")
backup = DB + ".backup-before-unretire"
shutil.copy2(DB, backup)
con.execute("UPDATE offline_world_bots SET IsRetired=0, IsOnline=0, Activity='Back from a break', "
            "LastTimeRowUpdated=datetime('now') WHERE IsRetired=1 AND Activity LIKE 'Retired from play%'")
con.commit()
con.execute("PRAGMA wal_checkpoint(TRUNCATE)")
print(f"Done: {len(rows)} bots back in play (backup: {backup})")
