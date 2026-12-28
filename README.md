# Living Server — RvR Bot AI

A patch for **[Offline DAoC + Living Server v1.2.3](https://github.com/chris4aker/OfflineDAoC-LivingServer)** that rewrites how the bots fight in RvR.

**The focus is the 8v8.** Bot groups of eight play group fights as in patch 1.65: a main assist and a peeler, AE mez on the incoming, interrupts on the healers, setups that push, kite or bomb, and gank guilds with fixed period compositions that fight to the last one. Around them the frontier of 2003 lives on: zergs at the gates of a hot front, stealthers on the roads, soloers picking off stragglers. Every bot plays like a veteran player, with the same rules a player has.

The patch changes **behaviour, skill and the use of spells, styles, buffs and realm abilities**. It never touches the pathing.

> This is an unofficial, independent project. It is not made or supported by the Living Server author.
> Please do not report problems with this patch on the Living Server repository.

> **December 2026: the Living Server repository is not reachable at the moment, so v1.2.3 cannot be downloaded from there.**
> - **You already have v1.2.3 installed:** this patch still works. It includes the sources it needs.
> - **You don't have v1.2.3:** this patch alone is not enough. It contains no game client and no game files.

> **Version 1.0.9 is a work in progress and not fully tested.** The balance of the 8v8 fights is still being tuned.

## What it does

The full list is in **[CHANGELOG.md](CHANGELOG.md)**. In short:

- **8v8 arena.** `/arena start` takes your full guild group against a gank guild of any realm, your own included, with 90 seconds to buff. See [The arena](#the-arena).
- **The opening matters.** Instant interrupts go on the enemy mezzers first.
- **Every bot is a Veteran.** Instant reactions, no deliberate mistakes. Bots notice enemies within 4500 units straight away and groups react together.
- **The population is split into roles, as in 1.65.**
  - **Zergs:** up to 40 bots in several groups with one leader. They muster, then move from gate to gate in the hot front.
  - **Gank guilds:** fixed groups of eight, always the same eight bots with a classic setup, that only go out when all eight are online.
  - **Pick-up eights, small stealth groups and soloers:** they roam for kills.
- **Hot front.** One frontier, picked at random at start-up and rotating every 4 hours, pulls in the sieges and the zergs. The other two frontiers get the gank groups, stealthers and soloers. The player is not told which front is hot.
- **Group fights.**
  - Mezzers keep mezzing.
  - Healers keep their distance and never stack.
  - Casters use QuickCast and crowd control, or sprint away and recast when a melee player reaches them.
  - Tanks peel with Slam, positional styles and snares.
  - Targets are chosen sensibly: finish the nearly dead, don't chase every new arrival.
  - Bots don't fight in waves, and a winning group finishes its kills.
- **Retreats.** Bots compare numbers before engaging. An outnumbered small group or soloer leaves, and keeps running when hit.
- **Stealthers.** They hide the moment they see someone, move at stealth speed, camp the gates, and never attack a full group.
- **Realm abilities.** Each archetype buys realm abilities in an era-correct order (Purge, MoC, IP, BoF, SoS…) and uses the active ones in combat.
- **Sieges.** More sieges at once, attackers commit, and keep doors take double damage so sieges finish.
- **Respawn.** Bots release to their border keep, take the medallion and port back to the fight.
- **Herald.** A new page with every bot and player, guilds, kills, the war and the arena rankings. Double-click `HERALD.cmd` to write it and open it.
- **Launcher.** A new look, the arena results, and a page to prepare the guilds and bots of a new world (creating it is still to come).
- **Pets.** Bots kill the owner, not the pet; pets on the group are mezzed, stunned or rooted.
- **Companions.** Hired companions stay companions: they are called from the healer and never buy their own gear.

## Requirements

- Offline DAoC with **Living Server v1.2.3**, installed and started at least once.
- **Windows 10 or 11.**
- **.NET 10 SDK** and **Python 3**. Step 1 of the tutorial below installs both.

## Install — step by step

The examples below assume Living Server is in `C:\OfflineDAoC-LivingServer-main`. If yours is somewhere else, use your folder instead.

### Step 1 — Install .NET 10 SDK and Python (first time only)

1. **.NET 10 SDK**
   1. Open https://dotnet.microsoft.com/download/dotnet/10.0
   2. Under **SDK**, click the **Windows x64** installer.
   3. Run the downloaded file and click **Install**, then **Close**.
2. **Python 3**
   1. Open https://www.python.org/downloads/ and click **Download Python 3.x**.
   2. Run the downloaded file.
   3. **On the first screen, tick "Add python.exe to PATH"** at the bottom. This matters: without it the scripts cannot be started.
   4. Click **Install Now**, then **Close**.
3. Check that both are installed:
   1. Press **Windows + R**, type `cmd` and press **Enter**. A black window opens.
   2. Type `dotnet --version` and press **Enter**. It must print a number starting with **10**.
   3. Type `python --version` and press **Enter**. It must print **Python 3.something**.
   4. If either command says "is not recognized", restart the PC and try again. If it still fails, reinstall that program; for Python, remember the "Add python.exe to PATH" box.
   5. Close the black window.

### Step 2 — Download this patch

1. On this page, click the green **Code** button near the top, then **Download ZIP**.
2. Open your **Downloads** folder, right-click `LivingServer-RvR-BotAI-main.zip` and choose **Extract All…**, then click **Extract**.
3. Open the extracted folder `LivingServer-RvR-BotAI-main`. Inside it there is a folder named **`bot-tools`**.
4. Copy the `bot-tools` folder: right-click it, then **Copy**.
5. Open your Living Server folder, for example `C:\OfflineDAoC-LivingServer-main`. It is the folder that contains `playable-v0.37c-classic`.
6. Right-click an empty spot and choose **Paste**. If Windows asks about files with the same name (when you update the patch), choose **Replace the files in the destination**.

You should now have `C:\OfflineDAoC-LivingServer-main\bot-tools\INSTALL-RVR-BOTAI.cmd`.

### Step 3 — Install the patch

1. **Stop the server and close the launcher.** In the server window type `exit` and press **Enter**, or close the launcher if it started the server. Wait until no server window is left.
2. Open `C:\OfflineDAoC-LivingServer-main\bot-tools`.
3. Double-click **`INSTALL-RVR-BOTAI.cmd`**.
   - If Windows shows "Windows protected your PC", click **More info**, then **Run anyway**.
4. A black window shows the progress:
   1. It extracts the clean v1.2.3 server and launcher sources, which come with the patch.
   2. It applies the patch.
   3. It builds the server, which takes a few minutes.
   4. It installs the new server and the new launcher.
5. When it prints **DONE** and "You can start the server now", press any key to close the window.
6. Start the launcher and the server as usual.

If something fails, the window says so and **your server is left untouched**. The full log is `bot-tools\install.log`.

What the installer does in detail:
- It extracts the clean v1.2.3 server and launcher sources from `bot-tools\source-1.2.3`.
- It applies the patch and builds `GameServer.dll`.
- It keeps a backup of the original as `GameServer.dll.originale-1.2.3`, then installs the new one.
- It applies the server settings listed below.
- It builds the launcher and replaces `DAoCLivingServer.dll`, with a backup as `DAoCLivingServer.dll.originale-1.2.3`. If the launcher is open it is left as it is: close it and run the install again.

The build needs an internet connection: .NET downloads its libraries from NuGet.

### Step 4 — One-time world setup (recommended)

These scripts turn the bot guilds into gank and zerg guilds and raise the bots' skill. Run them **once**, with the **server and launcher closed**. Each one makes a database backup before it writes anything.

1. Open `C:\OfflineDAoC-LivingServer-main\bot-tools`.
2. Click once on the **address bar** at the top of the window (where the folder path is shown), type `cmd` and press **Enter**. A black window opens, already inside `bot-tools`.
3. Type each line below and press **Enter** after each one. Wait until it prints **Done** before typing the next.

```
python db_split_guilds.py --apply
python db_guild_types.py --apply
python db_rp_pay.py --apply
python db_bot_skill_max.py --apply
```

What each script does:
- `db_split_guilds.py` splits the default bot macro guilds into many smaller ones. Skip it if you already did this.
- `db_guild_types.py` creates 10 gank guilds per realm (fixed groups of eight) and 3 zerg guilds per realm.
- `db_rp_pay.py` makes enemy bots worth realm points again after 30 seconds and keeps the whole population online.
- `db_bot_skill_max.py` raises every bot's skill profile to the maximum.

**Tip:** run any script **without** `--apply`, for example `python db_guild_types.py`, to see what it would change without changing anything.

4. Close the black window and start the server.

## The arena

1. Be in a guild of your own, with a full group: you and seven bots or companions, all members of that guild.
2. Type `/arena start`. Your group and eight members of a gank guild move to a closed field.
3. You have 90 seconds to buff. Nobody can move or attack before the start.
4. The match ends when one side is dead or after 10 minutes, then everyone goes back where they were.

| Command | What it does |
|---|---|
| `/arena start` | against a random gank guild of any realm |
| `/arena start albion` (or `midgard`, `hibernia`) | against a gank guild of that realm |
| `/arena start <guild name>` | against that guild, also with a part of its name |
| `/arena stop` | ends the match |
| `/arena status` | who is still alive |

After a restart give the gank guilds a few minutes to log in.

## Change the population mix (any time)

Double-click **`RVR-SETUP.cmd`** in `bot-tools` with the **server stopped**. It asks four questions (press Enter to keep the value shown):

- gank guilds per realm (fixed 8-man groups; default 10),
- zerg guilds per realm (default 3) and bots per zerg guild (default 50),
- RvR share of the other level 50 bots, in percent (default 55; gank guild members and stealthers always go RvR).

It rebuilds the guilds and the goals, and the installer keeps your RvR share on later updates. More gank guilds and fewer zerg bots mean more clean 8v8s.

### After a Living Server update or a new version of this patch

- **Living Server update or repair:** it replaces `GameServer.dll`. Stop the server and double-click `INSTALL-RVR-BOTAI.cmd` again; step 4 is not needed again.
- **New version of this patch:** repeat steps 2 and 3.

The patch is made for **v1.2.3**. If the code changed, the patcher stops and changes nothing ("text not found").

## Settings applied by the installer

| Setting | Value | Why |
|---|---|---|
| Level 50 bot goals | 55% RvR, 40% PvE groups, 5% solo PvE | gank guilds and stealthers always go to the frontier: about 70% of the level 50 bots in RvR, fewer zergs and more small fights |
| `set_keep_door_toughness` | 200 | keep doors take x2 damage, so sieges finish |
| `of_teleport_interval` | 300 | the frontier teleporter mages port every 5 minutes, as in the old frontiers, so groups leaving a portal keep arrive together and the frontier fills in waves |
| `bot_rvr_sight_size_up` | False | bots decide at once instead of stopping to look |
| `slash_level_target` / `allow_cata_slash_level` | 50 / True | `/level` at the trainer goes to 50 |
| `population_newcomers` / `population_retire` | False / False | no level 1 newcomers and no retirements |
| retired bots | back in play | |
| bot names with digits or "xX" | renamed with lore-style names | |
| bots under 50 | raised to 50 | hired companions excluded |
| bot guild RP | sum of members' RP | |
| crafter share | 15% | |

Use `python db_set_property.py <key> <value>` to change any single setting back.

## Scripts

| File | What it does |
|---|---|
| `INSTALL-RVR-BOTAI.cmd` | Full install: extract, patch, build, install, settings, Herald |
| `bot-rules.txt` | Optional: copy it to `playable-v0.37c-classic\runtime\server` to switch single bot rules off |
| `source-1.2.3` | Clean Living Server v1.2.3 server sources (GPL-3.0), used by the installer |
| `rvr_botai_patch.py` | The code patch (all or nothing; dry run without `--apply`) |
| `herald_rankings_patch.py` | The new launcher: settings, rankings and look (from `launcher-src`) |
| `HERALD.cmd`, `herald_build.py`, `herald_page.html` | Write and open the new Herald page |
| `db_gank_trim.py` | Gank guilds back to their eight members |
| `RVR-SETUP.cmd` | Asks how many gank and zerg guilds and what RvR share you want, then applies them |
| `db_guild_types.py` | Gank and zerg guilds (`--gank`, `--zerg`, `--zerg-size`) |
| `db_split_guilds.py` | Many small bot guilds instead of macro guilds |
| `db_bot_skill_max.py` | Bot skill profile at maximum |
| `db_rp_pay.py` | RP payout of enemy bots and full population |
| `db_bot_goals.py` | Goals of level 50 bots (`--rvr` percent, saved in `rvr-setup.json`) |
| `db_bots_to_50.py` | Every bot under 50 to level 50 |
| `db_unretire_bots.py` | Brings retired bots back |
| `db_clean_bot_names.py` | Lore-style names for bots named like "Stabba4" |
| `db_guild_rp.py` | Bot guild RP from their members |
| `db_bot_crafters.py` | Crafter share among bots |
| `db_set_property.py` | Shows or changes one server setting |

To undo the install, copy `GameServer.dll.originale-1.2.3` back over `GameServer.dll` in `playable-v0.37c-classic\runtime\server`, and `DAoCLivingServer.dll.originale-1.2.3` over `DAoCLivingServer.dll` in `playable-v0.37c-classic\runtime`. Each database script prints the name of its backup.

## Credits

- **Kajal** — design, testing, and the 1.65 RvR feel this patch is built around.
- **FelixGB** — his Offline DAoC fork: the ideas behind the opening places, the fighters' lanes, the peeler's choice of target and the assist rules come from his work.
- **chris4aker** — [Living Server](https://github.com/chris4aker/OfflineDAoC-LivingServer), the world and bot engine this patch builds on.
- **Offline DAoC** and **OpenDAoC** — the server this all runs on.

Dark Age of Camelot is a trademark of Broadsword Online Games. This project is not affiliated with them.

## License

GPL-3.0, the same license as Living Server. See [LICENSE](LICENSE).

The code was written with the help of AI tools. If you build on it, please credit this project and the ones above; the license requires that your version stays open under the same terms.
