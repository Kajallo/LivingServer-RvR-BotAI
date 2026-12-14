"""
Offline DAoC Living Server - RP/xp payout for enemy bots (Thidranki and battlegrounds) and population.

  rp_worth_seconds = 30  : a bot that was just killed is worth RP again after 30 seconds (default 300: in
                           battlegrounds bots respawn at once and are "worth no RP").
  bot_schedule_mode = off: all bots are online together (with 'clock' they follow the PC clock and the population
                           is not full outside peak hours).

With SERVER AND LAUNCHER CLOSED:
    python db_rp_pay.py            (dry run)
    python db_rp_pay.py --apply    (backup, then edit)
"""
import os, sys, shutil, sqlite3

HERE = os.path.dirname(os.path.abspath(__file__))
APPLY = "--apply" in sys.argv
WANT = {"rp_worth_seconds": "30", "bot_schedule_mode": "off"}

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

if os.path.exists(DB + "-wal") and os.path.getsize(DB + "-wal") > 0:
    sys.exit("The -wal file is not empty: close server and launcher and try again.")
con = sqlite3.connect(DB, timeout=3)
try:
    con.execute("BEGIN IMMEDIATE"); con.execute("ROLLBACK")
except sqlite3.OperationalError as e:
    sys.exit(f"Database locked ({e}): close server and launcher.")
print("Database:", DB)
for k, v in WANT.items():
    row = con.execute("SELECT Value FROM ServerProperty WHERE Key=?", (k,)).fetchone()
    print(f"  {k}: {row[0] if row else '(missing)'} -> {v}")
    if row is None:
        sys.exit(f"Property {k} does not exist in this version: nothing changed.")
if not APPLY:
    print("\nDry run only. Nothing changed. Use --apply."); sys.exit(0)
backup = DB + ".backup-before-rp-pay"
i = 1
while os.path.exists(backup):
    i += 1; backup = f"{DB}.backup-before-rp-pay-{i}"
shutil.copy2(DB, backup); print("Backup:", backup)
for k, v in WANT.items():
    con.execute("UPDATE ServerProperty SET Value=?, LastTimeRowUpdated=datetime('now') WHERE Key=?", (v, k))
con.commit()
con.execute("PRAGMA wal_checkpoint(TRUNCATE)")
print("Done. Takes effect at the next server start. Rollback: restore the file .backup-before-rp-pay")
