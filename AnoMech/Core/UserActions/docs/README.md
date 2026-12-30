# UserActions coverage — overview

How completely the `UserActions` module resolves each job's **client-observable, non-damage**
behaviour (job gauges, status grants/procs, combo advancement, button swaps, cast interrupts), and what
it mitigates (`Mitigation.cs`). Healing amounts are out of scope: the sim has no HP.

Two layers resolve a player's own actions client-side:
- **Data table** (`JobActions.cs`) — per-action scalar gauge writes, status grants, linear-combo
  gates, proc chances, status clears, gauge spends (`CostGauges`, keyed on `(job, costType)`), and
  passive/decay gauges (`TimedGauges`) and gauge timers that last as long as a status (`StatusGauges`).
- **Per-job state handlers** (`Jobs/<Job>StateHandler.cs`, one `IUserActionHandler` each) — the
  non-scalar gauge state a scalar can't hold: bitfields, packed bytes, enums, arrays. Present for
  SAM (Sen/Kaeshi), BLM (elemental gauge), SMN (trance/attunement), AST (cards), MNK (beast
  chakra/nadi), PCT (canvas/motifs), DNC (dance steps), VPR (serpent/dread combos).

- **Support effects** (`SupportEffects.cs`) — defensives, heals and utility a plain grant can't express:
  party and area buffs, barriers that come back or turn into something. `StatusReactions` runs what a hit
  brings about, `AuraHandler` the areas, `HeldActionHandler` what ends as the player moves.

One doc per job in this folder lists every action with a ✅/⚠️/❌/➖ mark and a short list of what
doesn't work. Marks: ✅ works · ⚠️ partial · ❌ not simulated · ➖ nothing to simulate.

## Per-job state

| Job | Remaining gaps |
|-----|----------------|
| DRG | none |
| GNB | Gnashing route timer ring |
| BLM | Ley Lines: no circle on the ground, no faster casts |
| DNC | Esprit from the party |
| PCT | reach of the Starry Muse landscape |
| SMN | pets |
| VPR | Last Lash press count unconfirmed |
| RDM | Verflare/Verholy certain procs |
| PLD | Cover takes no hits over |
| SGE | none |
| WHM | none |
| SAM | Meditate's Kenki amount is a guess |
| WAR | none |
| MCH | Automaton Queen |
| DRK | Walking Dead asks for no healing |
| MNK | Chakra from crits (Deep Meditation, Enhanced Brotherhood) |
| BRD | The Warden's Paean stops no debuff |
| RPR | Immortal Sacrifice on a fixed rhythm |
| SCH | Aetherpact; pets |
| AST | card encoding unverified |
| NIN | Ten Chi Jin doesn't grey out a spent mudra |

## Recurring open gaps

- **Areas on the ground have no picture**: Ley Lines, Sacred Soil, Asylum, Salted Earth, Doton, Earthly Star, Liturgy of the
  Bell and the Starry Muse landscape. The server spawns an AreaObject for them (object kind 11; UNVERIFIED: its base id is a
  row of the VFX sheet, 377 for Ley Lines, 1770 Sacred Soil, 1771 Asylum); the sim only ever spawns event objects (kind 7).
- **MP** is simulated for every job. BLM keeps its own rules in `ElementalGauge`; the others go through
  `PlayerManaHandler`: costs from the Action sheet (cost type 3; Paladin spells halved from level 64),
  the 3-second tick (200, +550 under Lucid Dreaming), the job restores in `PlayerManaHandler.Restores`,
  Recitation, Freecure and Dark Arts waiving an MP cost, Thin Air waiving the next spell that costs MP,
  and a full pool on death, a run's end and leaving.
  UNVERIFIED in game: the MP bar and greyed-out buttons.
- **Barriers have no HP**: any hit but an auto-attack uses a whole one up. What a barrier in potency is worth
  comes from level 100 logs, a median, without crits.
- **Online**: the host gets a peer's mitigation, but not a barrier's own size (Shake It Off, Intervention,
  Recitation) nor what a hit turns it into (Haima, Dark Arts, Addersting, Tengentsu).
- **Cast-time enablers** — Swiftcast (all casters/healers), BLM Triplecast, and RDM Acceleration are
  granted and consumed by `CastTimeHandler`; cast time is client-side, so the granted status makes the
  next cast instant. One enabler is consumed per spell in priority order Acceleration → Dualcast →
  Swiftcast. **RDM Dualcast** is granted (on cast completion) and consumed like the others, but the
  client ignores a granted Dualcast status for cast time, so `CastTimeHandler` answers the client's
  cast-time query (`GetAdjustedCastTime`) with 0 for the next spell itself. Lightspeed is answered
  the same way. The client doesn't apply Circle of Power (738) by itself, to casts or recasts. UNVERIFIED: whether it
  does Presence of Mind (157) and Inspiration (3689); every cast logs both times and the haste statuses up
  (`[CastTime]`), which settles it.
  (SCH Seraphism, WHM Divine Caress, and AST Neutral Sect / Earthly Star / Macrocosmos are now wired.)
- **NIN mudras are tracked by the plugin** — the native Ten/Chi/Jin → Ninjutsu selector reads an
  internal ordered-sequence value FFXIVClientStructs never exposes, so `NinjaStateHandler` keeps the
  sequence and answers the client's action-id query (`GetAdjustedActionId`) with the jutsu.
- **Handler gauge encodings unverified in-game** — the state handlers write documented CS fields, but
  the exact packed-bit/enum constants the game's `GetAdjustedActionId` reads can't be confirmed without
  running the client (SMN attunement type codes, AST card sets, MNK blitz window, VPR
  `SerpentComboState` layout, PCT creature-cycle, DNC step-array HUD write).
