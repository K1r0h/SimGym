# Sage (SGE)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Dosis | 24283 | ➖ | |
| Diagnosis | 24284 | ➖ | |
| Kardia | 24285 | ✅ | Kardia (2604) and Kardion (2605), moved by the next press. |
| Prognosis | 24286 | ➖ | |
| Egeiro | 24287 | ➖ | Raise. |
| Physis | 24288 | ✅ | 2617. |
| Phlegma | 24289 | ➖ | |
| Eukrasia | 24290 | ✅ | Grants Eukrasia status (2606) and sets the gauge byte (`SgeEukrasia` in `JobActions`); every Eukrasian spell clears both. |
| Eukrasian Diagnosis | 24291 | ✅ | 2607 on the target; Addersting once a hit uses it up. |
| Eukrasian Prognosis | 24292 | ✅ | 2609 on the party; Addersting once a hit uses up the Sage's own. |
| Eukrasian Dosis | 24293 | ✅ | Consumes Eukrasia (in clear list) — the level-synced version, e.g. UWU at 70; at cap resolves to 24314. |
| Soteria | 24294 | ✅ | 2610, 4 stacks, one per Kardia spell. |
| Icarus | 24295 | ➖ | |
| Druochole | 24296 | ✅ | −1 Addersgall. |
| Dyskrasia | 24297 | ➖ | |
| Kerachole | 24298 | ✅ | −1 Addersgall; 2618 + 2938 on the party. |
| Ixochole | 24299 | ✅ | −1 Addersgall. |
| Zoe | 24300 | ✅ | 2611, spent by the next healing spell. |
| Pepsis | 24301 | ✅ | Takes the Eukrasian barriers away. |
| Physis II | 24302 | ✅ | 2620 + 2621. |
| Taurochole | 24303 | ✅ | −1 Addersgall; 2619. |
| Toxikon | 24304 | ✅ | −1 Addersting. |
| Haima | 24305 | ✅ | 2612, back after each hit while Haimatinon (2642) has stacks. |
| Dosis II | 24306 | ➖ | |
| Phlegma II | 24307 | ➖ | |
| Eukrasian Dosis II | 24308 | ✅ | Consumes Eukrasia (in clear list); at cap resolves to 24314. |
| Rhizomata | 24309 | ✅ | +1 Addersgall. |
| Holos | 24310 | ✅ | 3003 + 3365 (barrier) on the party. |
| Panhaima | 24311 | ✅ | 2613 on the party, back after each hit while 2643 has stacks. |
| Dosis III | 24312 | ➖ | |
| Phlegma III | 24313 | ➖ | |
| Eukrasian Dosis III | 24314 | ✅ | Consumes Eukrasia (in clear list). |
| Dyskrasia II | 24315 | ➖ | |
| Toxikon II | 24316 | ✅ | −1 Addersting. |
| Krasis | 24317 | ✅ | 2622. |
| Pneuma | 24318 | ➖ | |
| Eukrasian Dyskrasia | 37032 | ✅ | Consumes Eukrasia (in clear list). |
| Psyche | 37033 | ➖ | |
| Eukrasian Prognosis II | 37034 | ✅ | As Eukrasian Prognosis. |
| Philosophia | 37035 | ✅ | Philosophia (3898) + Eudaimonia (3899) on the party. |

## Traits
| Trait | Status | Note |
|-------|:------:|------|
| Addersting | ✅ | One when a hit uses up the barrier (max 3). |

## Role actions
Repose, Esuna, Lucid Dreaming (✅ 1204), Surecast, Rescue — ➖. Swiftcast ✅ (167 → next spell instant).

## MP
The generic `PlayerManaHandler`: costs from the sheet, the 3-second tick, Lucid Dreaming; Druochole, Kerachole, Ixochole and Taurochole restore 7% of maximum MP.
UNVERIFIED in game: the MP bar and greyed-out buttons.

## Not simulated
- **Barriers have no HP of their own**: any hit but an auto-attack uses a whole one up. In real pulls a small hit may leave some of it.
- **Healing** when Haima or Panhaima ends with stacks left.
