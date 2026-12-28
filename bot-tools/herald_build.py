"""
Camelot Herald: writes runtime\\herald\\herald.html, one page with every bot and player, guilds, kills, the war and the 8v8 arena.

It only reads the world database and the server log, never writes to them. Its own history (kills, realm points over time,
arena matches) is kept in runtime\\herald\\herald_history.db, because the game itself doesn't keep it.

Usage:  python herald_build.py <game folder, the one that contains "runtime">
"""
import glob, json, os, re, sqlite3, sys, time, zlib
from datetime import datetime

HERE = os.path.dirname(os.path.abspath(__file__))
KEEP_DAYS = 8            # single kills and hourly realm point snapshots are kept this long; totals are kept for ever
CLASSES = {1: "Paladin", 2: "Armsman", 3: "Scout", 4: "Minstrel", 5: "Theurgist", 6: "Cleric", 7: "Wizard", 8: "Sorcerer", 9: "Infiltrator",
           10: "Friar", 11: "Mercenary", 12: "Necromancer", 13: "Cabalist", 19: "Reaver", 21: "Thane", 22: "Warrior", 23: "Shadowblade",
           24: "Skald", 25: "Hunter", 26: "Healer", 27: "Spiritmaster", 28: "Shaman", 29: "Runemaster", 30: "Bonedancer", 31: "Berserker",
           32: "Savage", 40: "Eldritch", 41: "Enchanter", 42: "Mentalist", 43: "Blademaster", 44: "Hero", 45: "Champion", 46: "Warden",
           47: "Druid", 48: "Bard", 49: "Nightshade", 50: "Ranger", 55: "Animist", 56: "Valewalker", 63: "Sluaghbinder"}
RACES = {1: "Briton", 2: "Avalonian", 3: "Highlander", 4: "Saracen", 5: "Norseman", 6: "Troll", 7: "Dwarf", 8: "Kobold", 9: "Celt",
         10: "Firbolg", 11: "Elf", 12: "Lurikeen", 13: "Inconnu", 14: "Valkyn", 15: "Sylvan"}
REALMS = {"Albion": 1, "_FirstPlayerRealm": 1, "Midgard": 2, "Hibernia": 3, "_LastPlayerRealm": 3}

STAMP = re.compile(r"^(\d\d)/(\d\d) (\d\d):(\d\d):(\d\d) ")
KILL = re.compile(r'RVR_BOT_KILLED victim=(.+?) id=(\d+) realm=(\w+) .*?killer="([^"]*)" killerRealm=(\w+) killerType=(\w+) region=(\d+) zone="([^"]*)"')
A_START = re.compile(r'ARENA_START (?:sim=1 )?instance=(\d+)(?:.*?player="([^"]*)")?(?:.*?guildA="([^"]*)" realmA=(\w+) guildB="([^"]*)" realmB=(\w+))?(?:.*? guild="([^"]*)")?')
A_REPORT = re.compile(r'ARENA_REPORT sim=(\d) instance=(\d+) seconds=(\d+) deathsA=(\d+) deathsB=(\d+) teamA="([^"]*)" teamB="([^"]*)" deaths="([^"]*)"')
A_END = re.compile(r'ARENA_END instance=(\d+) result="([^"]*)" aliveA=(\d+) aliveB=(\d+)')


def history(folder):
    os.makedirs(folder, exist_ok=True)
    h = sqlite3.connect(os.path.join(folder, "herald_history.db"))
    h.executescript("""
        CREATE TABLE IF NOT EXISTS kills(t INTEGER, killer TEXT, krealm INTEGER, victim INTEGER, zone TEXT, PRIMARY KEY(t, killer, victim)) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS totals(killer TEXT, krealm INTEGER, victim INTEGER, n INTEGER, last INTEGER, PRIMARY KEY(killer, krealm, victim)) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS rp(t INTEGER PRIMARY KEY, data BLOB);
        CREATE TABLE IF NOT EXISTS arena(t INTEGER PRIMARY KEY, data TEXT);
        CREATE TABLE IF NOT EXISTS played(k TEXT PRIMARY KEY, s INTEGER);
        CREATE TABLE IF NOT EXISTS real(day TEXT, k TEXT, seen INTEGER, front INTEGER, rp INTEGER, deaths INTEGER, PRIMARY KEY(day, k)) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS real_last(k TEXT PRIMARY KEY, p INTEGER, d INTEGER, front INTEGER) WITHOUT ROWID;
        CREATE TABLE IF NOT EXISTS state(k TEXT PRIMARY KEY, v TEXT);""")
    return h


