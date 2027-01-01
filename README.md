# ![SimGym](images/icon.png) SimGym

*Practice raid mechanics with bots, in the game itself*

SimGym is an unofficial fork of [AnoMech](https://github.com/anomek/AnoMech) by Anomek and its contributors, who built
the simulator it runs on and are credited below. Please don't ask them for support with SimGym. It uses the same
license, AGPL-3.0-or-later.

**This is an early test version.** What SimGym adds:
- Futures Rewritten (Ultimate) as one pull from P1 to P5, or any phase or mechanic alone, on NA, EU or JP strats
- The Epic of Alexander (Ultimate) as one pull or by phase, on NA, EU or JP strats
- **experimental:** the buttons of all 21 jobs, with their cooldowns, gauges and combos
- a countdown before a full pull, timed like the real fight
- bots that move more like people (Easy, Normal or Party Finder), with random looks
- a message when it was clearly a bot's mistake that made the run fail
- bots that face the boss, carry weapons and play their job's rotation
- bosses with HP that die when it runs out, and enrages that wipe you when the damage falls short (you can turn this off)
- a pause button, also as `/simgym pause`
- working tank stances, Passage of Arms, Provoke and Shirk
- simulated ping and real animation locks
- real damage and healing in both fights, with numbers taken from real kills: shields, mitigation and heals all count
- bots that heal, and press their mitigation at planned times
- raises: a death caused by a bot's mistake doesn't end the run, and you can be raised too
- a menu in the game's own style
- an anonymous bug report form

The menu lists only these two fights for now, and there is no multiplayer. Your own
buttons decide your damage on every job in both fights. The EU strats for Futures Rewritten still need a check by someone who raids on EU.
The damage numbers are new: if a hit feels too hard or too soft, please report it. You can turn off **Real damage** and **Raises** in the plugin settings.

---

Simulate FFXIV raid mechanics client-side for solo practice. Go to any inn, open the plugin with `/simgym` and start practicing!

**WARNING!!!**

**You are cut off from server traffic while in the sim zone.** To keep the
fake zone stable, the plugin firewalls incoming packets from the server.  
While simulating:
  * Players joining or leaving your party will not appear in the party list
  until you leave the sim zone.
  * Ready checks will not pop.
 


## Installation

1. In game, type `/xlsettings` and open the **Experimental** tab.
2. Under **Custom Plugin Repositories**, paste this link, press **+** and save:
   ```
   https://raw.githubusercontent.com/K1r0h/SimGym/main/pluginmaster.json
   ```
3. Type `/xlplugins`, search for **SimGym** and install it.
4. If you have AnoMech, turn it off: only one of the two can run.
5. Go to any inn room and type `/simgym`.

Like every plugin, this is a third-party tool that the game's terms of service don't allow. Use it at your own risk.

## Something broke?

Press the **!** button at the bottom left of the menu, write what happened and press **Send**. Reports are anonymous, and you can see everything that is sent first.

To send a log by hand instead, leave the sim, open the **plugin settings** (the gear at the left end of the bar over the menu) and press **Open bug report folder**. Those files can have character names in them. Send the newest one with what happened, your
job and role, and the phase, in an [issue](https://github.com/K1r0h/SimGym/issues) or to whoever gave you the link.

## Beta: Advanced Simulation Resolution

The simulator now includes a beta feature that properly resolves most skills, triggers, and gauges during simulation.
As this feature is still in beta, some edge cases and less common interactions may not yet resolve correctly.


## Scenarios in the code
Carried over from AnoMech, with their authors. All but Futures Rewritten and The Epic of Alexander are hidden in the menu until they are checked in SimGym.

All using default NA pf strats unless noted otherwise:
- Dancing Mad (Ultimate)
    - P1 Tele-trouncing _by [Evernow](https://github.com/Evernow)_
    - P2 Forsaken
      - NA
        - [Kroxy-Rinon 341 (Center/N Stacks) melee adjust](https://raidplan.io/plan/UATE__aDcw1-bgVv)
        - [South Adjust 341](https://raidplan.io/plan/uq7zdjvuu7uuw8fj)
        - diamond markers or week one positions
      - EU _by [Wydox](https://github.com/Wydox)_
        - [\[LPDU\] Buddies](https://raidplan.io/plan/142oXOZpPc_jh3dd)
        - [\[Old\] p3Z Buddy Meow](https://raidplan.io/plan/lZWqxfxvyhF9sp3Z)
        - [\[Old\] zP6 South adjust](https://raidplan.io/plan/rtc1FcuZFMuyBzP6)
      - JP _by [altair9x](https://github.com/altair9x)_
        - [Yan](https://yan-flash.com/ultimate/yosei-ranbu#ult-phase-2)
    - P3 Limit Cut _by [Evernow](https://github.com/Evernow)_
    - P3 Black Hole _old bh (single tethers, n/s stomps)_
      - D>S>A
      - S>D>A _by [Evernow](https://github.com/Evernow)_
    - P4 Kefka Says
      - kefkabin
      - kefkabin, gazes: supports N / DPS S _by [Evernow](https://github.com/Evernow)_
    - P5 Flood _by [Evernow](https://github.com/Evernow)_
    - P5 Exaflares _by [Wydox](https://github.com/Wydox)_
    - P5 Celestriad _by [RoarkGit](https://github.com/RoarkGit)_
    - P5 Forsaken Null _no ai or damage_
- Futures Rewritten (Ultimate) _by [grayparser](https://github.com/grayparser)_
    - P2 Diamond Dust 
    - P2 Light Rampant
    - P3 Ultimate Relativity
    - P3 Apocalypse 
    - P4 Darklit Dragonsong
      - NA
      - NA, you take Somber Dance
    - P4 Crystallize Time 
    - P5 Fulgent Blade
    - P5 Paradise Regained 
- The Omega Protocol (Ultimate)
    - P2 Party Synergy
      - NA pf
      - LPDU _by [Quantumlyy](https://github.com/Quantumlyy)_
    - P5 Delta
      - NA pf
      - Tuufless (Elemental) _by [AppleCronch](https://github.com/AppleCronch)_
    - P5 Sigma
      - NA pf
      - Tuufless (Elemental) _by [AppleCronch](https://github.com/AppleCronch)_
    - P5 Omega
    - P6 Exasquares / Wave Cannon 2
- The Weapon's Refrain (Ultimate)
    - P3 Titan Gaols _by [Asunnya](https://github.com/Asunnya)_
    - Ultimate Predation _by [WorstAquaPlayer](https://github.com/WorstAquaPlayer)_
    - Ultimate Annihilation _by [Asunnya](https://github.com/Asunnya)_
    - Ultimate Suppression _by [WorstAquaPlayer](https://github.com/WorstAquaPlayer)_
- The Unending Coil of Bahamut (Ultimate) _by [RoarkGit](https://github.com/RoarkGit)_
    - Exaflares

## Details

* Spawns fake party members and boss NPCs into the live game client
* Drives their positions, cast bars, tethers, and VFX so mechanics play out visually
* Your fake party members are full fledged bots that will do mechanics.  
  Some scanarios also have solo mode where you can practice without disctractions.


## Known issues
* Visuals should closely match retail, but damage snapshot timings are best guesses
* In scenarios for Top Omega Protocol (Ultimate):
  * Tether distance threshold are very rough estimations
* Not all skills will resolve properly

#  Acknowledgments

Thanks to AnoMech's contributors:
* [WorstAquaPlayer](https://github.com/WorstAquaPlayer) - rewriting core & fixing crashes, extra scenarios
* [Wydox](https://github.com/Wydox) - core improvements, extra scenarios and strategies
* [Evernow](https://github.com/Evernow) - multiplayer (WIP), core improvements, extra scenarions and strategies
* [RoarkGit](https://github.com/RoarkGit) - win streaks, extra scenarios
* [grayparser](https://github.com/grayparser) - core improvements, extra scenarios
* [altair9x](https://github.com/altair9x) - extra strategies
* [Quantumlyy](https://github.com/Quantumlyy) - extra strategies
* [Linqx](https://github.com/Linqx) - success/failure checkmarks
* [AppleCronch](https://github.com/AppleCronch) - extra strategies

The Epic of Alexander's phases, with their strategies and tests, are ported from
[AsuMech](https://github.com/Asunnya/AsuMech) (AGPL-3.0) by [Asunnya](https://github.com/Asunnya), another fork of
AnoMech. AsuMech credits [Evernow](https://github.com/Evernow) and [AlexisLynd](https://github.com/AlexisLynd) for
their work on that fight.

The EU strategies for Futures Rewritten come from the LPDU community, ported in part from AsuMech.

AnoMech leans heavily on the work of other Dalamud plugins. Huge thanks to their authors!  
Without them, the following would not be possible:

AnoMech's zone changes are built on **Hyperborea**, which served as the baseline for loading a solo duty arena.                                                                                                                                                                                   
[Evernow](https://github.com/Evernow) has since improved that code and made it safer to use.                                                                                                                                                                                                      

**FFXIV-RaidsRewritten** and **bossmod** were the initial inspiration for the project, though neither is part of the                                                                                                                                                                              
codebase anymore.

The menu is drawn with [KamiToolKit](https://github.com/MidoriKami/KamiToolKit) by MidoriKami.
