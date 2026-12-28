"""
Offline DAoC Living Server - gank guilds back to their eight.

A gank guild (db_guild_types.py) is exactly 8 bots in a 1.65 setup. Over time some got extra members (stealthers,
archers and others that joined later). This keeps, in each gank guild, the 8 members that joined first (the setup made
by db_guild_types.py), stealthers and archers last, and takes the others out of the guild: they go back to roaming as
any other bot. Bots in YOUR guild are never touched. Run with SERVER AND LAUNCHER CLOSED:
    python db_gank_trim.py            (dry run)
    python db_gank_trim.py --apply
"""
import os, sys, sqlite3, shutil, datetime

HERE = os.path.dirname(os.path.abspath(__file__))
APPLY = "--apply" in sys.argv[1:]
STEALTH_OR_ARCHER = {"Infiltrator", "Scout", "Nightshade", "Ranger", "Shadowblade", "Hunter"}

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

con = sqlite3.connect(DB, timeout=3)
if os.path.exists(DB + "-wal") and os.path.getsize(DB + "-wal") > 0:
    sys.exit("The -wal file is not empty: close server and launcher and try again.")
try:
    con.execute("BEGIN IMMEDIATE"); con.execute("ROLLBACK")
except sqlite3.OperationalError as e:
    sys.exit(f"Database locked ({e}): close server and launcher.")

guilds = con.execute("SELECT g.GuildID, g.GuildName FROM Guild g JOIN offline_bot_guilds b ON b.GuildId=g.GuildID "
                     "WHERE b.Ordinal BETWEEN 1000 AND 1999 ORDER BY b.Realm, b.Ordinal").fetchall()
drop = []
for gid, name in guilds:
    rows = con.execute("SELECT m.BotId, w.Name, w.ClassName, m.JoinedUtc FROM offline_bot_guild_members m "
                       "JOIN offline_world_bots w ON w.BotId=m.BotId WHERE m.GuildId=?", (gid,)).fetchall()
    if len(rows) <= 8:
        continue
    rows.sort(key=lambda r: (r[2] in STEALTH_OR_ARCHER, r[3] or "", r[0]))
    keep, out = rows[:8], rows[8:]
    print(f"{name}: keeps {', '.join(r[2] for r in keep)}; out: {', '.join(f'{r[1]} ({r[2]})' for r in out)}")
    drop += [r[0] for r in out]

if not drop:
    print("Every gank guild already has 8 members: nothing to do.")
    sys.exit(0)
if not APPLY:
    print(f"\n{len(drop)} bots would leave their gank guild. Dry run only: use --apply.")
    sys.exit(0)
backup = DB + ".before-gank-trim-" + datetime.datetime.now().strftime("%Y%m%d-%H%M%S")
shutil.copy2(DB, backup)
with con:
    con.executemany("DELETE FROM offline_bot_guild_members WHERE BotId=?", [(b,) for b in drop])
print(f"\n{len(drop)} bots left their gank guild. Backup: {backup}")
