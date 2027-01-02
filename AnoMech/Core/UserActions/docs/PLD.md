# Paladin (PLD)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Fast Blade | 9 | ➖ | Combo advancement is generic. |
| Fight or Flight | 20 | ✅ | Fight or Flight (76) + Goring Blade Ready (3847). |
| Riot Blade | 15 | ✅ | Combo; +1,000 MP when it continues Fast Blade (Chivalry). |
| Total Eclipse | 7381 | ➖ | AoE combo starter. |
| Shield Bash | 16 | ➖ | Stun on target. |
| Iron Will | 28 | ✅ | Tank stance (79), kept through deaths and restarts. |
| Release Iron Will | 32065 | ✅ | Ends the stance. |
| Shield Lob | 24 | ➖ | Ranged enmity. |
| Rage of Halone | 21 | ➖ | Combo finisher; no self-status. |
| Spirits Within | 29 | ✅ | +500 MP. |
| Sheltron | 3542 | ✅ | Spends 50 Oath (generic cost pass). |
| Sentinel | 17 | ✅ | Mitigation. |
| Prominence | 16457 | ✅ | Divine Might (2673), Combo-gated on Total Eclipse→Prominence; +500 MP as a combo (Enhanced Prominence). |
| Cover | 27 | ✅ | −50 Oath; an enemy's hit on the covered one lands on the Paladin within 20y (Cover.cs). |
| Circle of Scorn | 23 | ➖ | AoE + DoT on enemies. |
| Hallowed Ground | 30 | ✅ | 82. |
| Bulwark | 22 | ✅ | 77, blocks everything. |
| Goring Blade | 3538 | ✅ | Consumes Goring Blade Ready (3847). |
| Divine Veil | 3540 | ✅ | 1362, a tenth of the Paladin's max HP on everybody. |
| Clemency | 3541 | ➖ | Heal; costs 4,000 MP (generic). |
| Royal Authority | 3539 | ✅ | Atonement Ready (1902) + Divine Might (2673), Combo-gated on Riot Blade→Royal Authority. |
| Intervention | 7382 | ✅ | −50 Oath; 1174, 2675, 2676 on the target: 10%, or 20% under Rampart or Guardian. |
| Holy Spirit | 7384 | ✅ | Divine Might first and alone, then Requiescat; costs 2,000 MP (generic). |
| Intervene | 16461 | ➖ | Gap closer, native charges. |
| Requiescat | 7383 | ✅ | Requiescat (1368, 4 stk) + Confiteor Ready (3019). |
| Passage of Arms | 7385 | ✅ | Passage of Arms (1175) until moving, turning or acting; Arms Up (1176) on the party behind. |
| Holy Circle | 16458 | ✅ | As Holy Spirit. |
| Atonement | 16460 | ✅ | Consumes Atonement Ready (1902) + grants Supplication Ready (3827). |
| Supplication | 36918 | ✅ | Consumes Supplication Ready (3827) + grants Sepulchre Ready (3828); +400 MP. |
| Sepulchre | 36919 | ✅ | Consumes Sepulchre Ready (3828); ends chain; +400 MP. |
| Confiteor | 16459 | ✅ | Consumes Confiteor Ready (3019) + Requiescat stack; sets route step 1. |
| Holy Sheltron | 25746 | ✅ | −50 Oath; 2674, 2675, 2676. |
| Expiacion | 25747 | ✅ | +500 MP. |
| Blade of Faith | 25748 | ✅ | Consumes Requiescat stack; route step 2. |
| Blade of Truth | 25749 | ✅ | Consumes Requiescat stack; route step 3. |
| Blade of Valor | 25750 | ✅ | Blade of Honor Ready (3831) + consumes Requiescat stack; resets route. |
| Guardian | 36920 | ✅ | 3829 + barrier 3830. |
| Imperator | 36921 | ✅ | Requiescat upgrade: Requiescat (1368, 4 stk) + Confiteor Ready (3019). |
| Blade of Honor | 36922 | ✅ | Consumes Blade of Honor Ready (3831). |

## Traits
Oath Mastery: +5 Oath per landed auto-attack (`JobActions.AutoAttacks`); Oath is seeded to 100 at scenario start (`JobActions.StartingResources`). Otherwise no trait gaps — the enhancement traits (Enhanced Fight or Flight, Divine Magic Mastery, Enhanced Prominence, Sword Oath, Enhanced Requiescat, Enhanced Blade of Valor) fold into their action rows; the rest are potency or native upgrades (➖).

## MP
The generic `PlayerManaHandler`: costs from the sheet (Holy Spirit 2,000, Holy Circle 2,000, Clemency 4,000, Confiteor and
the three Blades 2,000; Divine Magic Mastery halves every spell's cost from level 64), the 3-second tick, Lucid Dreaming.
Restores: Riot Blade +1,000 and Prominence +500 as combos; Spirits Within and Expiacion +500; Atonement, Supplication and
Sepulchre +400. UNVERIFIED in game: the MP bar and greyed-out buttons.

## Role actions
Provoke ✅ takes a boss whose scenario tracks who holds it, and Shirk ✅ gives it to the other tank. Rampart ✅, Reprisal ✅ (on the enemies in range). Low Blow, Interject — ➖. Arm's Length ✅ against knockbacks it works on.

## Not simulated
- **Cover** takes every hit over; the few attacks that ignore it aren't known for FRU and TEA.
- **Confiteor route step values unconfirmed in-game** (`PldConfiteorStep`).
