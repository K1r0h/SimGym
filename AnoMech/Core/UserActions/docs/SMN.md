# Summoner (SMN)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Ruin / Ruin II / Ruin III | 163/172/3579 | ➖ | |
| Physick | 16230 | ➖ | |
| Summon Carbuncle | 25798 | ➖ | server-side pet |
| Radiant Aegis | 25799 | ✅ | 2702, a barrier of 20% max HP. |
| Aethercharge | 25800 | ✅ | Readies the three elemental summons; upgrades to Summon Bahamut. |
| Gemshine | 25883 | ✅ | spends 1 Attunement; native swap to aspected Rite keys on the gauge we write |
| Precious Brilliance | 25884 | ✅ | AoE attunement spender |
| Outburst | 16511 | ➖ | AoE nuke |
| Ruin IV | 7426 | ✅ | consumes Further Ruin (2701) |
| Energy Drain | 16508 | ✅ | +2 Aetherflow + Further Ruin (2701, 60s) |
| Energy Siphon | 16510 | ✅ | +2 Aetherflow + Further Ruin (2701, 60s) |
| Fester | 181 | ✅ | spends 1 Aetherflow |
| Painflare | 3578 | ✅ | spends 1 Aetherflow |
| Necrotize | 36990 | ✅ | spends 1 Aetherflow |
| Summon Ifrit / Ifrit II | 25805/25838 | ✅ | Fire Attunement (2) + Ifrit's Favor (2724); favor granted on the II id |
| Summon Titan / Titan II | 25806/25839 | ✅ | Earth Attunement (4) |
| Summon Garuda / Garuda II | 25807/25840 | ✅ | Wind Attunement (4) + Garuda's Favor (2725); favor granted on the II id |
| Ruby/Topaz/Emerald Ruin (I–III) | 25808–25813, 25817–25819 | ✅ | sub-72 aspected Gemshine forms; spends 1 Attunement |
| Ruby/Topaz/Emerald Outburst | 25814/25815/25816 | ✅ | sub-74 aspected AoE forms; spends 1 Attunement |
| Ruby/Topaz/Emerald Rite | 25823/25824/25825 | ✅ | spends 1 Attunement; Topaz Rite → Titan's Favor (2853) |
| Ruby/Topaz/Emerald Disaster | 25827/25828/25829 | ✅ | spends 1 Attunement |
| Ruby/Topaz/Emerald Catastrophe | 25832/25833/25834 | ✅ | spends 1 Attunement; Topaz Catastrophe → Titan's Favor (2853) |
| Dreadwyrm Trance | 3581 | ✅ | Dreadwyrm Trance (3228, 15s) + summon-timer gauge |
| Astral Impulse / Astral Flare | 25820/25821 | ➖ | in-trance nuke; gate we set |
| Deathflare | 3582 | ➖ | in-trance; gate we set |
| Astral Flow | 25822 | ✅ | native swap per trance/favor; all gates set |
| Searing Light | 25801 | ✅ | 2703 on the party; Ruby's Glimmer. |
| Summon Bahamut | 7427 | ✅ | Dreadwyrm Trance (3228) + summon-timer gauge |
| Enkindle Bahamut | 7429 | ➖ | pet damage |
| Summon Phoenix | 25831 | ✅ | Firebird Trance; Everlasting Flight (1868) on the party around. |
| Fountain of Fire / Brand of Purgatory | 16514/16515 | ➖ | in-trance nuke; gate we set |
| Rekindle | 25830 | ✅ | 2704, then Undying Flame (2705). |
| Enkindle Phoenix | 16516 | ➖ | pet damage |
| Crimson Cyclone | 25835 | ✅ | consumes Ifrit's Favor; grants Crimson Strike Ready (4403) |
| Crimson Strike | 25885 | ✅ | consumes Crimson Strike Ready |
| Mountain Buster | 25836 | ✅ | consumes Titan's Favor |
| Slipstream | 25837 | ✅ | consumes Garuda's Favor |
| Searing Flash | 36991 | ✅ | consumes Ruby's Glimmer |
| Lux Solaris | 36997 | ✅ | consumes Refulgent Lux; heal |
| Summon Solar Bahamut | 36992 | ✅ | Refulgent Lux (3874, 30s) + summon-timer gauge (solar primed bits) |
| Umbral Impulse / Umbral Flare / Sunflare | 36994/36995/36996 | ➖ | in-trance nuke; solar gauge we set |
| Luxwave | 36993 | ➖ | pet-window nuke |
| Enkindle Solar Bahamut | 36998 | ➖ | pet damage |

## Traits
All potency or native button-swaps → ➖.

## Role actions
Addle ✅ (1203 on the enemy), Lucid Dreaming ✅, Surecast ✅. Sleep — ➖. Swiftcast ✅ (167 → next spell instant).

## MP
The generic `PlayerManaHandler`: costs from the sheet, the 3-second tick, Lucid Dreaming. No job action restores MP.
UNVERIFIED in game: the MP bar and greyed-out buttons.

## Not simulated
- **Attunement and Arcanum codes** assumed, not confirmed in-game.
- **The demi-summons' look and attacks**; Everlasting Flight comes from the Summoner's own position.
