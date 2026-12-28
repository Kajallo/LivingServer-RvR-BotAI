# Changelog

## 1.0.9

> **Work in progress, not fully tested.** The arena, the launcher and the Herald are in daily use; the balance of the fights is still being tuned and some behaviours will look wrong. Reports are welcome.

The biggest update so far: the 8v8 reworked, an arena to play it, a new Herald and a new launcher.

### Arena 8v8
- **`/arena start`** takes your full guild group (you and seven bots) to a closed field against a gank guild. 90 seconds to buff, everyone at full health, power and endurance, then 8 against 8 until one side is dead. Ability timers are the real ones.
- A bot that ends up in a spot with no way out is moved next to a groupmate.
- **Any realm, your own too.** A gank guild of your realm fights as an enemy there, and you read its members as race and realm rank. Choose with `/arena start midgard` or `/arena start <guild name>`. `/arena stop` ends the match.
- **Bots against bots:** a file `arena-sim.txt` in `runtime\server` with lines like `Guild A|Guild B` runs matches without a player, for testing.

### The opening
- **The first mez decides the fight**, with Purge on 30 minutes. Instant interrupts are kept for the enemy mezzers and thrown at them on the incoming.
- A mez or a stun puts its target in combat and ends its speed song: a group that purges no longer arrives at full speed.
- Opening mez on the pile, chained crowd control that never lands on the kill target or on immune ones, everyone in on the same call.

### Melee groups
- All the tanks start together, pick casters and healers one each when there are enough hands, and come back to the called target when it is nearly dead.
- Supports follow their front line instead of waiting behind it.
- A tank does not follow a kiting caster far out of its healers' reach.
- **A target below 30% is finished**, not left for another one. A rooted tank hits the enemy next to it.
- With two more alive than the enemy the whole group hunts; if new enemies show up everyone goes back to the place of its setup.

### Peel
- One peeler per group. In groups of bots it holds one attacker until it is stunned and snared, then takes the next: Slam is repeated until it lands, never on immune targets.
- Bots stop hitting a target that a groupmate is mezzing or rooting.

### Casters, bombers, healers
- Casters keep casting while nobody is on them, and use the spells and debuffs of their real specialization.
- Bomb groups stay together, walk in and open at once. Melee leave the area of a bomber under Mastery of Concentration and go for someone else.
- Clerics and other healers deal damage when nobody needs them; heals come first, then resurrections.
- Shamans interrupt, disease and root; Bards keep endurance up and use no weapons.
- Out of power, casters and healers still interrupt.

### Specializations and realm abilities
- Gank guilds use 8v8 specializations for every class, with tanks at 42 shield or more and two damage types when a class is doubled.
- Realm abilities are used at the right moment, and not at all when the group is clearly ahead.

### Switches
- The newest rules can be turned off one by one, without building again: `bot-rules.txt` in `runtime\server` (a ready one is in `bot-tools`). Names: `instants-on-mezzers`, `finish-off`, `rooted-hit`, `cc-ends-speed`.

