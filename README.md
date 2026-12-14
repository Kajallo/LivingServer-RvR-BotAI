# Living Server — RvR Bot AI

A patch for **[Offline DAoC + Living Server v1.2.3](https://github.com/chris4aker/OfflineDAoC-LivingServer)** that rewrites how the bots fight in RvR.

The goal is the frontier of 2003, patch 1.65: a hot front with zergs clashing at the gates and sieging keeps, gank groups of eight roaming the other frontiers, stealthers camping the roads, soloers picking off stragglers. Every bot plays like a veteran player, with the same rules a player has.

The patch changes **behaviour, skill and the use of spells, styles, buffs and realm abilities**. It never touches the pathing.

> This is an unofficial, independent project. It is not made or supported by the Living Server author.
> Please do not report problems with this patch on the Living Server repository.

## What it does

The full list is in **[CHANGELOG.md](CHANGELOG.md)**. In short:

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
- **Herald.** Rankings are added to the launcher's Herald: realm ranks, deadliest players, K/D, best of each class, guilds at war and realm totals.
- **Pets.** Bots kill the owner, not the pet; pets on the group are mezzed, stunned or rooted.
- **Companions.** Hired companions stay companions: they are called from the healer and never buy their own gear.

## Requirements

- Offline DAoC with **Living Server v1.2.3**, installed and started at least once.
- **Windows**, with the **.NET 10 SDK** (`dotnet --version` must print 10 or newer).
- **Python 3** (`python --version`). No extra packages are needed.

## Install

1. Copy the `bot-tools` folder of this repository into your Living Server folder, next to `playable-v0.37c-classic`. For example: `C:\OfflineDAoC-LivingServer-main\bot-tools`.
2. **Stop the server and close the launcher.**
3. Double-click `bot-tools\INSTALL-RVR-BOTAI.cmd`.

The installer runs these steps:
1. Downloads the clean v1.2.3 sources once, to `bot-tools\cache`.
2. Applies the patch and builds `GameServer.dll`.
3. Backs up the original as `GameServer.dll.originale-1.2.3` and installs the new one.
4. Applies the server settings listed below and patches the launcher's Herald.

If anything fails, the server is left untouched. The log is `bot-tools\install.log`.

### One-time world setup (recommended)

Run these once, with the server and launcher closed. Each script does a dry run without `--apply` and makes a database backup before it writes anything.

```
cd bot-tools
python db_guild_types.py --apply      # 10 gank guilds (fixed 8) + 3 zerg guilds per realm
python db_rp_pay.py --apply           # enemy bots are worth RP again after 30 s; full population
python db_bot_skill_max.py --apply    # skill profile of every bot at maximum
```

`db_split_guilds.py` splits the default macro guilds into many smaller ones. Run it before `db_guild_types.py` if you still have the default macro guilds.

### After a Living Server update

An update replaces `GameServer.dll`, so run `INSTALL-RVR-BOTAI.cmd` again.

The patch is made for **v1.2.3**. If the code changed, the patcher stops and changes nothing ("text not found").

## Settings applied by the installer

| Setting | Value | Why |
|---|---|---|
| Level 50 bot goals | 95% RvR, 5% PvE groups | a populated frontier |
| `set_keep_door_toughness` | 200 | keep doors take x2 damage, so sieges finish |
| `of_teleport_interval` | 300 | |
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
| `INSTALL-RVR-BOTAI.cmd` | Full install: download, patch, build, install, settings, Herald |
| `rvr_botai_patch.py` | The code patch (all or nothing; dry run without `--apply`) |
| `herald_rankings_patch.py` | Rankings in the launcher's Herald |
| `db_guild_types.py` | Gank and zerg guilds |
| `db_split_guilds.py` | Many small bot guilds instead of macro guilds |
| `db_bot_skill_max.py` | Bot skill profile at maximum |
| `db_rp_pay.py` | RP payout of enemy bots and full population |
| `db_bot_goals.py` | Goals of level 50 bots |
| `db_bots_to_50.py` | Every bot under 50 to level 50 |
| `db_unretire_bots.py` | Brings retired bots back |
| `db_clean_bot_names.py` | Lore-style names for bots named like "Stabba4" |
| `db_guild_rp.py` | Bot guild RP from their members |
| `db_bot_crafters.py` | Crafter share among bots |
| `db_set_property.py` | Shows or changes one server setting |

To undo the install, copy `GameServer.dll.originale-1.2.3` back over `GameServer.dll` in `playable-v0.37c-classic\runtime\server`. Each database script prints the name of its backup.

## Credits

- **Kajal** — design, testing, and the 1.65 RvR feel this patch is built around.
- **chris4aker** — [Living Server](https://github.com/chris4aker/OfflineDAoC-LivingServer), the world and bot engine this patch builds on.
- **Offline DAoC** and **OpenDAoC** — the server this all runs on.

Dark Age of Camelot is a trademark of Broadsword Online Games. This project is not affiliated with them.

## License

GPL-3.0, the same license as Living Server. See [LICENSE](LICENSE).
