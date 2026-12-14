"""
Changes ONE server setting in the database (ServerProperty table). Server and launcher closed.
    python db_set_property.py rvr_bot_disengage False
    python db_set_property.py rvr_bot_disengage            (only shows the current value)
"""
import os, sys, shutil, sqlite3
HERE = os.path.dirname(os.path.abspath(__file__))
def _find_db():
    env = os.environ.get("OFFLINEDAOC_DB")
    if env:
        return os.path.abspath(env)
    for base in (os.path.join(HERE, "..", "playable-v0.37c-classic"), os.path.join(HERE, ".."), os.path.join(HERE, "..", "..")):
        p = os.path.abspath(os.path.join(base, "runtime", "data", "opendaoc.sqlite3.db"))
        if os.path.exists(p):
            return p
    sys.exit("Database not found. Set the OFFLINEDAOC_DB variable.")
DB = _find_db()
if len(sys.argv) < 2:
    sys.exit(__doc__)
key = sys.argv[1]
con = sqlite3.connect(DB, timeout=3)
row = con.execute("SELECT Value FROM ServerProperty WHERE Key=?", (key,)).fetchone()
if row is None:
    sys.exit(f"Property {key} not found.")
print(f"{key} = {row[0]}")
if len(sys.argv) < 3:
    sys.exit(0)
if str(row[0]) == sys.argv[2]:
    sys.exit(f"Already {sys.argv[2]}: nothing to change.")
if os.path.exists(DB + "-wal") and os.path.getsize(DB + "-wal") > 0:
    sys.exit("The -wal file is not empty: close server and launcher and try again.")
backup = DB + ".backup-before-set-property"
i = 1
while os.path.exists(backup):
    i += 1; backup = f"{DB}.backup-before-set-property-{i}"
shutil.copy2(DB, backup)
con.execute("UPDATE ServerProperty SET Value=?, LastTimeRowUpdated=datetime('now') WHERE Key=?", (sys.argv[2], key))
con.commit(); con.execute("PRAGMA wal_checkpoint(TRUNCATE)")
print(f"{key} -> {sys.argv[2]}  (backup: {backup})")
