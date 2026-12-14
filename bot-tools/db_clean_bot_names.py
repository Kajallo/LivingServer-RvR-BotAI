"""
Renames bots with digits or xX in their name (Stabba4, Hellskull2000, XxFirexX...) to names fitting their realm and
gender, in the style of the game's "lore" names (Berismund, Gisenalora, Eiriksten...).

Usage:  python db_clean_bot_names.py <runtime\\data folder>            (dry run: shows what would change)
        python db_clean_bot_names.py <runtime\\data folder> --apply    (apply, after a backup)

SERVER STOPPED. Changes the name in offline_world_bots and wherever the name is used as a reference
(offline_bot_milestones.Name, offline_bot_bonds.OtherName, offline_bot_nemesis.KillerName).
"""
import os, re, shutil, sqlite3, sys, random

if len(sys.argv) < 2:
    sys.exit(__doc__)
DATA = os.path.abspath(sys.argv[1])
APPLY = "--apply" in sys.argv
DB = os.path.join(DATA, "opendaoc.sqlite3.db")

PARTS = {
    (1, 0): (["Ald", "Ber", "Ced", "Ed", "Gar", "God", "Har", "Leof", "Os", "Ran", "Ren", "Thed", "Wil"],
             ["", "a", "e", "en", "er", "i", "o"],
             ["bert", "ric", "win", "mund", "ward", "frey", "ren", "well", "red", "helm"]),
    (1, 1): (["Ada", "Ael", "Ela", "Eve", "Gis", "Isa", "Lina", "Mara", "Ros", "Ser", "Thea", "Ys"],
             ["", "a", "e", "el", "en", "i", "o"],
             ["bel", "beth", "lyn", "wen", "ette", "ine", "ora", "elle", "ith", "anne"]),
    (2, 0): (["Arn", "Bjorn", "Dag", "Egil", "Eirik", "Finn", "Gorm", "Hald", "Ivar", "Knut", "Rag", "Sig", "Tor", "Ulf"],
             ["", "a", "e", "ge", "i", "un"],
             ["ar", "bjorn", "brand", "grim", "mund", "rik", "sten", "ulf", "vald", "var"]),
    (2, 1): (["Astr", "Bry", "Dag", "Eir", "Fre", "Gud", "Hild", "Ing", "Kara", "Liv", "Rag", "Sig", "Siv", "Yr"],
             ["", "a", "e", "i", "un"],
             ["a", "dis", "frid", "gerd", "hild", "run", "rid", "veig", "borg", "ny"]),
    (3, 0): (["Aed", "Bran", "Cael", "Ciar", "Con", "Dair", "Eog", "Ferg", "Lorc", "Nial", "Ois", "Rian", "Tad"],
             ["", "a", "e", "el", "in", "o"],
             ["an", "dan", "gan", "gus", "lan", "nan", "ren", "ric", "ron", "van"]),
    (3, 1): (["Aine", "Bria", "Cao", "Deir", "Eil", "Fia", "Mae", "Muir", "Nia", "Orla", "Rois", "Sao", "Una"],
             ["", "a", "e", "el", "in", "ri"],
             ["a", "bhe", "dra", "la", "lin", "na", "ra", "rin", "se", "wen"]),
}
BRIDGES = {1: ["", "al", "en", "is", "or"], 2: ["", "ar", "en", "ild", "un"], 3: ["", "ae", "el", "in", "or"]}
BAD = re.compile(r"\d|^x[A-Z]|^X[A-Za-z].*X$|xX|Xx")


def normalize(name):
    name = name.replace("aa", "a").replace("ee", "e").replace("ii", "i").replace("AA", "A")
    return name[0].upper() + name[1:].lower()


def new_name(realm, gender, taken, rnd):
    starts, middles, ends = PARTS[(realm, 1 if gender == 2 else 0)]  # eGender: 1 male, 2 female
    for _ in range(5000):
        n = normalize(rnd.choice(starts) + rnd.choice(middles) + rnd.choice(BRIDGES[realm]) + rnd.choice(ends))
        if 3 <= len(n) <= 18 and n.lower() not in taken:
            taken.add(n.lower())
            return n
    raise SystemExit("no free name found")


if not os.path.exists(DB):
    sys.exit("database not found: " + DB)
wal = DB + "-wal"
if os.path.exists(wal) and os.path.getsize(wal) > 0:
    sys.exit("the -wal file is not empty: the server is running or did not close cleanly. Stop it and run again.")

con = sqlite3.connect(DB)
taken = {r[0].lower() for r in con.execute("SELECT Name FROM offline_world_bots WHERE Name IS NOT NULL")}
taken |= {r[0].lower() for r in con.execute("SELECT Name FROM DOLCharacters WHERE Name IS NOT NULL")}
rows = con.execute("SELECT BotId, Name, Realm, Gender FROM offline_world_bots WHERE COALESCE(IsRetired,0)=0").fetchall()
bad = [r for r in rows if r[1] and BAD.search(r[1]) and r[2] in (1, 2, 3)]
rnd = random.Random()
plan = [(bot_id, old, new_name(realm, gender, taken, rnd)) for bot_id, old, realm, gender in bad]
for _, old, new in plan:
    print(f"{old} -> {new}")
print(f"\n{len(plan)} bots to rename.")
if not APPLY:
    print("Dry run only. Use --apply (server stopped).")
    sys.exit(0)

con.close()
backup = DB + ".backup-before-rename"
if not os.path.exists(backup):
    shutil.copy2(DB, backup)
    print("backup:", backup)
con = sqlite3.connect(DB)
with con:
    for bot_id, old, new in plan:
        con.execute("UPDATE offline_world_bots SET Name=? WHERE BotId=?", (new, bot_id))
        con.execute("UPDATE offline_bot_milestones SET Name=? WHERE Name=?", (new, old))
        con.execute("UPDATE offline_bot_bonds SET OtherName=? WHERE OtherName=?", (new, old))
        con.execute("UPDATE offline_bot_nemesis SET KillerName=? WHERE KillerName=?", (new, old))
con.close()
print("Done.")
