"""
Offline DAoC Living Server - one-off world edit: two kinds of bot guild per realm.

  * GANK guilds (default 10 per realm): exactly 8 level 50 RvR bots, in the owner's three fixed setups per realm (SETUPS
    below, used in turn). A slot such as "Eldritch:Void" takes the Eldritch with the highest Void spec.
    With the patch (rvr_botai_patch.py) they always group together, as a roaming eight.
  * ZERG guilds (default 3 per realm, about 50 bots each): level 50 RvR bots, no setup rules, no stealthers.
    They form full groups of 8 among themselves and run with the zerg (sieges).
Every other bot leaves the bot guilds (it roams as today: pick-up eights, small groups, solo).
The existing bot guilds are reused (names, banks, emblems stay); the ones left over stay empty.
Bots in YOUR guild, your characters and the bot Neil are never touched.

Run with SERVER AND LAUNCHER CLOSED:
    python db_guild_types.py              (dry run: shows the plan)
    python db_guild_types.py --apply      (backup, then edit)
    python db_guild_types.py --gank 10 --zerg 3 --zerg-size 50 --apply
"""
import os, sys, uuid, shutil, sqlite3, datetime, random

HERE = os.path.dirname(os.path.abspath(__file__))
args = sys.argv[1:]
APPLY = "--apply" in args
def opt(name, default, cast=int):
    return cast(args[args.index(name) + 1]) if name in args else default
GANK = opt("--gank", 10)
ZERG = opt("--zerg", 3)
ZERG_SIZE = opt("--zerg-size", 50)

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

# fixed setups; each slot lists the class to use first, then substitutes for the same role
# Owner's three setups per realm (Dec 8). "Class:Line" prefers the bot with the highest spec in that line.
SETUPS = {
    1: [  # Albion
        [["Sorcerer"], ["Theurgist", "Wizard"], ["Cleric", "Friar"], ["Cleric", "Friar"], ["Paladin"], ["Minstrel"],
         ["Cabalist", "Wizard"], ["Armsman", "Paladin"]],
        [["Sorcerer"], ["Sorcerer:Body Magic"], ["Cabalist:Body Magic"], ["Minstrel"], ["Paladin"], ["Cleric", "Friar"],
         ["Cleric", "Friar"], ["Theurgist", "Wizard"]],
        [["Sorcerer"], ["Cleric", "Friar"], ["Cleric", "Friar"], ["Paladin"], ["Armsman", "Paladin"], ["Mercenary", "Reaver"],
         ["Mercenary", "Reaver"], ["Reaver", "Mercenary"]],
    ],
    2: [  # Midgard (setup 1 was given with 7 classes: the eighth is a Skald for speed)
        [["Healer"], ["Healer"], ["Shaman", "Healer"], ["Bonedancer", "Runemaster"], ["Runemaster", "Spiritmaster"],
         ["Spiritmaster", "Runemaster"], ["Warrior", "Thane"], ["Skald"]],
        [["Healer"], ["Healer:Augmentation"], ["Shaman", "Healer"], ["Warrior", "Thane"], ["Savage", "Berserker"],
         ["Berserker", "Savage"], ["Berserker", "Savage"], ["Thane", "Warrior"]],
        [["Healer"], ["Healer"], ["Shaman", "Healer"], ["Runemaster", "Spiritmaster"], ["Warrior", "Thane"],
         ["Bonedancer", "Runemaster"], ["Berserker", "Savage"], ["Thane", "Warrior"]],
    ],
    3: [  # Hibernia
        [["Bard"], ["Druid", "Warden"], ["Druid", "Warden"], ["Hero", "Champion"], ["Blademaster", "Hero"],
         ["Blademaster", "Hero"], ["Valewalker", "Champion"], ["Eldritch:Void"]],
        [["Bard"], ["Druid", "Warden"], ["Druid", "Warden"], ["Eldritch:Mana"], ["Enchanter:Mana"], ["Enchanter:Mana"],
         ["Warden", "Druid"], ["Hero", "Champion"]],  # bomb group
        [["Bard"], ["Druid", "Warden"], ["Druid", "Warden"], ["Hero", "Champion"], ["Warden", "Druid"], ["Champion", "Hero"],
         ["Mentalist", "Enchanter"], ["Eldritch:Void"]],
    ],
}
STEALTH = {"Infiltrator", "Scout", "Nightshade", "Ranger", "Shadowblade", "Hunter"}
TITLES = ["Warlord", "Captain", "Lieutenant", "Veteran", "Veteran", "Veteran", "Veteran", "Soldier", "Soldier", "Recruit"]

con = sqlite3.connect(DB, timeout=3)
con.row_factory = sqlite3.Row
if os.path.exists(DB + "-wal") and os.path.getsize(DB + "-wal") > 0:
    sys.exit("The -wal file is not empty: close server and launcher and try again.")
try:
    con.execute("BEGIN IMMEDIATE"); con.execute("ROLLBACK")
except sqlite3.OperationalError as e:
    sys.exit(f"Database locked ({e}): close server and launcher.")
if con.execute("PRAGMA integrity_check").fetchone()[0] != "ok":
    sys.exit("integrity_check failed")

