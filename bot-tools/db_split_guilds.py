"""
Offline DAoC Living Server - one-off world edit: many small bot guilds instead of 3 macro guilds per realm.

Per realm the guilded bots PLUS a share of the unguilded ones (--share S, default 0.5 of the bots from level 5)
are spread over N guilds (default 20, --guilds N). The existing bot guilds are kept (bank/merit stays), the new ones
are ALL Rvr charter (Guild + 10 GuildRank rows + offline_bot_guilds row), then members are re-assigned:
  Raiding (40+) and RvR get the highest levels, Crafting/Social the middle, Leveling the lowest.
Rank 0 = highest level, about 1 in 12 is rank 1, the rest rank 9 (same rule as the server).
Bots in YOUR guild, and your characters, are never touched.

Run with SERVER AND LAUNCHER CLOSED:
    python db_split_guilds.py              (dry run)
    python db_split_guilds.py --apply      (backup, then edit)
    python db_split_guilds.py --guilds 24 --share 0.6 --apply
"""
import os, sys, uuid, shutil, sqlite3, datetime, random

HERE = os.path.dirname(os.path.abspath(__file__))
args = [a for a in sys.argv[1:]]
APPLY = "--apply" in args
N = 20
SHARE = 0.5
if "--guilds" in args:
    N = int(args[args.index("--guilds") + 1])
if "--share" in args:
    SHARE = float(args[args.index("--share") + 1])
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

# fill order, highest levels first; charter pattern repeats if N > len
PATTERN = ["Raiding", "Rvr", "Rvr", "Crafting", "Social", "Social", "Leveling", "Leveling",
           "Raiding", "Rvr", "Crafting", "Social", "Leveling", "Rvr", "Social", "Leveling"]
DUES = {"Rvr": 5, "Raiding": 5, "Crafting": 3, "Leveling": 2, "Social": 0}
TITLES = {
    "Rvr": ["Warlord", "Captain", "Lieutenant", "Veteran", "Veteran", "Veteran", "Veteran", "Soldier", "Soldier", "Recruit"],
    "Leveling": ["Guildmaster", "Officer", "Officer", "Elder", "Elder", "Elder", "Elder", "Member", "Member", "Novice"],
    "Social": ["Host", "Steward", "Steward", "Regular", "Regular", "Regular", "Regular", "Friend", "Friend", "Newcomer"],
    "Raiding": ["Raid Leader", "Raid Officer", "Raid Officer", "Veteran", "Veteran", "Veteran", "Veteran", "Raider", "Raider", "Recruit"],
    "Crafting": ["Master Artisan", "Foreman", "Foreman", "Journeyman", "Journeyman", "Journeyman", "Journeyman", "Apprentice", "Apprentice", "Novice"],
}
NAMES = {
    1: ["Knights of the Silver Lance", "Camelot Vanguard", "The Pendragon Guard", "Cotswold Rangers", "Avalon Wayfarers",
        "Black Mountain Hunters", "Lyonesse Company", "Hadrian's Wall Watch", "Sherwood Fletchers", "The Round Table Irregulars",
        "Dartmoor Wardens", "Albion Steelworks", "Caer Ulfwych Sentinels", "The Gilded Quill", "Ludlow Free Company", "Westmarch Lancers",
        "Excalibur's Edge", "Severn Bridge Guard", "Mordred's Bane", "Gawain's Company", "Lancelot's Lions", "Merlin's Circle",
        "The White Hart", "Camlann Remnant", "Pennine Wolves", "Stonehenge Sentries", "Tintagel Watch", "Glastonbury Pilgrims"],
    2: ["Sons of the Frost Wolf", "Jordheim Shieldbreakers", "Valkyrie's Choir", "The Iron Hearth", "Svasud Raiders",
        "Mjolnir's Own", "Fennel Longships", "Hagall Rune Council", "Vale Hunters", "Gjalpinulva Wardens",
        "Aegir's Ale Hall", "Kobold Slayers", "The Frostbitten Few", "Uppland Smiths", "Ravenwood Skalds", "Nordmark Brothers",
        "Odin's Chosen", "Thor's Hammerfall", "Fenrir's Pack", "Bifrost Guard", "Yggdrasil Roots", "Loki's Gambit",
        "Valhalla Bound", "Draugr Hunters", "Skadi's Archers", "Njord Seafarers", "Baldur's Light", "Hel's Gate Watch"],
    3: ["Tuatha Grove Circle", "Emain Macha Wardens", "The Silver Branch", "Cruachan Hounds", "Sylvan Hollow Kin",
        "Shannon Reavers", "Tir na Nog Smiths", "Moonlit Fianna", "Clonmel Clovers", "Druid's Hand Company",
        "Connla's Well", "Brigid's Hearth", "The Wild Hunt Few", "Lough Gur Trappers", "Fomorian Bane", "Oak and Ember",
        "Cuchulainn's Hounds", "Dagda's Cauldron", "Lugh's Spear", "Morrigan's Crows", "Finn's Warband", "Boann's River Guard",
        "The Red Branch", "Samhain Wardens", "Banshee's Cry", "Giant's Causeway Clan", "Cernunnos Hunt", "Dun Scaith Raiders"],
}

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

