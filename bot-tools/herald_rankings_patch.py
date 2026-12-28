"""
Launcher patch: the "world goes on while the server is off" switch and the shifts schedule in SETTINGS, and our rankings (kills, K/D, realm rank per realm and per class, guilds, realms) to the page
the launcher writes when you press the Herald button. Applies to clean 1.2.3 sources.

Usage:  python herald_rankings_patch.py <source\\tools folder> [--apply]
"""
import os, sys

EDITS = {
    "DAoCLivingServer.Launcher/HeraldPage.cs": [("        File.Move(temporary, path, overwrite: true);\n        return path;\n    }\n\n    public static string Build(", "        File.Move(temporary, path, overwrite: true);\n        // patch (new Herald): bot-tools\\\\herald_build.py writes herald.html beside this page; the button opens that one while it is kept up to date\n        string modern = Path.Combine(outputFolder, \"herald.html\");\n        return File.Exists(modern) && DateTime.UtcNow - File.GetLastWriteTimeUtc(modern) < TimeSpan.FromDays(2) ? modern : path;\n    }\n\n    public static string Build("), ("        return Render(nowLocal, characters, guildNames, botGuild, keeps, relics, firsts, wanted, events, bestiary, crafters, milestones);\n    }", "        string page = Render(nowLocal, characters, guildNames, botGuild, keeps, relics, firsts, wanted, events, bestiary, crafters, milestones);\n        // patch (classifiche): le nostre classifiche prima del censimento\n        try\n        {\n            string rankings = Rankings(c, tables, characters);\n            int at = page.IndexOf(\"<section><h2>Census\", StringComparison.Ordinal);\n            page = at >= 0 ? page.Insert(at, rankings) : page.Replace(\"</main>\", rankings + \"</main>\");\n        }\n        catch (Exception) { /* le classifiche sono un'aggiunta: senza, la pagina resta quella di prima */ }\n        return page;\n    }\n\n    // ---- patch (classifiche): le classifiche del nostro Herald, lette dal database ogni volta che la pagina viene scritta ----\n\n    /// <summary>Kills, deaths, realm ranks per realm and class, guilds and realms, before the Census.</summary>\n    public static string Rankings(SQLiteConnection c, HashSet<string> tables, List<Character> characters)\n    {\n        string E(string s) => WebUtility.HtmlEncode(s ?? \"\");\n        string Realm(int realm) => realm is >= 1 and <= 3 ? $\"<span class=\\\"realm {RealmCss[realm]}\\\">{RealmNames[realm]}</span>\" : \"\";\n        var kills = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);\n        var deaths = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);\n        var botNames = new Dictionary<long, string>();\n        if (tables.Contains(\"offline_world_bots\"))\n            foreach (var r in Rows(c, \"SELECT BotId, Name FROM offline_world_bots WHERE COALESCE(IsRetired,0)=0\"))\n                botNames[Long(r[0])] = Str(r[1]);\n        if (tables.Contains(\"offline_bot_nemesis\"))\n            foreach (var r in Rows(c, \"SELECT BotId, KillerName, Kills FROM offline_bot_nemesis\"))\n            {\n                string killer = Str(r[1]);\n                long count = Long(r[2]);\n                if (killer.Length > 0) kills[killer] = kills.GetValueOrDefault(killer) + count;\n                if (botNames.TryGetValue(Long(r[0]), out string? victim)) deaths[victim] = deaths.GetValueOrDefault(victim) + count;\n            }\n        if (tables.Contains(\"DOLCharacters\"))\n            foreach (var r in Rows(c, \"SELECT Name, DeathsPvP, KillsAlbionDeathBlows, KillsMidgardDeathBlows, KillsHiberniaDeathBlows FROM DOLCharacters\"))\n            {\n                string name = Str(r[0]);\n                kills[name] = Math.Max(kills.GetValueOrDefault(name), Long(r[2]) + Long(r[3]) + Long(r[4]));\n                deaths[name] = Long(r[1]);\n            }\n        var people = characters.GroupBy(ch => ch.Name, StringComparer.OrdinalIgnoreCase).Select(g => g.First()).ToList();\n        long K(Character ch) => kills.GetValueOrDefault(ch.Name);\n        long D(Character ch) => deaths.GetValueOrDefault(ch.Name);\n        string Ratio(Character ch) => (K(ch) / (double)Math.Max(1, D(ch))).ToString(\"0.00\", CultureInfo.InvariantCulture);\n        string Who(Character ch) => ch.IsBot ? \"\" : \" <span class=\\\"muted\\\">(player)</span>\";\n        var h = new StringBuilder();\n\n        // Top 10 of each realm.\n        h.Append(\"<section><h2>Realm Ranks of Each Realm</h2><div class=\\\"realms\\\">\");\n        for (int realm = 1; realm <= 3; realm++)\n        {\n            h.Append($\"<div class=\\\"card {RealmCss[realm]}\\\"><h3>{RealmNames[realm]}</h3><table>\");\n            int place = 1;\n            foreach (var ch in people.Where(ch => ch.Realm == realm && ch.RealmPoints > 0).OrderByDescending(ch => ch.RealmPoints).Take(10))\n                h.Append($\"<tr><td>{place++}</td><td>{E(ch.Name)}{Who(ch)}</td><td class=\\\"muted\\\">{E(ch.ClassName)}</td><td>{RealmRank(ch.RealmPoints)}</td></tr>\");\n            h.Append(\"</table></div>\");\n        }\n        h.Append(\"</div></section>\");\n\n        // Kills.\n        void KillTable(string title, string note, IEnumerable<Character> rows)\n        {\n            h.Append($\"<section><h2>{title}</h2><p class=\\\"muted\\\">{note}</p>\");\n            h.Append(\"<table><tr><th>#</th><th>Name</th><th>Class</th><th>Realm</th><th class=\\\"num\\\">Kills</th><th class=\\\"num\\\">Deaths</th><th class=\\\"num\\\">K/D</th></tr>\");\n            int place = 1;\n            foreach (var ch in rows)\n                h.Append($\"<tr><td>{place++}</td><td>{E(ch.Name)}{Who(ch)}</td><td>{E(ch.ClassName)}</td><td>{Realm(ch.Realm)}</td>\" +\n                         $\"<td class=\\\"num\\\">{K(ch):N0}</td><td class=\\\"num\\\">{D(ch):N0}</td><td class=\\\"num\\\">{Ratio(ch)}</td></tr>\");\n            h.Append(\"</table></section>\");\n        }\n        KillTable(\"Deadliest in the Frontier\", \"Killing blows on enemies of the other realms.\",\n            people.Where(ch => K(ch) > 0).OrderByDescending(K).ThenBy(ch => ch.Name).Take(25));\n        KillTable(\"Best Kill/Death Ratio\", \"At least 20 kills.\",\n            people.Where(ch => K(ch) >= 20).OrderByDescending(ch => K(ch) / (double)Math.Max(1, D(ch))).ThenBy(ch => ch.Name).Take(15));\n\n        // Best three of each class.\n        h.Append(\"<section><h2>Best of Each Class</h2><table><tr><th>Class</th><th>Realm</th><th>1st</th><th>2nd</th><th>3rd</th></tr>\");\n        foreach (var group in people.Where(ch => ch.RealmPoints > 0 && ch.ClassName.Length > 0)\n                     .GroupBy(ch => (ch.Realm, ch.ClassName)).OrderBy(g => g.Key.Realm).ThenBy(g => g.Key.ClassName))\n        {\n            var best = group.OrderByDescending(ch => ch.RealmPoints).Take(3).ToList();\n            h.Append($\"<tr><td>{E(group.Key.ClassName)}</td><td>{Realm(group.Key.Realm)}</td>\");\n            for (int i = 0; i < 3; i++)\n                h.Append(i < best.Count ? $\"<td>{E(best[i].Name)} <span class=\\\"muted\\\">{RealmRank(best[i].RealmPoints)}</span></td>\" : \"<td></td>\");\n            h.Append(\"</tr>\");\n        }\n        h.Append(\"</table></section>\");\n\n        // Guilds by the realm points and kills of their members.\n        var guilds = people.Where(ch => ch.Guild.Length > 0).GroupBy(ch => (ch.Guild, ch.Realm))\n            .Select(g => (g.Key.Guild, g.Key.Realm, Members: g.Count(), Points: g.Sum(ch => ch.RealmPoints), Kills: g.Sum(K)))\n            .Where(g => g.Members >= 3).OrderByDescending(g => g.Points).Take(20).ToList();\n        h.Append(\"<section><h2>Guilds at War</h2><p class=\\\"muted\\\">The realm points and kills of their members.</p>\");\n        h.Append(\"<table><tr><th>#</th><th>Guild</th><th>Realm</th><th class=\\\"num\\\">Members</th><th class=\\\"num\\\">Realm points</th><th class=\\\"num\\\">Kills</th></tr>\");\n        int rank = 1;\n        foreach (var g in guilds)\n            h.Append($\"<tr><td>{rank++}</td><td>{E(g.Guild)}</td><td>{Realm(g.Realm)}</td><td class=\\\"num\\\">{g.Members:N0}</td>\" +\n                     $\"<td class=\\\"num\\\">{g.Points:N0}</td><td class=\\\"num\\\">{g.Kills:N0}</td></tr>\");\n        h.Append(\"</table></section>\");\n\n        // The realms.\n        h.Append(\"<section><h2>The Realms at War</h2><table><tr><th>Realm</th><th class=\\\"num\\\">Realm points</th><th class=\\\"num\\\">Kills</th><th class=\\\"num\\\">Deaths</th></tr>\");\n        for (int realm = 1; realm <= 3; realm++)\n        {\n            var mine = people.Where(ch => ch.Realm == realm).ToList();\n            h.Append($\"<tr><td>{Realm(realm)}</td><td class=\\\"num\\\">{mine.Sum(ch => ch.RealmPoints):N0}</td>\" +\n                     $\"<td class=\\\"num\\\">{mine.Sum(K):N0}</td><td class=\\\"num\\\">{mine.Sum(D):N0}</td></tr>\");\n        }\n        h.Append(\"</table></section>\");\n        return h.ToString();\n    }\n\n")],
    "DAoCLivingServer.Launcher/SocialExpansionSettings.cs": [
        ("    public bool PopulationRetire { get; init; } = true;\n", "    public bool PopulationRetire { get; init; } = true;\n    /// <summary>patch: the world goes on while the server is off (offline_time), and how much an hour of it is worth (offline_time_speed, percent).</summary>\n    public bool OfflineTime { get; init; } = true;\n    public int OfflineTimeSpeed { get; init; } = 100;\n"),
        ("        (\"population_retire\", \"bots\", ", "        (\"offline_time\", \"bots\", \"The world goes on while the server is off: at start the time since the last run (up to 30 days) is worked out hour by hour with the bots' own playing hours: realm points, kills and deaths, keeps taken, raid bosses and coin. Your own characters never change.\"),\n        (\"offline_time_speed\", \"bots\", \"How much an hour with the server off is worth, in percent of an hour with it on.\"),\n        (\"population_retire\", \"bots\", "),
        ("        [\"population_retire\"] = Bool(PopulationRetire),\n", "        [\"population_retire\"] = Bool(PopulationRetire),\n        [\"offline_time\"] = Bool(OfflineTime),\n        [\"offline_time_speed\"] = OfflineTimeSpeed.ToString(CultureInfo.InvariantCulture),\n"),
        ("            PopulationRetire = ReadBool(\"population_retire\", d.PopulationRetire),\n", "            PopulationRetire = ReadBool(\"population_retire\", d.PopulationRetire),\n            OfflineTime = ReadBool(\"offline_time\", d.OfflineTime),\n            OfflineTimeSpeed = ReadCraftingInt(\"offline_time_speed\", d.OfflineTimeSpeed, 0, 300),\n"),
        ("ScheduleModes = [\"off\", \"session\", \"clock\"];", "ScheduleModes = [\"off\", \"session\", \"clock\", \"shifts\"]; // shifts: patch"),
        ("is not off, session or clock, so the server reads it as off.", "is not off, session, clock or shifts, so the server reads it as off."),
        ("        PopulationNewcomers = false, PopulationRetire = false,\n    };", "        PopulationNewcomers = false, PopulationRetire = false, OfflineTime = false,\n    };"),
        ("                            !PopulationNewcomers && !PopulationRetire &&\n", "                            !PopulationNewcomers && !PopulationRetire && !OfflineTime &&\n"),
    ],
    "DAoCLivingServer.Launcher/LauncherSettingsCatalog.cs": [
        ("\"away, timed from server start. Real clock: your PC's hour and weekday, busiest 7\u201311 pm and weekends, quiet overnight.\",\n            [(\"off\", \"Off (all online)\"), (\"session\", \"Session\"), (\"clock\", \"Real clock\")],\n            s => s.ScheduleMode, (s, v) => s with { ScheduleMode = v }) with { Essential = true },\n", "\"away, timed from server start. Real clock: your PC's hour and weekday, busiest 7\u201311 pm and weekends, quiet overnight. \" +\n            \"Shifts: every bot has its own playing hours, so different bots come on through the day and night; the busiest hours are the same.\",\n            [(\"off\", \"Off (all online)\"), (\"session\", \"Session\"), (\"clock\", \"Real clock\"), (\"shifts\", \"Shifts\")],\n            s => s.ScheduleMode, (s, v) => s with { ScheduleMode = v }) with { Essential = true },\n        T(\"offline_time\", \"pop\", \"World goes on while the server is off\", \"Bots keep playing while your PC is off.\",\n            \"At startup the server works out the time since it last ran (up to 30 days), hour by hour, with the bots that would have been \" +\n            \"playing: realm points, kills and deaths, keeps taken, raid bosses and coin. Your own characters never change.\",\n            s => s.OfflineTime, (s, v) => s with { OfflineTime = v }) with { Essential = true },\n        C(\"offline_time_speed\", \"pop\", \"Offline time speed\", \"How much an hour with the server off is worth.\",\n            \"Compared with an hour with the server on. 50%: bots move ahead at half speed while the server is off.\",\n            [(\"25\", \"25%\"), (\"50\", \"50%\"), (\"75\", \"75%\"), (\"100\", \"100%\"), (\"150\", \"150%\"), (\"200\", \"200%\")],\n            s => s.OfflineTimeSpeed.ToString(CultureInfo.InvariantCulture), (s, v) => s with { OfflineTimeSpeed = I(v) }),\n"),
    ],
    "DAoCLivingServer.Launcher/SettingsControl.cs": [
        ("            \"session\" => \" Bot schedule: sessions.\",\n", "            \"session\" => \" Bot schedule: sessions.\",\n            \"shifts\" => \" Bot schedule: shifts.\",\n"),
    ],
}

