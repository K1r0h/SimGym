# Dark Knight (DRK)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Hard Slash | 3617 | ➖ | Linear combo state handled generically. |
| Syphon Strike | 3623 | ✅ | +600 MP as a combo (after Hard Slash). |
| Unleash | 3621 | ➖ | AoE combo starter. |
| Grit | 3629 | ✅ | Tank stance (743), kept through deaths and restarts. |
| Release Grit | 32067 | ✅ | Ends the stance. |
| Unmend | 3624 | ✅ | 5s off Shadowstride's recast. |
| Souleater | 3632 | ✅ | +20 Blood (combo). |
| Flood of Darkness | 16466 | ✅ | Darkside (751). |
| Blood Weapon | 3625 | ✅ | +10 Blood and +600 MP per weaponskill or spell. |
| Shadow Wall | 3636 | ✅ | Mitigation. |
| Stalwart Soul | 16468 | ✅ | +20 Blood (combo). |
| Edge of Darkness | 16467 | ✅ | Darkside (751); consumes Dark Arts. |
| Dark Mind | 3634 | ✅ | 746. |
| Living Dead | 3638 | ✅ | 810; Walking Dead (811) with the hit that would have killed. |
| Salted Earth | 3639 | ✅ | 749, which Salt and Darkness needs up; its circle. |
| Shadowstride | 36926 | ➖ | |
| Abyssal Drain | 3641 | ✅ | +600 MP. |
| Carve and Spit | 3643 | ✅ | +600 MP. |
| Bloodspiller | 7392 | ✅ | Spends 50 Blood (CostGauges). |
| Quietus | 7391 | ✅ | Spends 50 Blood (CostGauges). |
| Dark Missionary | 16471 | ✅ | 1894 on the party. |
| Delirium | 7390 | ✅ | 3836 and Blood Weapon (742), +10 Blood and +600 MP per stack. |
| The Blackest Night | 7393 | ✅ | 1178; Dark Arts (the gauge flag) once a hit uses it up. |
| Flood of Shadow | 16469 | ✅ | Darkside (751); consumes Dark Arts. |
| Edge of Shadow | 16470 | ✅ | Darkside (751); consumes Dark Arts. |
| Living Shadow | 16472 | ✅ | Scorn (3837); Esteem fights on the field (`Helpers.cs`). |
| Oblation | 25754 | ✅ | 2682. |
| Salt and Darkness | 25755 | ➖ | |
| Shadowbringer | 25757 | ➖ | Needs Darkside, which the client reads off the gauge timer; it follows the status. |
| Shadowed Vigil | 36927 | ✅ | 3835 + 3902. |
| Scarlet Delirium | 36928 | ✅ | Consumes Delirium stack; route step +1 (DrkDeliriumStep). |
| Comeuppance | 36929 | ✅ | Route step 1→2. |
| Torcleaver | 36930 | ✅ | Ends route (step −2). |
| Impalement | 36931 | ✅ | Consumes Delirium stack (AoE swap). |
| Disesteem | 36932 | ✅ | Consumes Scorn (3837). |

## Traits
| Trait | Status | Note |
|-------|:------:|------|
| Enhanced Blackblood | ✅ | +10 Blood per weaponskill or spell under Blood Weapon (742). |

## MP
The generic `PlayerManaHandler`: costs from the sheet (Edge/Flood of Shadow 3,000, The Blackest Night 3,000), the 3-second
tick, Lucid Dreaming. Restores: Syphon Strike and Stalwart Soul +600 as combos; Carve and Spit and Abyssal Drain +600;
Scarlet Delirium, Comeuppance and Torcleaver +200 each; Blood Weapon (742), one stack per weaponskill or spell that lands,
+600 each (Delirium grants the same stacks). Dark Arts (the gauge flag) waives the next Edge/Flood's MP cost. UNVERIFIED in game: the MP bar
and greyed-out buttons.

## Role actions
Provoke ✅ takes a boss whose scenario tracks who holds it, and Shirk ✅ gives it to the other tank. Rampart ✅, Reprisal ✅ (on the enemies in range). Low Blow, Interject — ➖. Arm's Length ✅ against knockbacks it works on.

## Not simulated
- **Delirium route encoding** (`DrkDeliriumStep`) unconfirmed in-game.
- UNVERIFIED in game: how Esteem looks, when it appears and leaves, its timer, and its attacks at level 80.