now = datetime.datetime.now(datetime.timezone.utc)
iso = now.strftime("%Y-%m-%dT%H:%M:%S.%f0Z")
used_names = {r[0] for r in con.execute("SELECT GuildName FROM Guild")}
rng = random.Random(20261123)
plan = []  # (realm, guild list, members)

for realm in (1, 2, 3):
    guilds = [dict(r) for r in con.execute(
        "SELECT g.GuildID, g.GuildName, b.Charter, b.Ordinal FROM Guild g JOIN offline_bot_guilds b ON b.GuildId=g.GuildID "
        "WHERE b.Realm=? ORDER BY b.Ordinal", (realm,))]
    bots = [dict(r) for r in con.execute(
        "SELECT m.BotId, w.Level FROM offline_bot_guild_members m JOIN offline_bot_guilds b ON b.GuildId=m.GuildId "
        "JOIN offline_world_bots w ON w.BotId=m.BotId WHERE b.Realm=?", (realm,))]
    eligible = con.execute("SELECT COUNT(*) FROM offline_world_bots WHERE Realm=? AND Level>=5 AND IsRetired=0", (realm,)).fetchone()[0]
    free = [dict(r) for r in con.execute(
        "SELECT BotId, Level FROM offline_world_bots WHERE Realm=? AND Level>=5 AND IsRetired=0 AND BotId NOT IN (SELECT BotId FROM offline_hired_companions) "
        "AND BotId NOT IN (SELECT BotId FROM offline_bot_guild_members) ORDER BY BotId", (realm,))]
    rng.shuffle(free)
    want = max(0, int(round(eligible * SHARE)) - len(bots))
    newbots = free[:want]
    existing_ids = {b["BotId"] for b in bots}
    bots += newbots
    bots.sort(key=lambda b: (-b["Level"], b["BotId"]))
    if not bots:
        continue
    # keep the existing guilds' charters; every new guild is Rvr
    charters = [g["Charter"] for g in guilds]
    while len(charters) < N:
        charters.append("Rvr")
    new_count = len(charters) - len(guilds)
    pool = [n for n in NAMES[realm] if n not in used_names]
    if len(pool) < new_count:
        sys.exit(f"{new_count} new names needed for realm {realm}, only {len(pool)} available: use fewer guilds (--guilds).")
    rng.shuffle(pool)
    for i in range(new_count):
        name = pool[i]; used_names.add(name)
        guilds.append({"GuildID": str(uuid.uuid4()), "GuildName": name, "Charter": charters[len(guilds)],
                       "Ordinal": max(g["Ordinal"] for g in guilds) + 1, "new": True})
    # fill order by pattern priority: raiding, rvr, crafting, social, leveling
    prio = {"Raiding": 0, "Rvr": 1, "Crafting": 2, "Social": 3, "Leveling": 4}
    order = sorted(guilds, key=lambda g: (prio[g["Charter"]], g["Ordinal"]))
    k = len(order); base, extra = divmod(len(bots), k)
    pos = 0; assign = {}
    for i, g in enumerate(order):
        size = base + (1 if i < extra else 0)
        chunk = bots[pos:pos + size]; pos += size
        assign[g["GuildID"]] = chunk
    plan.append((realm, guilds, assign, existing_ids))

print("DB:", DB, "| guilds per realm:", N, "| guilded bot share:", SHARE)
for realm, guilds, assign, existing_ids in plan:
    print(f"\nRegno {realm}:")
    for g in guilds:
        m = assign[g["GuildID"]]
        lv = (min(b['Level'] for b in m), max(b['Level'] for b in m)) if m else None
        print(f"  {'NEW   ' if g.get('new') else 'exists'} {g['Charter']:9} {g['GuildName']:32} members={len(m):3} levels={lv}")

if not APPLY:
    print("\nDry run. Nessuna modifica. Usa --apply."); sys.exit(0)

