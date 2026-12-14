"""
Offline DAoC Living Server - raises the bots' skill profile to the maximum possible without recompiling.

1) rvr_bot_awareness = veteran: the starting tier of bots and RvR groups becomes 15% Casual / 45% Average / 40% Veteran
   (with 'normal' it is 30/50/20), and bots notice enemies from farther away and react faster.
2) offline_bot_skill: for every bot all six facets (reactions, positioning, pulls, fire, buffs, power) are set as if
   it had played ~1700 hours, so every bot climbs at once to the highest tier the game allows it (one tier above its
   starting tier, never beyond Veteran). Bots without a row get one.
The code patch (rvr_botai_patch.py) then makes every bot Veteran.

With SERVER AND LAUNCHER CLOSED:
    python db_bot_skill_max.py            (dry run)
    python db_bot_skill_max.py --apply    (backup, then edit)
"""
import os, sys, shutil, sqlite3, uuid, datetime

HERE = os.path.dirname(os.path.abspath(__file__))
APPLY = "--apply" in sys.argv
XP = 100000.0   # minutes of experience per facet (the scale is ~3462 min: e^-29 ~ maximum)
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

bots = con.execute("SELECT BotId, Realm FROM offline_world_bots").fetchall()
have = {r[0] for r in con.execute("SELECT CharacterId FROM offline_bot_skill WHERE PersonKey LIKE 'c:%'")}
missing = [b for b in bots if b[0] not in have]
upd = con.execute("SELECT COUNT(*) FROM offline_bot_skill s JOIN offline_world_bots w ON w.BotId=s.CharacterId WHERE s.PersonKey LIKE 'c:%'").fetchone()[0]
print("Database:", DB)
print(f"Bots: {len(bots)} | skill rows to update: {upd} | rows to create: {len(missing)}")
print("rvr_bot_awareness:", con.execute("SELECT Value FROM ServerProperty WHERE Key='rvr_bot_awareness'").fetchone()[0], "-> veteran")
if not APPLY:
    print("\nDry run only. Nothing changed. Use --apply."); sys.exit(0)

backup = DB + ".backup-before-skill-max"
i = 1
while os.path.exists(backup):
    i += 1; backup = f"{DB}.backup-before-skill-max-{i}"
shutil.copy2(DB, backup); print("Backup:", backup)

now = datetime.datetime.now(datetime.timezone.utc)
iso = now.strftime("%Y-%m-%dT%H:%M:%S.%f0Z"); row_iso = now.strftime("%Y-%m-%d %H:%M:%S.%f0Z")
con.isolation_level = None
con.execute("BEGIN IMMEDIATE")
try:
    con.execute("UPDATE offline_bot_skill SET Tier=2, ReactionsXp=?, PositioningXp=?, PullsXp=?, FireXp=?, BuffsXp=?, PowerXp=?, UpdatedUtc=?, LastTimeRowUpdated=? "
                "WHERE PersonKey LIKE 'c:%' AND CharacterId IN (SELECT BotId FROM offline_world_bots)", (XP,) * 6 + (iso, row_iso))
    for bot_id, realm in missing:
        con.execute("INSERT INTO offline_bot_skill (PersonKey,CharacterId,Realm,Tier,ReactionsXp,PositioningXp,PullsXp,FireXp,BuffsXp,PowerXp,UpdatedUtc,LastTimeRowUpdated,offline_bot_skill_ID) "
                    "VALUES (?,?,?,2,?,?,?,?,?,?,?,?,?)", (f"c:{bot_id}", bot_id, realm) + (XP,) * 6 + (iso, row_iso, str(uuid.uuid4())))
    con.execute("UPDATE ServerProperty SET Value='veteran', LastTimeRowUpdated=datetime('now') WHERE Key='rvr_bot_awareness'")
    con.execute("COMMIT")
except Exception:
    con.execute("ROLLBACK"); raise
if con.execute("PRAGMA integrity_check").fetchone()[0] != "ok":
    sys.exit("WARNING: integrity_check failed, restore the backup")
con.execute("PRAGMA wal_checkpoint(TRUNCATE)")
print("Done. Rollback: restore the file .backup-before-skill-max")
