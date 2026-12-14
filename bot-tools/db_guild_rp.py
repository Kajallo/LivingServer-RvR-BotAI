"""
Realm points of bot guilds (Camelot Herald / Living Server tab): bot guilds had 0 RP because the points earned by
bots never reached the guild. This script raises each bot guild's RP to the sum of its bot members' RP (only when
that is higher than the current value). From then on the patch (rvr_botai_patch.py) adds every RP a bot earns to
its guild, as for players.
Server and launcher closed.
    python db_guild_rp.py            (show only)
    python db_guild_rp.py --apply    (write, with backup)
"""
import os, sys, shutil, sqlite3
HERE = os.path.dirname(os.path.abspath(__file__))
APPLY = "--apply" in sys.argv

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
if "offline_bot_guild_members" not in tables or "offline_world_bots" not in tables:
    sys.exit("Bot guild tables not found: nothing to do.")
rows = con.execute("""
    SELECT g.GuildID, g.GuildName, COALESCE(g.RealmPoints,0), SUM(COALESCE(b.RealmPoints,0))
    FROM Guild g
    JOIN offline_bot_guild_members m ON m.GuildId = g.GuildID
    JOIN offline_world_bots b ON b.BotId = m.BotId AND COALESCE(b.IsRetired,0) = 0
    GROUP BY g.GuildID, g.GuildName, g.RealmPoints""").fetchall()
changes = [(gid, name, cur, total) for gid, name, cur, total in rows if total > cur]
print(f"Bot guilds: {len(rows)}, to update: {len(changes)}")
for gid, name, cur, total in sorted(changes, key=lambda r: -r[3])[:10]:
    print(f"  {name}: {cur:,} -> {total:,} RP")
if not changes:
    sys.exit("Already done: nothing to change.")
if not APPLY:
    sys.exit("Dry run only. Use --apply.")
if os.path.exists(DB + "-wal") and os.path.getsize(DB + "-wal") > 0:
    sys.exit("The -wal file is not empty: close server and launcher and try again.")
backup = DB + ".backup-before-guild-rp"
if not os.path.exists(backup):
    shutil.copy2(DB, backup)
con.executemany("UPDATE Guild SET RealmPoints=? WHERE GuildID=?", [(total, gid) for gid, _, _, total in changes])
con.commit(); con.execute("PRAGMA wal_checkpoint(TRUNCATE)")
print(f"Done: {len(changes)} guilds updated (backup: {backup})")
