using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using DAoCLivingServer.Shared;

namespace DAoCLivingServer.Launcher;

/// <summary>A guild planned for the new world. Hours empty: chosen when the world is created.</summary>
internal sealed class SetupGuild
{
    public string Name { get; set; } = "";
    public int Realm { get; set; } = 1;
    /// <summary>gank, big, medium or small (<see cref="WorldSetup.Kinds"/>).</summary>
    public string Kind { get; set; } = "small";
    public int Size { get; set; } = 12;
    /// <summary>First and last hour of play, 0 to 23, or both -1 for automatic.</summary>
    public int From { get; set; } = -1;
    public int To { get; set; } = -1;
}

/// <summary>A bot planned for the new world.</summary>
internal sealed class SetupBot
{
    public string Name { get; set; } = "";
    public int Realm { get; set; } = 1;
    public int Gender { get; set; } = 1;
    public int ClassId { get; set; }
    public int RaceId { get; set; }
    /// <summary>The id of one of the class's builds (EraBuildCatalog); empty: chosen when the world is created.</summary>
    public string Build { get; set; } = "";
    /// <summary>The guild's name, or empty.</summary>
    public string Guild { get; set; } = "";
    /// <summary>newbie, casual, nerd or pro; empty: by the shares in Settings.</summary>
    public string Style { get; set; } = "";
    /// <summary>Written or changed by a person: "Fill the rest" and "Clear generated" never touch it.</summary>
    public bool Mine { get; set; }
}

/// <summary>
/// The guilds and bots of a world that does not exist yet (owner 2026-12-28): edited here, kept in runtime\data\world-setup.json and read when
/// the world is created. It never touches the running world's database.
/// </summary>
internal sealed class WorldSetup
{
    internal const string FileName = "world-setup.json";
    internal const int MaxPerRealm = 1500, MaxGuildName = 30;
    internal static readonly (string Id, string Label, int Size, int Min, int Max)[] Kinds =
        [("gank", "Gank (8)", 8, 8, 8), ("big", "Large", 70, 50, 120), ("medium", "Medium", 32, 20, 49), ("small", "Small", 14, 3, 19)];
    internal static readonly (string Id, string Label)[] Styles = [("", "Automatic"), ("newbie", "Newbie"), ("casual", "Casual"), ("nerd", "Nerd"), ("pro", "Pro")];

    public int Version { get; set; } = 1;
    public int BotsPerRealm { get; set; } = 1000;
    public List<SetupGuild> Guilds { get; set; } = [];
    public List<SetupBot> Bots { get; set; } = [];

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    internal static WorldSetup Parse(string json)
    {
        WorldSetup setup = JsonSerializer.Deserialize<WorldSetup>(json, Json) ?? new WorldSetup();
        if (setup.Version != 1) throw new InvalidDataException("This world setup comes from a newer launcher.");
        setup.Guilds ??= [];
        setup.Bots ??= [];
        setup.Guilds.RemoveAll(g => g == null || g.Realm is < 1 or > 3);
        setup.Bots.RemoveAll(b => b == null || b.Realm is < 1 or > 3);
        foreach (SetupGuild g in setup.Guilds)
        {
            g.Name = (g.Name ?? "").Trim();
            if (Array.FindIndex(Kinds, k => k.Id == g.Kind) < 0) g.Kind = "small";
            g.Size = Math.Clamp(g.Size, Kind(g.Kind).Min, Kind(g.Kind).Max);
            if (g.From is < 0 or > 23 || g.To is < 0 or > 23) g.From = g.To = -1;
        }
        foreach (SetupBot b in setup.Bots)
        {
            (b.Name, b.Guild, b.Build, b.Style) = ((b.Name ?? "").Trim(), (b.Guild ?? "").Trim(), b.Build ?? "", b.Style ?? "");
            if (Array.FindIndex(Styles, s => s.Id == b.Style) < 0) b.Style = "";
        }
        setup.BotsPerRealm = Math.Clamp(setup.BotsPerRealm, 50, MaxPerRealm);
        return setup;
    }

    internal string ToJson() => JsonSerializer.Serialize(this, Json);

    internal static WorldSetup Load(string file) => File.Exists(file) ? Parse(File.ReadAllText(file)) : new WorldSetup();

