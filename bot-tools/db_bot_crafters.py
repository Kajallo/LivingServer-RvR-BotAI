"""
Crafters among bots: a bot's personality type is fixed once, when it is created. Most bots were created while the
crafter share was 7%, so there are ~48 crafters per realm even when bot_crafter_share_percent is 15. This script
raises each realm's crafters to the wanted share (default 15%) by turning some Leveler bots into Crafters, then
Socialite, Explorer and Daredevil (never NoLifer). The choice is stable (always the same bots) and the script can be
run again: when the share is already reached it changes nothing. The server enrols new crafters by itself (main
trade and training) on their first crafting trip.
Server and launcher closed.
    python db_bot_crafters.py                  (show only)
    python db_bot_crafters.py --apply          (write, with backup)
    python db_bot_crafters.py --percent 20     (another share)
"""
import os, sys, shutil, sqlite3, hashlib, datetime
HERE = os.path.dirname(os.path.abspath(__file__))
APPLY = "--apply" in sys.argv
PERCENT = 15
if "--percent" in sys.argv:
    PERCENT = int(sys.argv[sys.argv.index("--percent") + 1])
CRAFTER, NOLIFER = 4, 5
ORDER = {0: 0, 1: 1, 3: 2, 2: 3}  # Leveler, Socialite, Explorer, Daredevil
REALMS = {1: "Albion", 2: "Midgard", 3: "Hibernia"}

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
con = sqlite3.connect(DB, timeout=3)
tables = {r[0] for r in con.execute("SELECT name FROM sqlite_master WHERE type='table'")}
if "offline_bot_types" not in tables or "offline_world_bots" not in tables:
    sys.exit("Bot type table not found (bot_crafters off?): nothing to do.")
bots = con.execute("""SELECT b.BotId, b.Realm, t.PersonalityType FROM offline_world_bots b
    JOIN offline_bot_types t ON t.BotId = b.BotId WHERE COALESCE(b.IsRetired,0) = 0 AND b.BotId > 0""").fetchall()
stable = lambda bot_id: hashlib.sha1(f"crafter-{bot_id}".encode()).hexdigest()
changes = []
print(f"Wanted share: {PERCENT}% of the bots of each realm")
for realm, name in REALMS.items():
    mine = [b for b in bots if b[1] == realm]
    crafters = sum(1 for b in mine if b[2] == CRAFTER)
    target = round(len(mine) * PERCENT / 100)
    need = max(0, target - crafters)
    pool = sorted((b for b in mine if b[2] in ORDER), key=lambda b: (ORDER[b[2]], stable(b[0])))
    picked = pool[:need]
    changes += picked
    print(f"  {name}: bots {len(mine)}, crafters {crafters} -> {crafters + len(picked)}")
if not changes:
    sys.exit("Already done: nothing to change.")
if not APPLY:
    sys.exit("Dry run only. Use --apply.")
if os.path.exists(DB + "-wal") and os.path.getsize(DB + "-wal") > 0:
    sys.exit("The -wal file is not empty: close server and launcher and try again.")
backup = DB + ".backup-before-crafters"
if not os.path.exists(backup):
    shutil.copy2(DB, backup)
now = datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%S.0000000Z")
con.executemany("UPDATE offline_bot_types SET PersonalityType=?, StoredUtc=? WHERE BotId=?", [(CRAFTER, now, b[0]) for b in changes])
con.commit(); con.execute("PRAGMA wal_checkpoint(TRUNCATE)")
print(f"Done: {len(changes)} bots turned into Crafters (backup: {backup})")