tables = {r[0] for r in con.execute("SELECT name FROM sqlite_master WHERE type='table'")}
player_guild_bots = set()
if "offline_world_bot_guild" in tables:
    cols = [r[1] for r in con.execute("PRAGMA table_info(offline_world_bot_guild)")]
    if "BotId" in cols:
        player_guild_bots = {r[0] for r in con.execute("SELECT BotId FROM offline_world_bot_guild")}

now = datetime.datetime.now(datetime.timezone.utc)
iso = now.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")
rng = random.Random(20261208)
REALM = {1: "Albion", 2: "Midgard", 3: "Hibernia"}
plan = []  # (realm, [(guild, kind, ordinal, [botIds])], [guilds left empty])

for realm in (1, 2, 3):
    guilds = [dict(r) for r in con.execute(
        "SELECT g.GuildID, g.GuildName, b.Ordinal FROM Guild g JOIN offline_bot_guilds b ON b.GuildId=g.GuildID "
        "WHERE b.Realm=? ORDER BY b.Ordinal", (realm,))]
    if len(guilds) < GANK + ZERG:
        sys.exit(f"{REALM[realm]}: {GANK + ZERG} bot guilds needed, only {len(guilds)} exist. Use fewer --gank/--zerg.")
    bots = [dict(r) for r in con.execute(
        "SELECT BotId, Name, ClassName, SerializedSpecs FROM offline_world_bots WHERE Realm=? AND Level=50 AND IsRetired=0 "
        "AND ObjectiveKind='RvR' AND BotId NOT IN (SELECT BotId FROM offline_hired_companions) ORDER BY BotId", (realm,))]
    bots = [b for b in bots if b["BotId"] not in player_guild_bots]
    rng.shuffle(bots)
    byclass = {}
    for b in bots:
        byclass.setdefault(b["ClassName"], []).append(b)
    taken = set()
    def spec(b, line):
        for part in (b.get("SerializedSpecs") or "").split(";"):
            name, _, lvl = part.partition("|")
            if name == line:
                return int(lvl or 0)
        return 0
    def take(classes):
        for entry in classes:
            cls, _, line = entry.partition(":")
            free = [b for b in byclass.get(cls, []) if b["BotId"] not in taken]
            if line:
                free.sort(key=lambda b: -spec(b, line))
            if free:
                taken.add(free[0]["BotId"]); return free[0]
        return None
    assign = []
    for i in range(GANK):
        members = []
        for slot in SETUPS[realm][i % len(SETUPS[realm])]:
            b = take(slot)
            if b is None:
                sys.exit(f"{REALM[realm]}: not enough bots for role {slot} of gank guild {i + 1}. Use fewer --gank.")
            members.append(b)
        assign.append((guilds[i], "gank", 1000 + i, members))
    rest = [b for b in bots if b["BotId"] not in taken and b["ClassName"] not in STEALTH]
    if len(rest) < ZERG * ZERG_SIZE:
        sys.exit(f"{REALM[realm]}: {ZERG} zerg guilds of {ZERG_SIZE} need {ZERG * ZERG_SIZE} bots, only {len(rest)} available.")
    for j in range(ZERG):
        members = rest[j * ZERG_SIZE:(j + 1) * ZERG_SIZE]
        assign.append((guilds[GANK + j], "zerg", 2000 + j, members))
    plan.append((realm, assign, guilds[GANK + ZERG:]))

for realm, assign, empty in plan:
    print(f"== {REALM[realm]}")
    for g, kind, ordinal, members in assign:
        extra = ", ".join(m["ClassName"] for m in members) if kind == "gank" else f"{len(members)} bot"
        print(f"  {kind:5s} {g['GuildName']:32s} {extra}")
    if empty:
        print(f"  left empty: {', '.join(g['GuildName'] for g in empty)}")
print(f"\nGuilded bots after the change: {sum(len(m) for _, a, _ in plan for _, _, _, m in a)}; the other bots leave the bot guilds.")

if not APPLY:
    print("\nDry run only. To apply: python db_guild_types.py --apply (server and launcher closed)")
    sys.exit(0)

backup = DB + ".backup-before-guild-types"
shutil.copy2(DB, backup)
print(f"\nBackup: {backup}")
with con:
    for realm, assign, empty in plan:
        realm_guilds = [g["GuildID"] for g, _, _, _ in assign] + [g["GuildID"] for g in empty]
        con.executemany("DELETE FROM offline_bot_guild_members WHERE GuildId=?", [(gid,) for gid in realm_guilds])
        for g, kind, ordinal, members in assign:
            con.execute("UPDATE offline_bot_guilds SET Ordinal=?, Charter='Rvr' WHERE GuildId=?", (ordinal, g["GuildID"]))
            for rank, m in enumerate(members):
                level = 0 if rank == 0 else 1 if rank == 1 else 9
                con.execute("DELETE FROM offline_bot_guild_members WHERE BotId=?", (m["BotId"],))
                con.execute(
                    "INSERT INTO offline_bot_guild_members (BotId, GuildId, RankLevel, JoinedUtc, LastTimeRowUpdated, offline_bot_guild_members_ID) "
                    "VALUES (?,?,?,?,?,?)", (m["BotId"], g["GuildID"], level, iso, now.strftime("%Y-%m-%d %H:%M:%S"), str(uuid.uuid4())))
print("Done. Start the server: gank guilds roam as fixed eights, zerg guilds form their groups and go to sieges.")
