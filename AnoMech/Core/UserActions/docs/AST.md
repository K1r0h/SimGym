# Astrologian (AST)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Malefic | 3596 | ➖ | |
| Benefic | 3594 | ✅ | 15% chance to grant Enhanced Benefic II (815). |
| Combust | 3599 | ➖ | |
| Lightspeed | 3606 | ✅ | Cast times cut by 2.5s through AdjustCastTime. |
| Helios | 3600 | ✅ | Turns Horoscope into Horoscope Helios. |
| Ascend | 3603 | ➖ | |
| Essential Dignity | 3614 | ➖ | |
| Benefic II | 3610 | ✅ | Consumes Enhanced Benefic II (815). |
| Astral Draw | 37017 | ✅ | Packs Balance/Arrow/Spire+Lord, CurrentDraw→Umbral. |
| Umbral Draw | 37018 | ✅ | Packs Spear/Bole/Ewer+Lady, CurrentDraw→Astral. |
| Play I | 37019 | ✅ | The Balance 3887 / The Spear 3889 on the target; clears card slot 0. |
| Play II | 37020 | ✅ | The Arrow 3888 / The Bole 3890 on the target; clears card slot 1. |
| Play III | 37021 | ✅ | The Spire 3892 / The Ewer 3891 on the target; clears card slot 2. |
| Aspected Benefic | 3595 | ✅ | 835; + 1921 (barrier) under Neutral Sect |
| Aspected Helios | 3601 | ✅ | 836; + 1921 under Neutral Sect; turns Horoscope |
| Gravity | 3615 | ➖ | |
| Combust II | 3608 | ➖ | |
| Synastry | 3612 | ✅ | 845 on the Astrologian, 846 on the target. |
| Divination | 16552 | ✅ | 1878 on the party + Divining (3893). |
| Malefic II | 3598 | ➖ | |
| Collective Unconscious | 3613 | ✅ | 849 on the party once, 848 until moving, turning or acting, 956 in the circle meanwhile. |
| Celestial Opposition | 16553 | ✅ | 1879 on the party. |
| Earthly Star | 7439 | ✅ | Earthly Dominance (1224) for 10s, then Giant Dominance (1248) for 10s. |
| Stellar Detonation | 8324 | ✅ | Consumes either Dominance. |
| Malefic III | 7442 | ➖ | |
| Minor Arcana | 37022 | ✅ | Clears arcana slot (base + swapped Lord/Lady of Crowns 7444/7445). |
| Combust III | 16554 | ➖ | |
| Malefic IV | 16555 | ➖ | |
| Celestial Intersection | 16556 | ✅ | Intersection (1889), a barrier. |
| Horoscope | 16557 | ✅ | 1890 on the party, 1891 after a Helios; the second press (16558) takes it. |
| Neutral Sect | 16559 | ✅ | 1892 + Suntouched (3895); Aspected spells add a barrier. |
| Fall Malefic | 25871 | ➖ | |
| Gravity II | 25872 | ➖ | |
| Exaltation | 25873 | ✅ | 2717. |
| Macrocosmos | 25874 | ✅ | 2718 on the party, enabling Microcosmos. |
| Microcosmos | 25875 | ✅ | Consumes Macrocosmos (2718). |
| Oracle | 37029 | ✅ | Consumes Divining (3893). |
| Helios Conjunction | 37030 | ✅ | 3894; + 1921 under Neutral Sect; turns Horoscope. |
| Sun Sign | 37031 | ✅ | 3896 on the party; consumes Suntouched. |

## Traits
| Trait | Status | Note |
|-------|:------:|------|
| Enhanced Benefic | ✅ | Benefic has a 15% chance to grant Enhanced Benefic II (815). |
| Enhanced Neutral Sect | ✅ | Neutral Sect grants Suntouched (3895). |

## Role actions
Repose, Esuna, Rescue, Surecast, Lucid Dreaming (✅ 1204) — ➖. Swiftcast ✅ (167 → next spell instant).

## MP
The generic `PlayerManaHandler`: costs from the sheet, the 3-second tick, Lucid Dreaming; Astral Draw and Umbral Draw restore 20% of maximum MP.
UNVERIFIED in game: the MP bar and greyed-out buttons.

## Not simulated
- **Card encoding unconfirmed in-game**: the pull opens with the Astral cards dealt and Umbral Draw next; the direction of `CurrentDraw` is an assumption.
- **Healing** of Macrocosmos, Horoscope, Synastry and Exaltation.