if len(sys.argv) < 2:
    sys.exit(__doc__)
ROOT = os.path.abspath(sys.argv[1])
APPLY = "--apply" in sys.argv
out = {}
for rel, edits in EDITS.items():
    path = os.path.join(ROOT, rel)
    if not os.path.exists(path):
        sys.exit("ERROR: file not found: " + path)
    raw = open(path, "rb").read()
    bom = raw.startswith(b"\xef\xbb\xbf")
    text = raw.decode("utf-8-sig")
    crlf = "\r\n" in text
    text = text.replace("\r\n", "\n")
    for old, new in edits:
        if new in text:
            continue
        if text.count(old) != 1:
            sys.exit(f"ERROR: the place to change in {rel} was not found (or is not unique). Nothing changed.")
        text = text.replace(old, new)
    if crlf:
        text = text.replace("\n", "\r\n")
    out[path] = (b"\xef\xbb\xbf" if bom else b"") + text.encode("utf-8")
if not APPLY:
    print("Dry run OK: the Herald patch applies. Add --apply.")
    sys.exit(0)
for path, data in out.items():
    open(path, "wb").write(data)
print("Herald: patch applied.")

# The new look of the launcher: whole files from launcher-src, beside this script, put over the sources just patched. Only when
# every file is the one they were made from; otherwise the launcher is built with the usual look.
import hashlib, json
SRC = os.path.join(os.path.dirname(os.path.abspath(__file__)), "launcher-src")
if os.path.exists(os.path.join(SRC, "manifest.json")):
    def digest(path):
        data = open(path, "rb").read().replace(b"\r\n", b"\n")
        return hashlib.sha256(data[3:] if data.startswith(b"\xef\xbb\xbf") else data).hexdigest()
    manifest = json.load(open(os.path.join(SRC, "manifest.json"), encoding="utf-8"))
    wrong = []
    for rel, old in manifest.items():
        target, new = os.path.join(ROOT, rel), os.path.join(SRC, os.path.basename(rel))
        now = digest(target) if os.path.exists(target) else None
        if not os.path.exists(new) or now != old and now != digest(new):
            wrong.append(rel)
    if wrong:
        print("Launcher: new look skipped, these files are not the expected ones: " + ", ".join(wrong))
    else:
        for rel in manifest:
            open(os.path.join(ROOT, rel), "wb").write(open(os.path.join(SRC, os.path.basename(rel)), "rb").read())
        print(f"Launcher: new look applied ({len(manifest)} files).")