### World
- **Shifts:** every bot has its own playing hours (`bot_schedule_mode` = `shifts`).
- **The world goes on while the server is off** (experimental, on by default, switch in the launcher's "Offline time" page): realm points, kills, keeps and raids for the time the server was stopped. Your characters never change.
- Hasteners and speed for stealthers follow the players' rules.

### Herald
- A new page with every bot and player, guilds, kills, the war and the arena rankings. `HERALD.cmd` writes it and opens it; the launcher's button opens it too.

### Launcher
- A new look, simple and easy to read, with the realms at a glance and the arena results.
- **New world** page: prepares the guilds and bots of a new world. Creating the world is not there yet, and the world you play is never changed by this page.

### Install
- The launcher sources of v1.2.3 are included too, so the launcher is built on every PC.

## 1.0.4

- **The installer works again.** The Living Server repository is not reachable at the moment, and the installer downloaded the v1.2.3 sources from it. The clean server sources (GPL-3.0, with their licence and credits) are now included in `bot-tools\source-1.2.3`. You still need Living Server v1.2.3 installed: no game client or game files are included.
- The Herald rankings are skipped if the full sources from an earlier install (`bot-tools\cache\ls123.zip`) are not there.
- No change to the bots.

## 1.0.3

### Group setups (bot-only groups)
- **Groups play by their composition.** Melee groups (3-4+ tanks) always push and close the gap. Caster groups kite enemy melee groups to pull them out of their healers' range, but only the member actually chased backs off: a free caster keeps casting. Hybrid groups (2-3 casters + 2-3 tanks) push caster groups and kite melee groups. Bomb groups (3+ bombers) stay packed, and anyone hit in melee runs to the bombers.
- **A melee group against 4+ casters, supports and healers splits** to interrupt more targets.
- **Kiting stays healable.** A kite step never takes a bot more than 1500 units from its nearest group healer; it sidesteps instead of running straight away from the group.
- **Out of power, still moving.** A caster or healer with no power, chased by an enemy melee, runs behind its group's healer instead of stopping to swing its staff.
- **Sizing up an enemy group takes 1.5-2.5 seconds** (it was 6-12).

### Assist
- **One main assist, one peeler.** The peeler is a tank with Slam (42 shield), preferably a Paladin, Hero or Warrior, and is never the main assist (with one tank only, a caster calls the targets). Other tanks stay on assist. With nothing to defend, the peeler joins the assist instead of pacing.
- **Kill through mez.** A called target that gets mezzed is still killed at 65% health or less.
- **Tank groups open on one target** for the first 15 seconds.
- **Stranded enemies die.** An enemy left alone near a group (at most one ally within 1000, at least three times as many of ours within 1500) is killed at once, healers included.
- **Pets follow the group's call**, never the player's raw target.
- **Real interrupts.** One interrupter per enemy healer. It stays on assist and switches only when the healer casts. Tanks go only when they can reach a cast, or when every other threat is controlled.
- **No target ping-pong.** In RvR a bot keeps a new target at least 3 seconds (and while casting), unless it dies, gets mezzed, or a peel or an interrupt calls.
- **Rooted casters cast** instead of trying to step around walls.

### Crowd control
- **AE mez on the incoming.** When two groups meet, every AE mezzer (not only one) mezzes as many enemies as it can in the first 15 seconds, backline first (healers and casters count more), and walks into range if needed. Outside the opening, a bot tries another AE mez every 3 seconds (it was 60): it is the strongest CC in the game, zergs and sieges included.

### Stealthers
- A stealther no longer leaves stealth to take a teleporter while enemies are in sight or right after hiding.
- After leaving stealth a bot moves at full speed again (it kept stealth speed until its next order).
- Stealth slow and sprint were applied twice to RvR bots; now once, as for players.

### Other
- **Bot deaths during a fight.** A dead bot does not release while anyone of its group is still fighting in the zone (up to 4 minutes), in bot groups and in the player's group.
- **Rest after a fight.** In the frontier a group regroups on its leader before resting, and moves on with everyone at 90% health and power, 80% endurance (it waited for exactly 100%, scattered).
- **Gank guilds log in first** after a restart, so their groups form right away.
- **No goal shuffle at start-up.** The 1.0.2 shortcut that ended RvR goals within 20 minutes of a restart is gone.
- **True bombers only.** A PBAE counts only if its level is at least the bot level minus 20 (a Wizard with 9 cold no longer walks in with a level 7 PBAE).
- `/who` shows each bot's guild, and filters on it.
- **`RVR-SETUP.cmd`** asks how many gank guilds and zerg guilds per realm, zerg guild size and RvR share you want, and applies them (`db_bot_goals.py --rvr`, saved in `rvr-setup.json`).

## 1.0.2

### Fights
- **Dying enemies are finished.** A bot keeps an enemy under 20% health as its target over a group call, an interrupt assignment or a peel, and chases it up to 1500 units.
- **Losing 8v8s.** A group retreats at 3 against 8, or at 4 against 8 with no healer alive (it kept fighting at 3 against 8 before). Gank guild groups never retreat: they fight to the last one.
- **Purge is not instant.** Against a mez, gank guild members purge after 1 second, other bots after 2 to 7 seconds, and 4 bots in 10 outside the gank guilds keep Purge for stuns. Stuns are purged at once, as before. This gives AE mez and bomb groups their window.
- **Speed during a chase.** Bards, Minstrels and Skalds switch back to the speed song when the group runs after a fleeing enemy (it stopped as they drew weapons). A standing fight keeps the combat song.
- **Haste goes to melee only.** Haste is cast on tanks, melee damage dealers and melee hybrids, never on casters, healers, Shamans or Bards. Theurgist, Druid and Healer haste is kept up out of combat.
- **Speed is kept up** out of combat, also while standing, by every class that has it (only temporary helpers did before).
- **Cleric damage loop fixed.** Clerics and other support classes started a Smite and cancelled it at once, over and over.

### Running away
- **Outnumbered soloers and duos run in one go.** No pause between legs, home-ward (back the way they came) when that leads away from the enemies, and the run counts every enemy group in sight.
- **Caught?** If a chaser is still on the bot after 3 seconds of running, it turns and fights for 8 seconds (crowd control, nukes), then looks again.
- **A duel is finished first.** A bot in a fight with an enemy under 40% health (or well below its own) finishes it before running from a group that arrives.

### Bombers
- A bomber no longer gives up because an enemy looks at it: only a real interrupt stops the walk-in, as in 1.65.
- **Peel bomb.** With no pile to bomb, a bomber runs to a group mate under attack and bombs its attackers (2 or more).
- A bomber whose pile moves or wakes walks on to the nearest clump close by (twice at most), and a free clump (no mez) is bombed with 2 enemies in reach.
- A lone bomber keeps nuking while a mez has more than 6 seconds left, instead of waiting beside the pile. Groups with 2 or more bombers still walk in at once and open together.

### Stealthers
- Solo stealthers attack only when they see one enemy, duos two or fewer, and they stay out of fights among many.
- They hide when an enemy is within 6000 units and stay hidden 20 seconds after the last one is gone; after hiding they slip away instead of standing still.
- Besides the milegates (still preferred) they camp hasteners and road crossings. One stealther in four joins siege groups.
- A Scout slams, then goes back to the bow.

### Companions
- Companions can no longer buy a realm ability without its prerequisite (Mastery of Concentration needs Augmented Acuity 3, and so on). Realm abilities already bought without it are refunded when the companion is called.

### Other
- **Frontier teleporter mages port every 5 minutes** (`of_teleport_interval` 300), as in the old frontiers: groups leaving a portal keep arrive together.
- `/level` takes a character to 50 (it stopped at 49).
- **RvR population 70%.** `db_bot_goals.py` now sets level 50 goals to 55% RvR, 40% PvE groups, 5% solo PvE. Gank guild members and stealthers always go to the frontier, about 70% of the level 50 population overall, so the cut thins the zergs and the pick-up groups (more clean 8v8s). At start-up RvR goals end within 20 minutes so the new share takes hold quickly.
- **Pets:** controlled pets (summoned or charmed) no longer get magic resists from constitution buffs. Buffs still raise their absorb, as in 1.65.

## 1.0.1

- **Your target is not the group's target in RvR.** The bots in your group follow the group's assist rules, like a bot-only group; an explicit attack or assist order still sets their target. PvE is unchanged.
- **Pets are not preferred over real enemies.** A bot that picks an enemy pet switches to its owner within 1500 units, or to the nearest enemy player or bot within 800. A pet stays the target when it is the whole group's call (a Theurgist pet one-shot by the assist train), when a tank peels it off a group mate (stun and snare, then it leaves it), or when only pets are around. Pets attacking the group are crowd control subjects (mez, stun) and top root targets.
- **Healers die last.** As in 1.65 they are mezzed and interrupted while the damage goes on casters and tanks (kill priority 30, was 90; Druid and Midgard Healer too).
- **Hero stag works.** The bot's Stag was built but never started (no stag at all) and then locked for ~41 hours; now 30 seconds, 15 minute reuse, as for players (a bug already in 1.2.3).
- **Herald K/D for players.** A death to enemy bots (or their pets) now counts as a PvP death even when no player took part.
- **`/lstest gank [alb|mid|hib|<guild>]`** (GM): an enemy gank guild with all 8 members alive is moved 2500 units in front of you, for an 8v8 on demand.
- Fixed a rare error when a bot was asked to assist while it was thinking on another thread (area spell evaluation).

## 1.0.0 — first public release (for Living Server v1.2.3)

All the changes below are applied by `rvr_botai_patch.py` (code) or by the `db_*.py` scripts (database). They change behaviour, skill and the use of abilities. They never change the pathing.

### Skill and reactions
- Every bot plays at Veteran level, with no deliberate mistakes. Bots in the player's group play like bot-only groups.
- A bot notices any enemy within 4500 units immediately (the group's picture of the fight reaches 5000), and group members react together. Stance and target changes are nearly instant.
- Two groups that see each other engage at once: no "observe" pause and no long size-up.
- Bots follow the same rules as players, including crowd control immunity timers.
- Bot vs bot uses the player rules.
- Bots no longer stop at checkpoints or stand around in RvR. They keep moving unless they are waiting for someone or regrouping.

### Population roles (1.65 style)
- **Zergs (warbands):** up to 40 bots in several groups with one leader, aimed at sieges.
  - They form in the hot front: the lead is the biggest free group already there.
  - They gather at a muster point, leave it once 3/4 of the groups have arrived, then follow the lead from gate to gate.
  - Zerg groups may be sub-optimal, with one healer and no speed.
- **Gank guilds:** fixed groups of eight, always the same eight bots, with classic setups per realm (for example bomb groups and body-debuff groups). They go out only when all eight are online.
- **Pick-up eights:** always exactly eight, with at least 2 healers and a speed class. They roam for kills and only join a siege if they run into one.
- **Small groups:** duos and groups of 3-4 are mostly stealthers. Non-stealth bots are pushed into eights.
- **Soloers:** they join any fight they see allies in, following the same numbers rules as groups, and they finish weak enemies without health or power thresholds.
- More guilded bots and more guild groups.
- `db_guild_types.py` builds the gank and zerg guilds.

### Hot front
- One frontier is picked at random at start-up and rotates every 4 hours. It draws the zergs and the sieges, with all three realms and camps at the gates.
- Gank groups, small groups and soloers favour the other two frontiers for more even fights. A few random groups go there too.
- Nothing tells the player which front is hot.

### Group combat
- **Mezzers** keep mezzing during group fights: Sorcerer for Albion, Bard for Hibernia, Healer for Midgard.
  - The Sorcerer also nukes when a target is low or enemy healers are out of reach.
  - Bards and Healers heal, play songs and celerity, interrupt, and mez when in range.
- **Healers** keep their distance, never stack on each other, and attack when nobody needs healing.
- **Casters** attacked in melee use QuickCast plus crowd control when QuickCast is ready. Otherwise they sprint away, use an instant CC if they have one, and recast once they have distance. A caster being interrupted does not start long casts.
- **Tanks peel** in the 1.65 way: stun with Slam, then a positional style with a snare, then switch target without touching that enemy again.
- **Target choice:**
  - finish the nearly dead instead of turning to every new arrival;
  - assist rules instead of copying the player's target;
  - a target that stealths is lost;
  - 20 bots around an isolated enemy simply kill it, without crowd control.
- **Groups stay together.** They do not split up or enter a fight in waves. A winning group, especially a much bigger one, keeps fighting until the enemies are dead.
- **Hasteners** are used correctly. Buffs and songs are kept up.
- **Archers** shoot from stealth when the opening is right. Their ranged attacks are logged and summarised.

### Numbers and retreats
- Bots compare numbers before engaging.
  - A soloer facing 4 enemies leaves.
  - Groups of up to 4 also leave when outnumbered.
  - Stealthers never attack an eight.
- A bot that is retreating does not stop when it is hit or caught.
- Bots do not die to mobs or guards on their way to the fight.
- Level 50 bots in the frontier hunt enemies, not mobs.

### Stealth
- Stealthers hide the moment they see someone and move at stealth speed.
- They camp gates for up to 10 minutes.
- Non-stealthers' stealth detection was toned down.

### Realm abilities
- Each archetype buys realm abilities in an era-correct order.
  - **Melee:** Aug Con, Aug Dex, Purge, Mastery of Pain, Aug Str, First Aid, Ignore Pain, then Mastery of Blocking, Mastery of Parry, Toughness, Second Wind…
  - **Casters:** Aug Acuity, Purge, Aug Acuity 3, Mastery of Concentration, Mastery of Magery, Aug Con, Wild Power, Serenity…
  - **Healers:** Aug Acuity, Purge, Mastery of Healing, Wild Healing, Aug Con, Serenity, Bunker of Faith, Perfect Recovery…
- Active abilities are used in combat: Purge, QuickCast, Mastery of Concentration, Ignore Pain, Bunker of Faith, Perfect Recovery and others.
- Atlas-style realm ability icons are mapped to the classic 0.37c client icons.

### Sieges and keeps
- More sieges run at the same time.
- Attackers commit to the siege.
- Keep doors take x2 damage (`set_keep_door_toughness 200`) so sieges finish.
- Bot guilds claim the keeps they take.

### Respawn
- Bots that die in RvR release to their realm's border keep, take the medallion and port to their objective. They walk when the objective is in their home frontier.
- Bots already in an enemy frontier keep roaming there instead of going home.

### Economy and companions
- Hired companions never buy or swap their own gear. They use the gear the player gives them or loot.
- Hired companions are called from the healer and are not summoned automatically at login.
- Level 50 bots get an endgame kit that fills their stat, resist and skill caps.
- Realm points earned by bots go to their guild, as for players.

### Herald
- New sections in the launcher's Herald:
  - Realm Ranks of Each Realm;
  - Deadliest in the Frontier;
  - Best Kill/Death Ratio;
  - Best of Each Class;
  - Guilds at War;
  - The Realms at War.
- Data comes from the character table and the kill records.

### World (database scripts)
- No new level 1 bots and no retirements. Retired bots come back.
- Every bot under 50 goes to 50. Hired companions are excluded.
- Lore-style names replace names with digits or "xX".
- RP payout: enemy bots are worth RP again after 30 seconds, and the full population is online.
- 15% of bots are crafters.
