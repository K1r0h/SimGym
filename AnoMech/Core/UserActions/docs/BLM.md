# Black Mage (BLM)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Blizzard | 142 | ✅ | +1 Umbral Ice, or takes Astral Fire off. |
| Fire | 141 | ✅ | +1 Astral Fire, or takes Umbral Ice off; 40% Firestarter; an Umbral Heart under Astral Fire. |
| Transpose | 149 | ✅ | To the first stack of the other aspect. |
| Thunder | 144 | ✅ | |
| Blizzard II | 25793 | ✅ | |
| Scathe | 156 | ➖ | |
| Fire II | 147 | ✅ | |
| Thunder II | 7447 | ✅ | |
| Manaward | 157 | ✅ | 168, a barrier of 30% max HP. |
| Manafont | 158 | ✅ | Full MP, Astral Fire III, 3 Umbral Hearts, Thunderhead, Paradox from level 90. |
| Fire III | 152 | ✅ | consumes Firestarter |
| Blizzard III | 154 | ✅ | |
| Umbral Soul | 16506 | ✅ | +1 Umbral Ice, +1 Umbral Heart, MP; all of them at once out of combat. |
| Freeze | 159 | ✅ | 3 Umbral Hearts |
| Thunder III | 153 | ✅ | |
| Aetherial Manipulation | 155 | ➖ | |
| Flare | 162 | ✅ | Astral Fire III, 3 Astral Soul (level 100), all Umbral Hearts; 66% of the MP with a heart, else all. |
| Ley Lines | 3573 | ⚠️ | 737; Circle of Power (738) while inside. No circle on the ground, and no faster casts. |
| Blizzard IV | 3576 | ✅ | 3 Umbral Hearts |
| Fire IV | 3577 | ✅ | +1 Astral Soul (level 100), an Umbral Heart. |
| Between the Lines | 7419 | ➖ | |
| Thunder IV | 7420 | ✅ | |
| Triplecast | 7421 | ✅ | grants status 1211 (3 stacks); each of the next 3 spells is instant and decrements a stack |
| Foul | 7422 | ✅ | spends 1 Polyglot |
| Despair | 16505 | ✅ | Astral Fire III; all MP. |
| Xenoglossy | 16507 | ✅ | spends 1 Polyglot |
| High Fire II | 25794 | ✅ | |
| High Blizzard II | 25795 | ✅ | |
| Amplifier | 25796 | ✅ | +1 Polyglot, lost at the most stacks. |
| Paradox | 25797 | ✅ | Firestarter and 1,600 MP under Astral Fire; free under Umbral Ice. |
| High Thunder | 36986 | ✅ | |
| High Thunder II | 36987 | ✅ | |
| Retrace | 36988 | ⚠️ | Moves the Ley Lines; no circle on the ground. |
| Flare Star | 36989 | ✅ | gated on full Astral Gauge (6 Astral Soul), spent on use |

## Elemental gauge
The rules are in `Jobs/ElementalGauge.cs`, which runs without the client.
- **Astral Fire and Umbral Ice** have no timer; only Fire, Blizzard and death take them off. With them go Umbral Hearts
  (UNVERIFIED), Astral Soul, the Paradox marker and the Polyglot timer. Astral Soul also goes with Astral Fire.
- **Polyglot**: one every 30s while either is up, whatever is cast. `EnochianTimer` is the time to the next one. At the most
  stacks (1 at level 70, 2 at 80, 3 at 98) it runs on and the new one is lost.
- **Paradox** (level 90) is armed by changing over: from Astral Fire III to ice, or from Umbral Ice III with 3 Umbral Hearts
  to fire, by a spell or Transpose; and by Manafont.
- **Thunderhead** comes with Astral Fire or Umbral Ice out of nothing, with a change between them, and with Manafont.
- Death empties the gauge (UNVERIFIED for Polyglot), a restart too.

## MP
- Fire spells cost double under Astral Fire without an Umbral Heart, each heart pays for one; free under Umbral Ice. Ice spells
  cost nothing under either.
- Ice spells and Umbral Soul give 2,500 / 5,000 / 10,000 by the Umbral Ice they are cast in, so Blizzard III out of Astral
  Fire gives none.
- Every 3s 200, and 550 more under Lucid Dreaming; nothing under Astral Fire. UNVERIFIED: faster out of combat.
- Full at every start, on leaving, and when the player's own actions are switched off.
- Written straight to the character, since no server does it. UNVERIFIED in game: the MP bar and the greyed-out buttons.
- UNVERIFIED: Fire II and High Fire II, whose costs follow the tooltip.

## Traits
All BLM traits are potency bumps, native action upgrades/swaps, or gauge mechanics now driven by the state handler → ➖.

## Role actions
Addle ✅ (1203 on the enemy), Lucid Dreaming ✅, Surecast ✅. Sleep — ➖. Swiftcast ✅ (167 → next spell instant).

## Not simulated
- **The circle of Ley Lines.** The server spawns an AreaObject (object kind 11) for it, which the sim has never done.
- **Faster casts under Circle of Power**: the client shows the same cast and recast time with the status as without.
