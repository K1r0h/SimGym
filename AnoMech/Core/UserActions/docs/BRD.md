# Bard (BRD)

_✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate (pure damage/heal/mitigation, or a native game button-swap)._

## Actions
| Action | ID | Status | Note |
|--------|----|:------:|------|
| Heavy Shot | 97 | ➖ | Upgraded to Burst Shot. |
| Straight Shot | 98 | ➖ | Upgraded to Refulgent Arrow. |
| Raging Strikes | 101 | ✅ | |
| Venomous Bite | 100 | ✅ | DoT (124, 45s) on the target; upgraded to Caustic Bite. |
| Bloodletter | 110 | ✅ | A Mage's Ballad Repertoire runs its recast on by a charge (BardStateHandler). |
| Repelling Shot | 112 | ➖ | |
| Quick Nock | 106 | ➖ | Upgraded to Ladonsbite. |
| Wide Volley | 36974 | ✅ | Consumes Hawk's Eye/Barrage. |
| Windbite | 113 | ✅ | DoT (129, 45s) on the target; upgraded to Stormbite. |
| Mage's Ballad | 114 | ✅ | Song Gauge (BardStateHandler); every 3s with DoTs up, 80% to refund a Bloodletter charge. |
| The Warden's Paean | 3561 | ⚠️ | Cleanses; otherwise its barrier (866), which doesn't stop the next debuff. |
| Barrage | 107 | ✅ | Barrage (128) + Resonant Arrow Ready. |
| Army's Paeon | 116 | ✅ | Song Gauge; every 3s with DoTs up, 80% for a Repertoire (max 4), each 4% off recasts through HasteHandler, not yet seen in game. |
| Rain of Death | 117 | ➖ | |
| Battle Voice | 118 | ✅ | 141 on the party. |
| The Wanderer's Minuet | 3559 | ✅ | Song Gauge; every 3s with DoTs up, 80% for a Repertoire (max 3, gates Pitch Perfect). |
| Pitch Perfect | 7404 | ✅ | Spends all Repertoire. |
| Empyreal Arrow | 3558 | ✅ | A Repertoire for the song playing. |
| Iron Jaws | 3560 | ✅ | 35% Hawk's Eye; renews the DoTs already on its target. |
| Sidewinder | 3562 | ➖ | |
| Troubadour | 7405 | ✅ | 1934 on the party, 15%. |
| Caustic Bite | 7406 | ✅ | DoT (1200, 45s) on the target; 35% Hawk's Eye. DoTs deal no damage in the sim. |
| Stormbite | 7407 | ✅ | DoT (1201, 45s) on the target; 35% Hawk's Eye. DoTs deal no damage in the sim. |
| Nature's Minne | 7408 | ✅ | 1202 on the party. |
| Refulgent Arrow | 7409 | ✅ | Consumes Hawk's Eye/Barrage. |
| Shadowbite | 16494 | ✅ | Consumes Hawk's Eye/Barrage. |
| Burst Shot | 16495 | ✅ | 35% Hawk's Eye. |
| Apex Arrow | 16496 | ✅ | Spends all Soul Voice; Blast Arrow Ready from 80. |
| Ladonsbite | 25783 | ✅ | 35% Hawk's Eye. |
| Blast Arrow | 25784 | ✅ | Consumes Blast Arrow Ready. |
| Radiant Finale | 25785 | ✅ | 2964 on the party; takes the Codas. |
| Heartbreak Shot | 36975 | ➖ | |
| Resonant Arrow | 36976 | ✅ | Consumes Resonant Arrow Ready. |
| Radiant Encore | 36977 | ✅ | Consumes Radiant Encore Ready. |

## Traits
| Trait | Status | Note |
|-------|:------:|------|
| Enhanced Empyreal Arrow | ✅ | Empyreal Arrow gives the song's Repertoire. |
| Enhanced Army's Paeon | ✅ | Army's Muse (1932, 10s: 1/2/4/12% by stacks) on the next song, Army's Ethos (1933, 30s) if the Paeon runs out. Not yet seen in game. |
| Bite Mastery II | ✅ | Adds 35% Hawk's Eye to Caustic/Stormbite/Iron Jaws. |
| Soul Voice | ✅ | +5 Soul Voice per Repertoire from level 80 (UNVERIFIED in game). |
| Minstrel's Coda | ✅ | A Coda per song (UNVERIFIED in game). |

## Role actions
Leg Graze, Second Wind, Foot Graze, Peloton, Head Graze, Arm's Length — all ➖.

## Not simulated
- **Nature's Minne and The Warden's Paean** show, but healing isn't simulated and the Paean stops no debuff.