backup = DB + ".backup-before-split-guilds"
i = 1
while os.path.exists(backup):
    i += 1; backup = f"{DB}.backup-before-split-guilds-{i}"
shutil.copy2(DB, backup); print("\nBackup:", backup)

con.isolation_level = None
con.execute("BEGIN IMMEDIATE")
try:
    for realm, guilds, assign, existing_ids in plan:
        for g in guilds:
            gid = g["GuildID"]; ch = g["Charter"]
            if g.get("new"):
                con.execute(
                    "INSERT INTO Guild (GuildID,GuildName,Realm,GuildBanner,GuildBannerLostTime,Motd,oMotd,AllianceID,Emblem,RealmPoints,"
                    "BountyPoints,Webpage,Email,Dues,Bank,DuesPercent,HaveGuildHouse,GuildHouseNumber,GuildLevel,BonusType,BonusStartTime,"
                    "MeritPoints,IsStartingGuild,LastTimeRowUpdated,Guild_ID) VALUES (?,?,?,0,'2000-01-01 00:00:00','','',NULL,0,0,0,'','',?,0,?,0,0,0,0,"
                    "'2000-01-01 00:00:00',0,0,?,?)",
                    (gid, g["GuildName"], realm, 1 if DUES[ch] else 0, DUES[ch], iso, str(uuid.uuid4())))
                tmpl = con.execute("SELECT * FROM GuildRank WHERE GuildID=(SELECT GuildID FROM offline_bot_guilds WHERE Charter='Leveling' AND Realm=? LIMIT 1) ORDER BY RankLevel", (realm,)).fetchall()
                for r in tmpl:
                    con.execute(
                        "INSERT INTO GuildRank (GuildID,Title,RankLevel,Alli,Emblem,Buff,GcHear,GcSpeak,OcHear,OcSpeak,AcHear,AcSpeak,Invite,Promote,Remove,View,Claim,Upgrade,Release,Dues,Withdraw,LastTimeRowUpdated,GuildRank_ID) "
                        "VALUES (?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?,?)",
                        (gid, TITLES[ch][r["RankLevel"]], r["RankLevel"], r["Alli"], r["Emblem"], r["Buff"], r["GcHear"], r["GcSpeak"], r["OcHear"], r["OcSpeak"],
                         r["AcHear"], r["AcSpeak"], r["Invite"], r["Promote"], r["Remove"], r["View"], r["Claim"], r["Upgrade"], r["Release"], r["Dues"], r["Withdraw"], iso, str(uuid.uuid4())))
                con.execute("INSERT INTO offline_bot_guilds (GuildId,Realm,Charter,Ordinal,FounderBotId,CreatedUtc,LastTimeRowUpdated,offline_bot_guilds_ID) VALUES (?,?,?,?,0,?,'0001-01-01 00:00:00',?)",
                            (gid, realm, ch, g["Ordinal"], iso, str(uuid.uuid4())))
            members = assign[gid]  # already sorted by level desc
            officers = max(1, round(len(members) / 12)) if len(members) > 1 else 0
            for idx, b in enumerate(members):
                rank = 0 if idx == 0 else (1 if idx <= min(officers, 3) else 9)
                if b["BotId"] in existing_ids:
                    con.execute("UPDATE offline_bot_guild_members SET GuildId=?, RankLevel=?, LastTimeRowUpdated=? WHERE BotId=?", (gid, rank, iso, b["BotId"]))
                else:
                    con.execute("INSERT INTO offline_bot_guild_members (BotId,GuildId,RankLevel,JoinedUtc,LastTimeRowUpdated,offline_bot_guild_members_ID) VALUES (?,?,?,?,?,?)",
                                (b["BotId"], gid, rank, iso, iso, str(uuid.uuid4())))
    con.execute("UPDATE ServerProperty SET Value=?, LastTimeRowUpdated=datetime('now') WHERE Key='bot_guild_share'", (str(SHARE),))
    con.execute("COMMIT")
except Exception:
    con.execute("ROLLBACK"); raise
# check
for realm, guilds, assign, existing_ids in plan:
    n = con.execute("SELECT COUNT(*) FROM offline_bot_guilds WHERE Realm=?", (realm,)).fetchone()[0]
    print(f"Realm {realm}: {n} bot guilds")
if con.execute("PRAGMA integrity_check").fetchone()[0] != "ok":
    sys.exit("WARNING: integrity_check failed, restore the backup")
con.execute("PRAGMA wal_checkpoint(TRUNCATE)")
print("Done. Rollback: restore the file .backup-before-split-guilds")