    internal void Save(string file)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        string part = file + ".tmp";
        File.WriteAllText(part, ToJson(), new UTF8Encoding(false));
        if (File.Exists(file)) File.Replace(part, file, file + ".bak"); else File.Move(part, file);
    }

    internal static (string Id, string Label, int Size, int Min, int Max) Kind(string id) => Kinds.FirstOrDefault(k => k.Id == id) is { Id: not null } k ? k : Kinds[3];
    internal static string RealmName(int realm) => realm switch { 1 => "Albion", 2 => "Midgard", 3 => "Hibernia", _ => "" };
    internal static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    internal SetupGuild? Guild(string name) => name.Length == 0 ? null : Guilds.FirstOrDefault(g => Same(g.Name, name));

    /// <summary>A name as the game writes it: first letter capital, the rest as typed.</summary>
    internal static string NiceName(string name) => name.Trim() is { Length: > 0 } n ? char.ToUpperInvariant(n[0]) + n[1..] : "";

    // ---- what is wrong

    internal static string? NameProblem(string name) =>
        name.Length == 0 ? "It has no name." : name.Length is < 3 or > 20 ? "The name must have 3 to 20 letters." :
        !name.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z') ? "The name can only have letters, without accents." : null;

    internal static string? GuildNameProblem(string name) =>
        name.Length == 0 ? "It has no name." : name.Length is < 3 or > MaxGuildName ? $"The name must have 3 to {MaxGuildName} characters." :
        !name.All(c => c is >= 'a' and <= 'z' or >= 'A' and <= 'Z' or ' ' or '\'' or '-') ? "The name can only have letters, spaces, ' and -." : null;

    /// <summary>Every problem of the plan, by the guild or bot that has it. Nothing here stops the editing: it is shown.</summary>
    internal Dictionary<object, string> Problems()
    {
        var found = new Dictionary<object, string>(ReferenceEqualityComparer.Instance);
        var members = Bots.Where(b => b.Guild.Length > 0).GroupBy(b => b.Guild, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
        var guilds = new Dictionary<string, SetupGuild>(StringComparer.OrdinalIgnoreCase);
        foreach (SetupGuild g in Guilds)
        {
            if (GuildNameProblem(g.Name) is { } bad) found[g] = bad;
            else if (!guilds.TryAdd(g.Name, g)) found[g] = "Another guild has the same name.";
            else if (members.GetValueOrDefault(g.Name) is var n && n > g.Size) found[g] = $"It has {n} bots for {g.Size} places.";
        }
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (SetupBot b in Bots)
        {
            SetupGuild? guild = b.Guild.Length > 0 ? guilds.GetValueOrDefault(b.Guild) : null;
            if (NameProblem(b.Name) is { } bad) found[b] = bad;
            else if (!names.Add(b.Name)) found[b] = "Another bot has the same name.";
            else if (WorldSetupRules.Class(b.Realm, b.ClassId) is not { } c) found[b] = "This realm does not have that class.";
            else if (!c.Races.Any(r => r.Id == b.RaceId)) found[b] = $"This race cannot be {Article(c.ClassName)}.";
            else if (b.Build.Length > 0 && EraBuildCatalog.Default.GetBuild(b.Build) is var build && (build == null || build.ClassName != c.ClassName)) found[b] = "That spec belongs to another class.";
            else if (b.Guild.Length > 0 && guild == null) found[b] = $"The guild {b.Guild} is not in the list.";
            else if (guild != null && guild.Realm != b.Realm) found[b] = $"{guild.Name} is a guild of {RealmName(guild.Realm)}.";
        }
        return found;
    }

    private static string Article(string word) => ("AEIOU".Contains(word[0]) ? "an " : "a ") + word;

    // ---- edits that keep the plan together

    internal void RenameGuild(SetupGuild guild, string name)
    {
        string old = guild.Name;
        guild.Name = name;
        if (old.Length == 0 || Guilds.Any(g => g != guild && Same(g.Name, old))) return;
        foreach (SetupBot b in Bots) if (Same(b.Guild, old)) b.Guild = name;
    }

    /// <summary>The guild goes; its generated bots go with it, the person's own bots stay without a guild.</summary>
    internal void RemoveGuild(SetupGuild guild)
    {
        Guilds.Remove(guild);
        if (guild.Name.Length == 0 || Guild(guild.Name) != null) return;
        Bots.RemoveAll(b => !b.Mine && Same(b.Guild, guild.Name));
        foreach (SetupBot b in Bots) if (Same(b.Guild, guild.Name)) b.Guild = "";
    }

    /// <summary>A class, race and spec that go together after a change of realm or class.</summary>
    internal static void Settle(SetupBot bot, Random random)
    {
        var classes = WorldSetupRules.Classes(bot.Realm);
        if (WorldSetupRules.Class(bot.Realm, bot.ClassId) is not { } choice)
            bot.ClassId = (choice = classes[random.Next(classes.Count)]).ClassId;
        if (!choice.Races.Any(r => r.Id == bot.RaceId))
            bot.RaceId = choice.Races[random.Next(choice.Races.Length)].Id;
        if (bot.Build.Length > 0 && EraBuildCatalog.Default.GetBuild(bot.Build)?.ClassName != choice.ClassName)
            bot.Build = "";
    }

    // ---- fill the rest

    /// <summary>
    /// Completes the plan up to <see cref="BotsPerRealm"/>: with no guild in a realm it first plans the realm's guilds (20 gank, 2 large, 8 medium,
    /// 20 small for 1,000 bots), then fills every guild and leaves the others without one. What is already there stays as it is.
    /// </summary>
    internal int Fill(Random random, Func<string, bool>? rejected = null)
    {
        int before = Bots.Count;
        var names = new HashSet<string>(Bots.Select(b => b.Name), StringComparer.OrdinalIgnoreCase);
        var guildNames = new HashSet<string>(Guilds.Select(g => g.Name), StringComparer.OrdinalIgnoreCase);
        for (int realm = 1; realm <= 3; realm++)
        {
            if (Guilds.All(g => g.Realm != realm))
                PlanGuilds(realm, guildNames, random);
            int left = BotsPerRealm - Bots.Count(b => b.Realm == realm), setup = 0;
            // in a full realm a guild's free place goes to a generated bot without a guild
            bool Room()
            {
                if (left > 0) return true;
                int spare = Bots.FindLastIndex(b => !b.Mine && b.Realm == realm && b.Guild.Length == 0);
                if (spare < 0) return false;
                names.Remove(Bots[spare].Name);
                Bots.RemoveAt(spare);
                left++;
                return true;
            }
            for (int spare; left < 0 && (spare = Bots.FindLastIndex(b => !b.Mine && b.Realm == realm && b.Guild.Length == 0)) >= 0; left++)
                Bots.RemoveAt(spare); // a list was pasted in a full realm: the generated ones make room
            foreach (SetupGuild guild in Guilds.Where(g => g.Realm == realm && g.Name.Length > 0).OrderBy(g => Array.FindIndex(Kinds, k => k.Id == g.Kind)).ToList())
            {
                List<SetupBot> members = Bots.Where(b => b.Realm == realm && Same(b.Guild, guild.Name)).ToList();
                if (guild.Kind == "gank")
                {
                    // the members already there take their place in the setup, the free places are filled
                    var places = WorldSetupRules.GankSetups(realm)[setup++ % 3].ToList();
                    foreach (SetupBot b in members)
                    {
                        int at = places.FindIndex(p => p.ClassId == b.ClassId && p.Build == b.Build);
                        if (at < 0) at = places.FindIndex(p => p.ClassId == b.ClassId);
                        if (at < 0) at = places.Count - 1;
                        if (at >= 0) places.RemoveAt(at);
                    }
                    foreach (var (classId, build) in places.Take(Math.Max(0, guild.Size - members.Count)))
                    {
                        if (!Room()) break;
                        Bots.Add(NewBot(realm, guild.Name, classId, build, names, random, rejected));
                        left--;
                    }
                    continue;
                }
                for (int n = members.Count; n < guild.Size && Room(); n++, left--)
                    Bots.Add(NewBot(realm, guild.Name, 0, "", names, random, rejected));
            }
            for (; left > 0; left--)
                Bots.Add(NewBot(realm, "", 0, "", names, random, rejected));
        }
        return Bots.Count - before;
    }

    private void PlanGuilds(int realm, HashSet<string> names, Random random)
    {
        // the shares agreed for 1,000 bots; at least one of each
        foreach (var (kind, count, low, high) in new[] { ("gank", 20, 8, 8), ("big", 2, 60, 80), ("medium", 8, 25, 40), ("small", 20, 8, 19) })
            for (int i = 0, n = Math.Max(1, (int)Math.Round(count * BotsPerRealm / 1000.0)); i < n; i++)
                Guilds.Add(new SetupGuild { Name = WorldSetupRules.GuildName(realm, names, random), Realm = realm, Kind = kind, Size = random.Next(low, high + 1) });
    }

    internal static SetupBot NewBot(int realm, string guild, int classId, string build, HashSet<string> names, Random random, Func<string, bool>? rejected)
    {
        BotCharacterGenerator.Identity who = BotCharacterGenerator.Generate(realm, names, true, name => NameProblem(name) != null || rejected?.Invoke(name) == true);
        var bot = new SetupBot { Name = who.Name, Realm = realm, Gender = who.Gender, ClassId = classId > 0 ? classId : who.ClassId, RaceId = who.RaceId, Build = build, Guild = guild };
        Settle(bot, random);
        if (bot.Build.Length == 0 && WorldSetupRules.Class(realm, bot.ClassId) is { } c)
            bot.Build = EraBuildCatalog.Default.DrawBuild(c.ClassName, (ulong)random.NextInt64())?.Id ?? "";
        return bot;
    }

    /// <summary>Takes away what "Fill the rest" made; the bots of the person and the guilds stay.</summary>
    internal int ClearGenerated() => Bots.RemoveAll(b => !b.Mine);

    // ---- a pasted list

    internal sealed record Pasted(string Name, int Realm, int ClassId, int RaceId);

    /// <summary>
    /// Reads players from text copied from a page or a sheet: on each line a name with, when there are, class and race; also one cell per line. The
    /// rest (levels, ranks, points, titles) is passed over. Without any class or race in the text, every line of one word is a name.
    /// </summary>
    internal static List<Pasted> ReadPaste(string text)
    {
        var found = new List<Pasted>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var single = new List<string>();
        string pending = "";
        int pendingRace = 0;
        bool anyClass = false;
        void Add(string name, int realm, int classId, int race)
        {
            name = NiceName(name);
            if (NameProblem(name) == null && seen.Add(name)) found.Add(new Pasted(name, realm, classId, race));
        }
        foreach (string raw in text.Split('\n'))
        {
            string[] words = Regex.Split(raw.Trim(), @"[\s,;|/()\[\]]+").Where(w => w.Length > 0).ToArray();
            if (words.Length == 0) continue;
            (int Realm, BotCharacterGenerator.Choice Choice)? cls = null;
            int race = 0;
            string name = "";
            foreach (string word in words)
            {
                if (cls == null && WorldSetupRules.ClassByName(word) is { } c) cls = c;
                else if (race == 0 && WorldSetupRules.RaceByName(word) is var r and > 0) race = r;
                else if (name.Length == 0 && cls == null && NameProblem(word) == null && !WorldSetupRules.Heading(word)) name = word;
            }
            if (cls is { } known)
            {
                anyClass = true;
                Add(name.Length > 0 ? name : pending, known.Realm, known.Choice.ClassId, race > 0 ? race : pendingRace);
                (pending, pendingRace) = ("", 0);
            }
            else
            {
                if (race > 0) pendingRace = race;
                if (name.Length > 0 && words.Length <= 3 && (words.Length == 1 || race > 0 || pending.Length == 0)) pending = name;
                if (words.Length == 1 && name.Length > 0) single.Add(name);
            }
        }
        if (!anyClass)
            foreach (string name in single) Add(name, 0, 0, 0);
        return found;
    }

    /// <summary>Puts a pasted list in a guild (made if new). A name already in the plan is updated, not doubled.</summary>
    internal (int Added, int Updated, int OtherRealm) AddPasted(IReadOnlyList<Pasted> players, int realm, string guild, string kind, Random random)
    {
        int added = 0, updated = 0, other = 0;
        foreach (Pasted p in players)
        {
            if (p.Realm != 0 && p.Realm != realm) { other++; continue; }
            SetupBot? bot = Bots.FirstOrDefault(b => Same(b.Name, p.Name));
            if (bot == null) { Bots.Add(bot = new SetupBot { Name = p.Name, Gender = random.Next(100) < 30 ? 2 : 1 }); added++; }
            else updated++;
            bot.Realm = realm;
            bot.Mine = true;
            bot.Guild = guild;
            if (p.ClassId > 0) bot.ClassId = p.ClassId;
            else if (WorldSetupRules.Class(realm, bot.ClassId) == null) bot.ClassId = BotCharacterGenerator.DrawClass(realm, true, random).ClassId;
            if (p.RaceId > 0) bot.RaceId = p.RaceId;
            Settle(bot, random);
        }
        if (guild.Length > 0 && added + updated > 0)
        {
            int members = Bots.Count(b => Same(b.Guild, guild));
            SetupGuild? here = Guild(guild);
            if (here == null) Guilds.Add(here = new SetupGuild { Name = guild, Realm = realm, Kind = kind, Size = Kind(kind).Size });
            // a real guild bigger than planned moves up to the kind it fits
            if (members > here.Size)
            {
                if (members > Kind(here.Kind).Max) here.Kind = members <= Kind("small").Max ? "small" : members <= Kind("medium").Max ? "medium" : "big";
                here.Size = Math.Clamp(members, Kind(here.Kind).Min, Kind(here.Kind).Max);
            }
        }
        return (added, updated, other);
    }

    // ---- a sheet

    private static readonly string[] Columns = ["Name", "Realm", "Class", "Race", "Gender", "Spec", "Guild", "GuildType", "Style"];

    internal string ToCsv()
    {
        static string Q(string v) => v.IndexOfAny([',', '"', '\n', ';']) >= 0 ? "\"" + v.Replace("\"", "\"\"") + "\"" : v;
        var csv = new StringBuilder(string.Join(",", Columns)).Append("\r\n");
        foreach (SetupBot b in Bots)
        {
            BotCharacterGenerator.Choice? c = WorldSetupRules.Class(b.Realm, b.ClassId);
            csv.AppendJoin(',', new[] { b.Name, RealmName(b.Realm), c?.ClassName ?? "", WorldSetupRules.RaceName(b.RaceId), b.Gender == 2 ? "Female" : "Male", b.Build, b.Guild,
                Guild(b.Guild)?.Kind ?? "", b.Style }.Select(Q)).Append("\r\n");
        }
        return csv.ToString();
    }

    /// <summary>Adds the rows of a sheet with a heading row (only Name is needed); returns the added and updated bots and the rows passed over.</summary>
    internal (int Added, int Updated, int Skipped) AddCsv(string text, Random random)
    {
        List<string[]> rows = ReadCsv(text);
        if (rows.Count == 0) return (0, 0, 0);
        int[] at = Columns.Select(c => Array.FindIndex(rows[0], h => Same(h.Trim().Trim('\uFEFF'), c))).ToArray();
        if (at[0] < 0) throw new InvalidDataException("The first row must have the column names, with at least Name and Class: " + string.Join(", ", Columns) + ".");
        int added = 0, updated = 0, skipped = 0;
        foreach (string[] row in rows.Skip(1))
        {
            string Cell(int column) => at[column] >= 0 && at[column] < row.Length ? row[at[column]].Trim() : "";
            string name = NiceName(Cell(0));
            var cls = WorldSetupRules.ClassByName(Cell(2));
            int realm = Cell(1).ToLowerInvariant() switch { "albion" or "1" => 1, "midgard" or "2" => 2, "hibernia" or "3" => 3, _ => cls?.Realm ?? 0 };
            if (NameProblem(name) != null || realm == 0 || cls != null && cls.Value.Realm != realm) { skipped++; continue; }
            SetupBot? bot = Bots.FirstOrDefault(b => Same(b.Name, name));
            if (bot == null) { Bots.Add(bot = new SetupBot { Name = name }); added++; } else updated++;
            bot.Mine = true;
            bot.Realm = realm;
            bot.ClassId = cls?.Choice.ClassId ?? BotCharacterGenerator.DrawClass(realm, true, random).ClassId;
            if (WorldSetupRules.RaceByName(Cell(3)) is var race and > 0) bot.RaceId = race;
            bot.Gender = Cell(4).StartsWith("f", StringComparison.OrdinalIgnoreCase) || Cell(4) == "2" ? 2 : 1;
            bot.Build = Cell(5);
            bot.Style = Styles.Any(s => s.Id == Cell(8).ToLowerInvariant()) ? Cell(8).ToLowerInvariant() : "";
            Settle(bot, random);
            bot.Guild = Cell(6);
            if (bot.Guild.Length == 0) continue;
            string kind = Kinds.Any(k => k.Id == Cell(7).ToLowerInvariant()) ? Cell(7).ToLowerInvariant() : "";
            SetupGuild? guild = Guild(bot.Guild);
            if (guild == null) Guilds.Add(guild = new SetupGuild { Name = bot.Guild, Realm = realm, Kind = kind.Length > 0 ? kind : "small", Size = Kind(kind).Size });
            int members = Bots.Count(b => Same(b.Guild, guild.Name));
            if (members > guild.Size)
            {
                if (members > Kind(guild.Kind).Max && guild.Kind != "gank") guild.Kind = members <= Kind("medium").Max ? "medium" : "big";
                guild.Size = Math.Clamp(members, Kind(guild.Kind).Min, Kind(guild.Kind).Max);
            }
        }
        return (added, updated, skipped);
    }

    private static List<string[]> ReadCsv(string text)
    {
        string first = text.Split('\n')[0];
        char mark = first.Contains('\t') ? '\t' : first.Count(c => c == ';') > first.Count(c => c == ',') ? ';' : ',';
        var rows = new List<string[]>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        void End() { row.Add(cell.ToString()); cell.Clear(); }
        void Line() { End(); if (row.Any(c => c.Trim().Length > 0)) rows.Add(row.ToArray()); row.Clear(); }
        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            if (quoted)
            {
                if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
            }
            else if (c == '"' && cell.Length == 0) quoted = true;
            else if (c == mark) End();
            else if (c == '\n') Line();
            else if (c != '\r') cell.Append(c);
        }
        Line();
        return rows;
    }
}