def get(h, k, default=None):
    r = h.execute("SELECT v FROM state WHERE k=?", (k,)).fetchone()
    return json.loads(r[0]) if r else default


def put(h, k, v):
    h.execute("INSERT OR REPLACE INTO state VALUES(?,?)", (k, json.dumps(v)))


def stamp(line, year, now):
    m = STAMP.match(line)
    if not m:
        return None
    mo, d, hh, mm, ss = map(int, m.groups())
    try:
        t = int(datetime(year, mo, d, hh, mm, ss).timestamp())
    except ValueError:
        return None
    return t if t < now + 86400 else int(datetime(year - 1, mo, d, hh, mm, ss).timestamp())


def read_log(h, path, offset, now, open_matches):
    """Reads the new part of a log. Returns the offset of the last whole line."""
    year = datetime.fromtimestamp(now).year
    with open(path, "rb") as f:
        f.seek(offset)
        for raw in f:
            if not raw.endswith(b"\n"):
                break
            offset += len(raw)
            if b"RVR_BOT_KILLED" not in raw and b"ARENA_" not in raw:
                continue
            line = raw.decode("utf-8", "replace")
            t = stamp(line, year, now)
            if t is None:
                continue
            if m := KILL.search(line):
                victim, killer, krealm, region = int(m[2]), m[4], REALMS.get(m[5], 0), int(m[7])
                if region < 1000 and krealm and killer:     # the arena is counted apart
                    if h.execute("INSERT OR IGNORE INTO kills VALUES(?,?,?,?,?)", (t, killer, krealm, victim, m[8])).rowcount:
                        h.execute("INSERT INTO totals VALUES(?,?,?,1,?) ON CONFLICT(killer,krealm,victim) DO UPDATE SET n=n+1, last=max(last,excluded.last)",
                                  (killer, krealm, victim, t))
            elif "| ARENA_START " in line and (m := A_START.search(line)):
                open_matches[m[1]] = {"player": m[2], "a": m[3], "ra": REALMS.get(m[4], 0), "b": m[5] or m[7], "rb": REALMS.get(m[6], 0)}
            elif "| ARENA_REPORT " in line and (m := A_REPORT.search(line)):
                g = open_matches.setdefault(m[2], {})
                g.update(sim=int(m[1]), s=int(m[3]), da=int(m[4]), db=int(m[5]), ta=m[6].split(","), tb=m[7].split(","), deaths=m[8])
            elif "| ARENA_END " in line and (m := A_END.search(line)):
                g = open_matches.pop(m[1], None)
                if g and "ta" in g:
                    a, b = int(m[3]), int(m[4])
                    g.update(la=a, lb=b, w="a" if b == 0 and a else "b" if a == 0 and b else "")
                    h.execute("INSERT OR IGNORE INTO arena VALUES(?,?)", (t, json.dumps(g)))
    return offset


def first_line(path):
    with open(path, "rb") as f:
        return f.readline(400).decode("utf-8", "replace").strip()


def update_log(h, logs, now):
    live = os.path.join(logs, "server.log")
    if not os.path.exists(live):
        return
    head, at = get(h, "log_head"), get(h, "log_at", 0)
    matches = get(h, "arena_open", {})
    now_head = first_line(live)
    if head != now_head or at > os.path.getsize(live):      # rotated: finish the old one first
        for old in sorted(glob.glob(os.path.join(logs, "server.20*.log")), key=os.path.getmtime):
            if head is None and now - os.path.getmtime(old) < KEEP_DAYS * 86400:
                read_log(h, old, 0, now, matches)
            elif head is not None and first_line(old) == head:
                read_log(h, old, at, now, matches)
        at = 0
    at = read_log(h, live, at, now, matches)
    put(h, "log_head", now_head)
    put(h, "log_at", at)
    put(h, "arena_open", matches)


def snapshot(h, rp, t):
    last = h.execute("SELECT max(t) FROM rp").fetchone()[0] or 0
    if t - last >= 3500:
        h.execute("INSERT OR REPLACE INTO rp VALUES(?,?)", (t, zlib.compress(json.dumps(rp, separators=(",", ":")).encode(), 9)))


