# TEA Real Damage & Bot Mitigation — Draft Notes

## 1. Numbers Not Taken Straight From `table.txt`

No damage numbers were invented. Every non-zero `HitDamage` entry in `TeaP1Damage`..`TeaP4Damage` is taken directly from `table.txt` (at the table's 1k resolution). Gaps and caveats:

- **Roles absent from `table.txt` left as `default`**:
  - Boss auto-attacks (`LivingLiquidAttack`, `LiquidHandAttack`, `CruiseChaserAttack`, `BruteJusticeAttack`, `AlexanderPrimeAttack`, `PerfectAlexanderAttack`): tank only (`Healer` and `Dps` are `default`, unlike FRU's estimated ratios).
  - `JagdDollAttack`: DPS only (`Tank` and `Healer` are `default`).
  - Tankbusters and tank-baited hits (`FluidSwing`, `FluidStrike`, `Drainage`, `EarthMissileIce`, `HiddenMine`, `FlarethrowerCone`, `DoubleRocketPunch`, `ChasteningHeat`, `DivineSpear`, `OrdainedCapitalPunishmentHit`, `OrdainedPunishment`): tank only (`Healer` and `Dps` are `default`).
  - `CrashingWave`: healer and DPS only (`Tank` is `default`, as tanks never soak water stacks in these kills).
  - `PlaintOfSolidarity` at `[3]` (Inception 3-player stack): tank and DPS only (`Healer` is `default`, falling back to `Hits` from P4).
- **`LeavesOneHp` instead of `Hits`**: `ActionId.PhotonHit` (`18487`) is placed in `LeavesOneHp` (matching `HellsJudgment` in FRU P3) because `table.txt`'s `40k [25-46] / 29k / 32k` is just each role's current HP minus 1.
- **`Stacks` headcounts that `table.txt` cannot split (`UNVERIFIED`)**:
  - `CrashingWave` (`18496`): table mixes 3-, 4-, and 5-player stacks in one row (`[17-26]` / `[17-27]`); keyed under `[3]` only.
  - `CrashingThunder` (`18497`): keyed under `[2]`; other headcounts kill via `Distribution.Exactly(2)` and aren't in the table.
  - `DoubleRocketPunch` (`18503`): keyed under `[2]`; solo `[1]` kills via `Distribution.Stack(2)` and isn't in the table.
  - `PlaintOfSolidarity` (`18530`): `[3]` comes from FFLogs phase 5 (Inception), while `[4]` (and fallback `Hits`) uses FFLogs phase 6, which mixes 4-player (Alpha) and 4/5-player (Beta) stacks (`[16-22]`).
  - `IncineratingHeat` (`19025`): keyed under `[8]`; `< 8` kills via `Distribution.Stack(8)` and isn't split in the table (H `[26-31]`, D `[26-32]`).
  - `CollectiveReprobation` (`18573`): table mixes 3- and 4-player stacks (`[11-18]` / `[17-26]` / `[17-27]`); keyed under `[4]` only.
  - `OrdainedCapitalPunishmentHit` (`18579`): table mixes 2-tank shared (`~27k`, median) and 1-tank solo invuln (`~53k`, p90) in `[25-53]`; keyed under `[2]` only, solo `[1]` isn't separated.
  - `IrresistibleGrace` (`18580`): keyed under `[8]`; `< 8` kills via `Distribution.Stack(8)` and isn't split in the table.

## 2. Uncertainties and Caveats

### Wide Percentile Ranges (Mixed Cases)
- **`ProteanWaveTornadoInvisible` (`18870`, P1)**: Tank `104k [11-110]` mixes first-wave hits taken with Fluid Swing's Water Resistance Down II (invulned, ~104-110k) and clean second-wave hits (~11k). Because `DamageProfile` holds one tank number per action id, a tank baiting the second tornado wave without an invuln will currently eat `104k` raw. Healer `[8-20]` is also wide.
- **`HandOfPain` (`18477`, P1)**: `[2-54]` / `[3-85]` / `[3-87]` mixes even-HP hits (2k/3k/3k) with HP-gap penalties. Median is right for SimGym since both bosses stay even.
- **`Splash` (`18866`, P1)**: Healer `[2-8]` and DPS `[3-8]` are wide (likely shields or uninverted mitigation in the logs).
- **`Drainage` (`18471`, P1)** and **`HiddenMine` (`18514`, P2)**: moderately wide (`[36-46]` and `[28-42]`).
- **`PlaintOfSurety` (`18531`, I2/P3/P4)**: wide across all three appearances (I2 `5k [3-9] / 4k [0-7] / 4k [3-8]`, P3 `3k [0-11] / 3k [3-9]`, P4 `0k [0-18] / 0k [0-8] / 0k [0-6]`). Currently `TeaActions.PlaintOfSurety` marks passed hits `Harmless.Showing(shown)`, so `DamageEffect.TryHit` zeroes the damage anyway (note: putting `18531` in `Hits` causes `TryHit` to emit `0` flytext instead of `Showing(1)`/`Showing(6)`).
- **`AlphaSwordP3` (`18539`) and `FlarethrowerP3` (`18540`, I2/P3)**: both share their ids between Temporal Stasis and Inception. Placed in `TeaI2Damage` where all three roles have tighter samples (`18540`: `14k [10-15] / 23k [18-23] / 23k [18-25]`); P3's `18540` row is much wider (`9k [2-15] / 15k [6-23] / 14k [8-23]`), while P3's `18539` has tighter healer samples (`22k [21-23]`).
- **`DivineSpear` (`19074`, P3)**: Tank `191k [40-201]` mixes Magic Vulnerability Up hits (~191k, invulned — which `TeaP3AlexanderPrimeAi` does) with clean tank-swap hits (~40k). A human tank who swaps instead of invulning will still take `191k` raw because `DamageProfile` has no per-vuln multiplier outside `Places`.
- **`SuperJumpLanding` (`18506`, P2/P3)**: placed in `TeaP3Damage` (all three roles present). Tank `29k [23-30]` is with Physical Vulnerability Up from Inception; clean tank damage is `UNVERIFIED` (Healer/DPS `8k` match P2's `D 8k [7-8]`).
- **`Tetrashatter` (`19080`, P3)**: `[2-20] / [3-13] / [3-15]` is distance falloff. `TeaActions.TetrashatterEffect` still checks lethality from distance, but survivors take the flat median (`6k/3k/3k`) rather than a distance-scaled hit.
- **`JWave` (`18551`, P3)**: `[5-15] / [8-20] / [9-21]` mixes escalating stacks of Brute Justice's `DamageUpStacking`. `DamageProfile` applies the flat median (`9k/14k/15k`) to every wave.
- **`IndividualReprobation` (`18572`, P4)** and **`JJump` (`18565`, P4)**: wide tails (`[13-22]/[19-25]/[19-24]` and `[2-11]/[12-20]/[13-19]`).
- **`OrdainedCapitalPunishmentHit` (`18579`, P4)**: `DamageModel.DecidesFor` returns `true` even on a solo (`count == 1`) understacked hit, so until `[1]` is separated from `[2]` (`~53k` p90), a solo hit uses `27k` per hit instead of `~53k`.

### Level 80 Action & Trait Uncertainties (`UNVERIFIED`)
- **Duration traits (Lv 98)**: `Reprisal`, `Feint`, and `Addle` last 10 s at level 80 (15 s is a level 98 trait). All plans place them within 10 s of the target hit, though `JobActions.cs` currently applies 15 s.
- **Recast/strength traits (Lv 88+)**:
  - `Troubadour`: treated as 120 s recast (90 s is Lv 88 `Enhanced Troubadour`); whether its reduction at Lv 80 is 10% or 15% is `UNVERIFIED` (`Mitigation.cs` applies 15%).
  - `DeploymentTactics`: treated as 120 s recast (90 s is Lv 88 `Enhanced Deployment Tactics`, `UNVERIFIED`).
  - `Recitation`: treated as 90 s recast (60 s is Lv 98 `Enhanced Recitation`).
  - `DivineBenison`: treated as 1 charge / 30 s (2nd charge is Lv 88 `Enhanced Divine Benison`).
  - `Intervention`: `SupportEffects.Intervention` grants Knight's Resolve and Knight's Benediction unconditionally (Lv 82 trait in game, `UNVERIFIED` for Lv 80).
  - `PlenaryIndulgence`: whether the 10% mitigation on Confession applies at Lv 80 is `UNVERIFIED`.
  - `DivineVeil`: whether the self-triggering shield applies at Lv 80 is `UNVERIFIED`.
- **Omitted Lv 80 actions**: `PassageOfArms` (no `BotMitigation` facing/hold support), `Asylum` (uses `AuraHandler`, not `BotMitigation.Areas`), `Equilibrium` (HoT is Lv 84; direct heal not modelled in `JobActions`), `Mantra` / `NaturesMinne` (healing-received buffs not scaled in `HealModel`). `Consolation` is used directly (respecting 120 s Seraph windows) since Summon Seraph is not modelled.

### Engine / Scenario Interactions Outside `Scenarios/Tea`
- **`DoppelHealth.cs` and `HealModel` / `Mitigation` scaling**: `DoppelHealth` hardcodes level-100 max HP (`233k / 146k / 162k`) instead of TEA's level-80 pools (`~46.5k / 29.3k / 32.3k`), and `HealerBot` casts level-100 spells (`MedicaIII`, `Concitation`, `Aquaveil`). Both live outside `Scenarios/Tea` and were left untouched.
- **Private helper casts vs `Reprisal`/`Feint`/`Addle`**: TEA scenarios spawn private helper `SimEnemy` instances rather than using `CastFromHelper`, so `helper.ActsFor` is the helper itself. Enemy debuffs on the boss only reduce casts fired directly by the boss (e.g., `Cascade`, `Splash`, `Whirlwind`, `DoubleRocketPunch`, `ChasteningHeat`, `MegaHoly`, `OrdainedPunishment`, `IrresistibleGrace`), not helper-cast hits (`CrashingWave`, `CrashingThunder`, `JWave`, `IndividualReprobation`, `CollectiveReprobation`, `OrdainedCapitalPunishmentHit`). Party buffs and shields are scheduled for all helper-cast hits.
- **P3 Divine Judgment timing under damage checks**: `DivineJudgmentRaidwide` is scheduled with `world.Damage.AfterPhase`, so if Alexander Prime dies early when damage checks are on, `EndPhase` drops `Reach.Phase` mitigation presses scheduled at `280-283.5 s`. Tank LB3 (`TeaP3AlexanderPrimeAi`) still fires on `AfterPhase`.
- **Full Pull cooldown carryover**: `BotMitigation` schedules each leg independently without carrying cooldown state across phase transitions (e.g., I1 -> P2 or I2 -> P3).

## 3. Hits in `table.txt` SimGym Doesn't Have (or Leaves to Rules)

- **`16152 Superbolide`** (FFLogs phases 1, 5, 6): Gunbreaker player self-damage, not an enemy action.
- **`500000 Combined DoTs tick`** (FFLogs phase 3, `1k [1-1]` across all roles, `n=781/517/1003`, `t [15..60]`): FFLogs' synthetic aggregate DoT id. Almost certainly Final Decree Nisi (`2222/2223/2137/2138`), possibly with rare `Frostbite`/`Sludge` clips. Omitted from `TeaP2Damage.Ticks` because `500000` does not identify individual status ids and `TeaP2BjCcScenario` applies Nisi via `AddStatus` (which bypasses `DamageModel.StartTicks`).
- **`18869 Protean Wave`** (`ActionId.ProteanWaveTornadoVisible`, P1, `T n=4 raw=55k [52-55]`): tanks invulning the visible tornado protean. Left out of `TeaP1Damage` because `TeaActions.ProteanWaveTornadoVisible` is `LethalShortOfAnInvuln` and goes by the rules.

## 4. Hits SimGym Has That `table.txt` Lacks

### Survivable / Partial-Survival Hits Missing From `table.txt`
- **P1**: `ActionId.HandOfPrayer` (`18475`) — raidwide when bosses are apart (absent from the 24 kills, which got Parting and killed before a second Hand).
- **P3**:
  - `ActionId.ElectromagneticBurst` (`18548`) — overlapping Plasmasphere blasts (lethal to the two poppers, survivable raidwide to the rest).
  - `ActionId.Burst` (`18547`) — unpopped Plasmasphere raidwide (lethal to its holder, survivable to the rest).
  - `ActionId.TetrashatterFail` (`18525`) — failed crystal distance-falloff blast.
  - `TeaActions.AetheroplasmUnshrunk` (shares `ActionId.Aetheroplasm` `18546`; `table.txt` only has shrunk orbs).

### Fail / Lethal Hits Intentionally Left to Rules
- **P1**: `CascadeEnrage` (`18867`), `ProteanWaveTornadoVisible` (`18869`), `ProteanWaveBossVisible` (`18466`), `ProteanWaveHelperVisible` (`18468`), `ProteanWaveBossInvisible` (`18467`), `ExhaustOverload` (`18463`), `Outburst` (`18474`), `Sluice` (`18865`), `ReducibleComplexityTooHigh`, `HandOfPartingApart`, `HandOfPrayerTogether`, `Dropsy` (`289`).
- **I1**: `HawkBlaster` (`18480`).
- **P2**: `EyeOfTheChakram` (`18517`), `HawkBlasterP2` (`18481`), `SpinCrusher` (`19058`), `Enumeration` (`18512`, fail-only in SimGym via `Targets.Enumeration(3)`), `DrainageP2` (`18500`), `PunishingWave` (`18498`), `PunishingThunder` (`18499`), `EarthMissile` (`18510`), `HiddenMinefield` (`18513`), `HiddenMineShrapnel` (`18515`), `PropellerWind` (`18482`), `FinalSentence` (`18493`), `FinalSentenceEnrage` (`18518`), `EternalDarknessP2` (`18490`), `SevereContamination` (`18891`), `ApocalypticRayHit` (`18508`), `WhirlwindEmpowered`, `Frostbite` (`285`), `Sludge` (`287`).
- **P3**: `SacramentInception` (`18527`), `SacramentWormhole` (`18519`), `Confession` (`18538`), `EternalDarknessP3` (`18549`), `DivineJudgmentEnrage` (`19030`), `PlaintOfSeverityPoweredUp`, `PlaintOfSolidarityPoweredUp`, `Bleeding` (`320`).
- **P4**: `PerfectAlexanderAttackUnswapped`, `OrdainedMotionFail` (`18560`), `OrdainedStillnessFail` (`18561`), `DivineRetributionLight` (`18562`), `DivineRetributionDark` (`18563`), `Faithlessness` (`19073`), `Sacrament` (`18569`), `RadiantSacrament` (`18566`), `AlmightyJudgmentBlast` (`18576`).