/// <summary>What the game allows: classes, races and builds; the gank setups and the guild names of the generator.</summary>
internal static class WorldSetupRules
{
    internal static IReadOnlyList<BotCharacterGenerator.Choice> Classes(int realm) => BotCharacterGenerator.ClassChoices(realm);
    internal static BotCharacterGenerator.Choice? Class(int realm, int classId) => realm is < 1 or > 3 ? null : Classes(realm).FirstOrDefault(c => c.ClassId == classId);

    private static readonly Dictionary<string, (int, BotCharacterGenerator.Choice)> ByName =
        new[] { 1, 2, 3 }.SelectMany(r => Classes(r).Select(c => (r, c))).ToDictionary(x => x.c.ClassName, x => (x.r, x.c), StringComparer.OrdinalIgnoreCase);
    private static readonly Dictionary<int, string> Races =
        new[] { 1, 2, 3 }.SelectMany(Classes).SelectMany(c => c.Races).GroupBy(r => r.Id).ToDictionary(g => g.Key, g => g.First().Name);

    internal static (int Realm, BotCharacterGenerator.Choice Choice)? ClassByName(string name) => ByName.TryGetValue(name, out var c) ? c : null;
    internal static int RaceByName(string name) => Races.FirstOrDefault(r => WorldSetup.Same(r.Value, name)).Key;
    internal static string RaceName(int race) => Races.GetValueOrDefault(race, "");