def playing(h, online, t):
    """Time played: whoever is in the world now has played since the last look (at most 15 minutes of it)."""
    r = h.execute("SELECT v FROM state WHERE k='played'").fetchone()
    passed = t - int(r[0]) if r else 0
    if 0 < passed <= 900:
        h.executemany("INSERT INTO played VALUES(?,?) ON CONFLICT(k) DO UPDATE SET s=s+excluded.s", [(k, passed) for k in online])
    h.execute("INSERT OR REPLACE INTO state VALUES('played',?)", (str(t),))


FRONTIER = {"Forest Sauvage", "Snowdonia", "Pennine Mountains", "Hadrian's Wall", "Uppland", "Yggdra Forest", "Jamtland Mountains", "Odin's Gate",
            "Mount Collory", "Cruachan Gorge", "Breifine", "Emain Macha"}


def real_pace(h, people, t):
    """Measured while the server runs: for each bot and day, seconds online, seconds in the frontier, realm points earned, deaths. The offline-time
    simulation takes its realm points per hour from this. Skipped when the bots' realm points may hold simulated ones (the server started again)."""
    away = sum(p["am"] for p in people)
    seen, stamp = get(h, "real_at", 0), [away]
    passed = t - seen
    last = {k: (rp, d, f) for k, rp, d, f in h.execute("SELECT k, p, d, front FROM real_last")}
    if 0 < passed <= 900 and get(h, "real_away") == stamp:
        day = time.strftime("%Y-%m-%d", time.localtime(t))
        rows = []
        for p in people:
            old = last.get(p["k"])
            if p.get("pl") or not old:      # only bots that were online at the last look too (or have just gone)
                continue
            front = (old[2] + (1 if p["on"] and p["z"] in FRONTIER else 0)) / 2
            rows.append((day, p["k"], passed if p["on"] else passed // 2, int(passed * front), max(0, p["p"] - old[0]), max(0, p["d"] - old[1])))
        h.executemany("INSERT INTO real VALUES(?,?,?,?,?,?) ON CONFLICT(day, k) DO UPDATE SET seen=seen+excluded.seen, front=front+excluded.front, "
                      "rp=rp+excluded.rp, deaths=deaths+excluded.deaths", rows)
    h.execute("DELETE FROM real_last")
    h.executemany("INSERT INTO real_last VALUES(?,?,?,?)", [(p["k"], p["p"], p["d"], 1 if p["z"] in FRONTIER else 0) for p in people if p["on"] and not p.get("pl")])
    put(h, "real_at", t)
    put(h, "real_away", stamp)


def rp_before(h, t):
    """The realm points at the snapshot nearest to that moment. (moment, {key: rp})"""
    r = h.execute("SELECT t, data FROM rp ORDER BY abs(t-?) LIMIT 1", (t,)).fetchone()
    return (r[0], json.loads(zlib.decompress(r[1]))) if r else (None, {})


def clean(h, now):
    old = now - KEEP_DAYS * 86400
    h.execute("DELETE FROM kills WHERE t<?", (old,))
    h.execute("DELETE FROM rp WHERE t<?", (old,))


def epoch(utc):
    try:
        return int(datetime.fromisoformat(str(utc)[:19] + "+00:00").timestamp())
    except ValueError:
        return 0


def world(database):
    c = sqlite3.connect("file:" + os.path.abspath(database).replace("\\", "/").replace("#", "%23").replace("?", "%3f") + "?mode=ro", uri=True, timeout=20)
    c.execute("PRAGMA query_only=1")
    tables = {r[0] for r in c.execute("SELECT name FROM sqlite_master WHERE type='table'")}
    q = lambda table, sql: c.execute(sql).fetchall() if table in tables else []
    guilds = {r[0]: r for r in q("Guild", "SELECT GuildID, GuildName, Realm, RealmPoints FROM Guild WHERE COALESCE(IsStartingGuild,0)=0")}
    of = {str(b): g for b, g in q("offline_bot_guild_members", "SELECT BotId, GuildId FROM offline_bot_guild_members")}
    of.update({str(b): g for b, g in q("offline_world_bot_guild", "SELECT BotId, GuildID FROM offline_world_bot_guild")})
    people = []
    for r in q("offline_world_bots", "SELECT BotId, Name, Realm, ClassName, RaceName, Level, RealmPoints, COALESCE(DeathCount,0), IsOnline, ZoneName, SerializedSpecs, LastUpdateUtc "
                                     "FROM offline_world_bots WHERE COALESCE(IsRetired,0)=0"):
        people.append(dict(k=str(r[0]), n=r[1], r=r[2], c=r[3] or "", e=r[4] or "", l=r[5], p=r[6] or 0, g=of.get(str(r[0])), on=r[8], d=r[7], z=r[9] or "", s=r[10] or "", u=epoch(r[11])))
    for r in q("DOLCharacters", "SELECT Name, Realm, Class, Race, Level, RealmPoints, GuildID, SerializedSpecs, SerializedRealmAbilities, DeathsPvP, "
                                "KillsAlbionDeathBlows+KillsMidgardDeathBlows+KillsHiberniaDeathBlows, KillsAlbionPlayers+KillsMidgardPlayers+KillsHiberniaPlayers, "
                                "KillsAlbionSolo+KillsMidgardSolo+KillsHiberniaSolo, LastPlayed, PlayedTime FROM DOLCharacters"):
        people.append(dict(k="p:" + r[0], n=r[0], r=r[1], c=CLASSES.get(r[2], "Adventurer"), e=RACES.get(r[3], ""), l=r[4], p=r[5] or 0, g=r[6], on=0, z="", s=r[7] or "",
                           u=0, pl=1, ra=r[8] or "", pd=r[9] or 0, pk=r[10] or 0, ph=r[11] or 0, ps=r[12] or 0, pt=r[14] or 0))
    people = [p for p in people if p["r"] in (1, 2, 3) and p["n"]]
    keeps = [list(r) for r in q("Keep", "SELECT Name, Realm, OriginalRealm, Level, COALESCE(ClaimedGuildName,'') FROM Keep WHERE OriginalRealm IN (1,2,3) AND Name NOT LIKE '%Portal Keep%'")]
    relics = [list(r) for r in q("Relic", "SELECT Realm, OriginalRealm, relicType FROM Relic WHERE OriginalRealm IN (1,2,3)")]
    nemesis = q("offline_bot_nemesis", "SELECT BotId, KillerName, KillerRealm, Kills, LastUtc FROM offline_bot_nemesis")
    has = "offline_bot_away" in tables and any(r[1] == "Minutes" for r in c.execute("PRAGMA table_info(offline_bot_away)"))
    away = {str(r[0]): (r[1], r[2], r[3]) for r in q("offline_bot_away", f"SELECT BotId, Kills, Deaths, {'Minutes' if has else 0} FROM offline_bot_away")}   # while the server was off
    for p in people:
        p["ak"], p["ad"], p["am"] = away.get(p["k"], (0, 0, 0))
    c.close()
    return people, guilds, keeps, relics, nemesis


def build(game):
    now = int(time.time())
    runtime = os.path.join(game, "runtime")
    folder = os.path.join(runtime, "herald")
    people, guilds, keeps, relics, nemesis = world(os.path.join(runtime, "data", "opendaoc.sqlite3.db"))
    h = history(folder)
    update_log(h, os.path.join(runtime, "server", "logs"), now)
    snapshot(h, {p["k"]: p["p"] for p in people}, now)
    playing(h, [p["k"] for p in people if p["on"]], now)
    real_pace(h, people, now)
    clean(h, now)
    h.commit()
    played = dict(h.execute("SELECT k, s FROM played"))

    index = {p["k"]: i for i, p in enumerate(people)}
    by_name = {(p["n"], p["r"]): i for i, p in enumerate(people)}
    # Who killed whom, all time: the game's own memory of killers, or our count from the log where that is higher.
    pairs = {}
    for bot, killer, krealm, n, last in nemesis:
        a, b = by_name.get((killer, krealm)), index.get(str(bot))
        if a is not None and b is not None:
            pairs[a, b] = [n, epoch(last)]
    for killer, krealm, victim, n, last in h.execute("SELECT killer, krealm, victim, n, last FROM totals"):
        a, b = by_name.get((killer, krealm)), index.get(str(victim))
        if a is not None and b is not None:
            old = pairs.get((a, b), [0, 0])
            pairs[a, b] = [max(n, old[0]), max(last, old[1])]
    kills, deaths = [0] * len(people), [0] * len(people)
    for (a, b), (n, _) in pairs.items():
        kills[a] += n
        deaths[b] += n
    for i, p in enumerate(people):
        if p.get("pl"):
            kills[i], deaths[i] = max(kills[i], p["pk"]), p["pd"]
        else:
            kills[i], deaths[i] = kills[i] + p["ak"], deaths[i] + p["ad"]
    recent = {1: [0] * len(people), 7: [0] * len(people)}
    lost = {1: [0] * len(people), 7: [0] * len(people)}
    feed, heat = [], {}
    for t, killer, krealm, victim, zone in h.execute("SELECT t, killer, krealm, victim, zone FROM kills ORDER BY t DESC"):
        a, b = by_name.get((killer, krealm)), index.get(str(victim))
        for days in (1, 7):
            if t >= now - days * 86400:
                if a is not None: recent[days][a] += 1
                if b is not None: lost[days][b] += 1
        if t >= now - 86400:
            heat[zone] = heat.get(zone, 0) + 1
        if len(feed) < 60 and a is not None and b is not None:
            feed.append([t, a, b, zone])
    since = {}
    gained = {}
    for days in (1, 7):
        t, was = rp_before(h, now - days * 86400)
        since[days] = t
        gained[days] = [max(0, p["p"] - was[p["k"]]) if p["k"] in was else 0 for p in people]
    gids = {g: i for i, g in enumerate(guilds)}
    # a player's match belongs to his guild, not to his name: the matches kept before the server wrote the guild get it here, once
    mine = {p["n"]: guilds[p["g"]] for p in people if p.get("pl") and p["g"] in guilds}
    sides = {g[1]: g[2] for g in guilds.values()}
    for t, d in h.execute("SELECT t, data FROM arena").fetchall():
        g = json.loads(d)
        before = dict(g)
        if not g.get("a") and g.get("player") in mine:
            g["a"], g["ra"] = mine[g["player"]][1], mine[g["player"]][2]
        for team in ("a", "b"):
            if g.get(team) in sides:
                g["r" + team] = g.get("r" + team) or sides[g[team]]
        if g != before:
            h.execute("UPDATE arena SET data=? WHERE t=?", (json.dumps(g), t))
    h.commit()
    data = dict(
        now=now, since=[since[1], since[7]], first=(h.execute("SELECT min(t) FROM kills").fetchone()[0] or now),
        guilds=[[g[1], g[2]] for g in guilds.values()],
        people=[[p["n"], p["r"], p["c"], p["e"], p["l"], p["p"], gids.get(p["g"], -1), kills[i], deaths[i], gained[1][i], gained[7][i], recent[1][i], recent[7][i],
                 lost[1][i], lost[7][i], p["on"] or 0, p["z"], p["s"], p.get("pl", 0), p.get("ra", ""), p.get("ph", 0), p.get("ps", 0),
                 p["pt"] // 60 if p.get("pl") else played.get(p["k"], 0) // 60 + p["am"]] for i, p in enumerate(people)],
        pairs=[x for (a, b), (n, last) in pairs.items() for x in (a, b, n, last)],
        feed=feed, heat=sorted(heat.items(), key=lambda z: -z[1])[:10], keeps=keeps, relics=relics,
        arena=[[t, json.loads(d)] for t, d in h.execute("SELECT t, data FROM arena ORDER BY t DESC LIMIT 400")])
    h.close()
    page = open(os.path.join(HERE, "herald_page.html"), encoding="utf-8").read()
    text = json.dumps(data, ensure_ascii=False, separators=(",", ":")).replace("</", "<\\/")
    out = os.path.join(folder, "herald.html")
    with open(out + ".tmp", "w", encoding="utf-8") as f:
        f.write(page.replace("/*DATA*/null", text, 1))
    os.replace(out + ".tmp", out)
    return data, out


if __name__ == "__main__":
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    d, path = build(os.path.abspath(sys.argv[1]))
    print(f"{path}: {len(d['people'])} characters, {len(d['guilds'])} guilds, {len(d['pairs']) // 4} rivalries, {len(d['arena'])} arena matches")
