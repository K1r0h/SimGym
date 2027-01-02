# Scholar (SCH)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Ruin / Broil (I–IV) | 16539… | ➖ | native upgrade chain |
| Bio / Bio II / Biolysis | 16540 | ➖ | target DoT |
| Physick | — | ➖ | |
| Summon Eos | 17215 | ✅ | Follows the player. |
| Resurrection | — | ➖ | |
| Whispering Dawn | — | ✅ | 315, or 1874 while Seraph is out, on the party around the Scholar (no pet) |
| Adloquium | 185 | ✅ | Galvanize (297); Catalyze (1918) too under Recitation; none under Emergency Tactics |
| Succor / Concitation | 37013 | ✅ | Galvanize on the party; under Recitation a critical Galvanize (1.4x), no Catalyze; none under Emergency Tactics |
| Ruin II | — | ➖ | |
| Fey Illumination | — | ✅ | 317, or 1875 while Seraph is out, around the Scholar |
| Aetherflow | 166 | ✅ | +3 Aetherflow; restores 2,000 MP (20% of max) |
| Energy Drain | 167 | ✅ | +10 Faerie Gauge |
| Lustrate | 189 | ✅ | +10 Faerie Gauge |
| Art of War / II | 16539/25866 | ➖ | AoE damage |
| Sacred Soil | 188 | ✅ | +10 Faerie Gauge; the area gives 299 to whoever stands in it |
| Indomitability | 3583 | ✅ | +10 Faerie Gauge |
| Deployment Tactics | 3585 | ✅ | spreads the target's Galvanize, its size and time left |
| Emergency Tactics | 3586 / 37037 | ✅ | 792; the next barrier spell gives none |
| Dissipation | 3587 | ✅ | +3 Aetherflow, 791 |
| Excogitation | 7434 | ✅ | +10 Faerie Gauge; 1220. The heal it triggers is not simulated |
| Chain Stratagem | 7436 | ✅ | 1221 on the enemy; Impact Imminent (3882) |
| Aetherpact | 7437 | ✅ | Fey Union (`FeyUnionHandler`): heals every 3 s for 10 Faerie Gauge; the button turns into Dissolve Union. |
| Dissolve Union | — | ➖ | |
| Recitation | 16542 | ✅ | Recitation (1896), free-cast gate for Adlo/Conci/Indom/Excog |
| Fey Blessing | 16543 | ➖ | pet order |
| Summon Seraph | 16545 | ✅ | 22s Seraph timer in the gauge; UNVERIFIED that it brings up Consolation |
| Consolation | — | ✅ | Seraphic Veil (1917) on the party |
| Protraction | 25867 | ✅ | 2710, +10% max HP |
| Expedient | 25868 | ✅ | 2711 and 2712 |
| Baneful Impaction | 37012 | ✅ | consumes Impact Imminent |
| Seraphism | 37014 | ✅ | 3884 + 4327, the button swaps, 3885 around the Scholar, Emergency Tactics' recast back |
| Manifestation | 37015 | ✅ | Galvanize only; not under Recitation |
| Accession | 37016 | ✅ | Galvanize only; not under Recitation |

## Traits
All potency or native button-swaps → ➖.

## Role actions
Repose, Esuna, Lucid Dreaming (✅ 1204), Surecast, Rescue — ➖. Swiftcast ✅ (167 → next spell instant).

## MP
The generic `PlayerManaHandler`: costs from the sheet, the 3-second tick, Lucid Dreaming; Aetherflow restores 2,000 MP; Recitation (1896) makes Adloquium, Succor and Concitation cost no MP.
Energy Drain restores none. UNVERIFIED in game: the MP bar and greyed-out buttons.

## Not simulated
- **Faerie buffs** come from the Scholar's own position, not hers, and she has no Embrace.
- **Fey Union's tether** isn't drawn, and it has no range.