    private static readonly HashSet<string> Headings = new(["name", "class", "race", "level", "rank", "guild", "realm", "player", "players", "character", "characters", "members",
        "title", "points", "albion", "midgard", "hibernia", "vortigern", "last", "update", "updated", "next", "previous", "page", "search", "total", "kills", "deaths", "server", "home"],
        StringComparer.OrdinalIgnoreCase);
    internal static bool Heading(string word) => Headings.Contains(word);

    /// <summary>The owner's three gank setups per realm, with the builds agreed for them.</summary>
    internal static (int ClassId, string Build)[][] GankSetups(int realm) => realm switch
    {
        1 =>
        [
            [(8, "sorcerer-mind-body"), (5, "theurgist-wind-earth"), (6, "cleric-rejuv-enh"), (6, "cleric-enh-rejuv"), (1, "paladin-chants-shld-slash"), (4, "minstrel-inst-thrust"), (13, "cabalist-body-matter"), (2, "armsman-pole-shld-slash")],
            [(8, "sorcerer-mind-body"), (8, "sorcerer-body-mind"), (13, "cabalist-body-matter"), (4, "minstrel-inst-thrust"), (1, "paladin-chants-shld-slash"), (6, "cleric-rejuv-enh"), (6, "cleric-enh-rejuv"), (5, "theurgist-wind-earth")],
            [(8, "sorcerer-mind-body"), (6, "cleric-rejuv-enh"), (6, "cleric-enh-rejuv"), (1, "paladin-chants-shld-slash"), (2, "armsman-pole-shld-slash"), (11, "mercenary-dw-thrust"), (11, "mercenary-dw-slash"), (19, "reaver-flex-shld")],
        ],
        2 =>
        [
            [(26, "healer-pac-mend31"), (26, "healer-mend-aug"), (28, "shaman-aug-cave46"), (30, "bonedancer-supp-dark"), (29, "runemaster-dark-supp26"), (27, "spiritmaster-dark-supp"), (22, "warrior-axe-shld42"), (24, "skald-battle-hammer")],
            [(26, "healer-pac-mend31"), (26, "healer-mend-aug"), (28, "shaman-aug-cave46"), (22, "warrior-sword-shld42"), (32, "savage-h2h-sav"), (31, "berserker-axe-la"), (31, "berserker-hammer-la"), (21, "thane-storm-shld")],
            [(26, "healer-pac-mend31"), (26, "healer-mend-aug"), (28, "shaman-aug-cave46"), (29, "runemaster-dark-supp26"), (22, "warrior-axe-shld42"), (30, "bonedancer-supp-dark"), (31, "berserker-axe-la"), (21, "thane-storm-shld")],
        ],
        _ =>
        [
            [(48, "bard-music-nurt"), (47, "druid-regrow-nurt"), (47, "druid-nurt-regrow"), (44, "hero-lw-shld"), (43, "blademaster-blades-cd"), (43, "blademaster-piercing-cd"), (56, "valewalker-scythe-arb"), (40, "eldritch-light-mana")],
            [(48, "bard-music-nurt"), (47, "druid-regrow-nurt"), (47, "druid-nurt-regrow"), (40, "eldritch-mana-light"), (41, "enchanter-mana-light"), (41, "enchanter-mana-light"), (46, "warden-nurt-regrow"), (44, "hero-lw-shld")],
            [(48, "bard-music-nurt"), (47, "druid-regrow-nurt"), (47, "druid-nurt-regrow"), (44, "hero-lw-shld"), (46, "warden-nurt-regrow"), (45, "champion-lw-valor-blades"), (42, "mentalist-light-mana"), (40, "eldritch-light-mana")],
        ],
    };

    private static readonly string[] Shared = ["Iron", "Silver", "Black", "Crimson", "Golden", "Silent", "Broken", "Forgotten", "Last", "Eternal", "Burning", "Fallen", "Hidden", "Grey", "Wandering", "Restless"];
    private static readonly Dictionary<int, (string[] Places, string[] Groups)> Words = new()
    {
        [1] = (["Camelot", "Cotswold", "Avalon", "Salisbury", "Cornwall", "Lyonesse", "Snowdonia", "Llyn Barfog", "Campacorentin", "Black Mountains"],
            ["Knights", "Order", "Guard", "Company", "Brethren", "Lances", "Watch", "Crusaders", "Sentinels", "Banner", "Templars", "Swords"]),
        [2] = (["Jordheim", "Mularn", "Vanern", "Myrkwood", "Uppland", "Skona", "Gotar", "Raumarik", "Malmohus", "Vasudheim"],
            ["Warband", "Wolves", "Clan", "Shieldwall", "Ravens", "Axes", "Raiders", "Longships", "Hammers", "Berserkers", "Kin", "Horde"]),
        [3] = (["Tir na Nog", "Emain", "Connacht", "Ardee", "Lough Derg", "Bri Leith", "Cursed Forest", "Sheeroe", "Breifine", "Cruachan"],
            ["Grove", "Circle", "Keepers", "Hunt", "Wardens", "Blades", "Thorns", "Fianna", "Harpers", "Oaks", "Spears", "Court"]),
    };

    internal static string GuildName(int realm, HashSet<string> taken, Random random)
    {
        var (places, groups) = Words[realm];
        string group = "", name = "";
        for (int i = 0; i < 4000; i++)
        {
            string place = places[random.Next(places.Length)], word = Shared[random.Next(Shared.Length)];
            group = groups[random.Next(groups.Length)];
            name = random.Next(5) switch { 0 => $"{place} {group}", 1 => $"{group} of {place}", 2 => $"The {word} {group}", 3 => $"{word} {group}", _ => $"{word} {group} of {place}" };
            if (name.Length <= WorldSetup.MaxGuildName && taken.Add(name)) return name;
        }
        throw new InvalidOperationException("No free guild name is left for this realm.");
    }
}
