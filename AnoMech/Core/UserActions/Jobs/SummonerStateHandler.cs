using AnoMech.Core.Native.Implementations;
using FFXIVClientStructs.FFXIV.Client.Game;
using FFXIVClientStructs.FFXIV.Client.Game.Gauge;

namespace AnoMech.Core.UserActions.Jobs;

// Summoner's non-scalar gauge: the demi-summon trance (SummonTimer + the Phoenix/Solar-Bahamut
// "primed" bits), the elemental attunement (packed Attunement byte + AttunementTimer), and the
// two Aetherflow-stack bits. The Favor/Trance/Arcanum statuses are granted by the JobActions data
// table already — this only writes the SummonerGauge struct.
//
// Attunement is a packed byte: AttunementType = Attunement & 3, AttunementCount = Attunement >> 2.
//
// From the client's code: it runs both timers down itself, and bits 2-3 of the AetherFlags say which demi-summon is up
// while the timer runs and which comes next once it doesn't (bit 3 Solar Bahamut, else bit 2 Phoenix, else Bahamut).
internal sealed unsafe class SummonerStateHandler : IUserActionHandler
{
    // Attunement type codes (Attunement & 3). Ordered Fire/Earth/Wind = Ifrit/Titan/Garuda,
    // mirroring the summon and cost-type (72/73/74) ordering.
    private const byte Fire = 1;   // VERIFY in-game: Ifrit == type 1
    private const byte Earth = 2;  // VERIFY in-game: Titan == type 2
    private const byte Wind = 3;   // VERIFY in-game: Garuda == type 3

    // Bits 2-3: which demi-summon is up, or comes next.
    private const AetherFlags SummonState = AetherFlags.PhoenixPrimed | AetherFlags.SolarBahamutFirstPrimed;

    // Ruby, Topaz and Emerald Arcanum: each elemental can be summoned once after every demi-summon.
    private const AetherFlags Arcana = AetherFlags.IfritReady | AetherFlags.TitanReady | AetherFlags.GarudaReady;

    private const int SolarBahamutLevel = 100, PhoenixLevel = 80;

    // The demi-summon whose trance runs; null outside one.
    private AetherFlags? running;

    // The one after `state`. UNVERIFIED: which of the two Solar Bahamuts Bahamut comes after; the client doesn't tell them apart.
    internal static AetherFlags After(AetherFlags state, int level)
    {
        if (level < PhoenixLevel) return AetherFlags.None;
        if (level < SolarBahamutLevel) return state == AetherFlags.None ? AetherFlags.PhoenixPrimed : AetherFlags.None;
        return state switch
        {
            AetherFlags.SolarBahamutFirstPrimed => AetherFlags.None,
            AetherFlags.None => AetherFlags.SolarBahamutSecondPrimed,
            AetherFlags.SolarBahamutSecondPrimed => AetherFlags.PhoenixPrimed,
            _ => AetherFlags.SolarBahamutFirstPrimed,
        };
    }

    // A pull at level 100 opens with Solar Bahamut.
    internal static AetherFlags First(int level) => level < SolarBahamutLevel ? AetherFlags.None : AetherFlags.SolarBahamutFirstPrimed;

    private static int Level => Plugin.Game?.World.DutyLevel ?? SolarBahamutLevel;

    // UNVERIFIED: that a death starts the demi-summons over.
    public void OnDeath() => OnScenarioStart();

    public void OnScenarioStart()
    {
        running = null;
        if (PlayerJob.Current != JobId.Summoner) return;
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge != null) edit.Gauge->Summoner.AetherFlags = First(Level);
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action) return;
        if (PlayerJob.Current != JobId.Summoner) return;
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Summoner;

        switch (actionId)
        {
            // Demi-summon trances → 15s SummonTimer + the matching summon-state bits.
            case 7427:  // Summon Bahamut
            case 3581:  // Dreadwyrm Trance (pre-70)
                Trance(g, AetherFlags.None); break;
            case 25831: // Summon Phoenix
                Trance(g, AetherFlags.PhoenixPrimed); break;
            case 36992: // Summon Solar Bahamut: the one that was primed
                Trance(g, (g->AetherFlags & SummonState) == AetherFlags.SolarBahamutSecondPrimed
                    ? AetherFlags.SolarBahamutSecondPrimed : AetherFlags.SolarBahamutFirstPrimed);
                break;

            // Elemental summons → set attunement (type + count) and refresh its 30s timer.
            // Ifrit grants 2, Titan/Garuda grant 4. Base + level-90 "II" ids both resolve here.
            case 25805: case 25838: Attune(g, Fire, 2); g->AetherFlags &= ~AetherFlags.IfritReady; break;   // Summon Ifrit / Ifrit II
            case 25806: case 25839: Attune(g, Earth, 4); g->AetherFlags &= ~AetherFlags.TitanReady; break;  // Summon Titan / Titan II
            case 25807: case 25840: Attune(g, Wind, 4); g->AetherFlags &= ~AetherFlags.GarudaReady; break;   // Summon Garuda / Garuda II

            // Attunement spenders (Gemshine/Precious Brilliance and their aspected forms) → -1 count.
            case 25883: case 25884:                     // Gemshine / Precious Brilliance
            case 25808: case 25809: case 25810:         // Ruby / Topaz / Emerald Ruin (sub-72)
            case 25811: case 25812: case 25813:         // Ruby / Topaz / Emerald Ruin II (sub-72)
            case 25817: case 25818: case 25819:         // Ruby / Topaz / Emerald Ruin III (sub-72)
            case 25814: case 25815: case 25816:         // Ruby / Topaz / Emerald Outburst (sub-72)
            case 25823: case 25824: case 25825:         // Ruby / Topaz / Emerald Rite
            case 25827: case 25828: case 25829:         // Ruby / Topaz / Emerald Disaster
            case 25832: case 25833: case 25834:         // Ruby / Topaz / Emerald Catastrophe
                SpendAttunement(g); break;

            // Aetherflow: Energy Drain / Siphon grant 2 stacks (both bits); Fester/Painflare/Necrotize spend 1.
            // VERIFY in-game: the AetherFlags Aetherflow1/2 bits are SMN's 2 Aetherflow stacks.
            case 16508: case 16510:                     // Energy Drain / Energy Siphon
                g->AetherFlags |= AetherFlags.Aetherflow; break;
            case 181: case 3578: case 36990:            // Fester / Painflare / Necrotize
                SpendAetherflow(g); break;
        }
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.Summoner) return;
        using var edit = JobGaugeEdit.Begin();
        var jgm = edit.Gauge;
        if (jgm == null) return;
        var g = &jgm->Summoner;

        if (running is { } over && g->SummonTimer == 0)
        {
            running = null;
            g->AetherFlags = (g->AetherFlags & ~SummonState) | After(over, Level);
        }
        if (g->AttunementTimer == 0 && g->AttunementCount > 0)
        {
            g->AttunementCount = 0;
            g->AttunementType = 0;
        }
    }

    private void Trance(SummonerGauge* g, AetherFlags state)
    {
        running = state;
        g->SummonTimer = 15000;
        g->AetherFlags = (g->AetherFlags & ~SummonState) | state | Arcana;
    }

    private static void Attune(SummonerGauge* g, byte type, byte count)
    {
        g->AttunementType = type;
        g->AttunementCount = count;
        g->AttunementTimer = 30000;
    }

    private static void SpendAttunement(SummonerGauge* g)
    {
        int count = g->AttunementCount;
        if (count <= 0) return;
        count--;
        if (count == 0) { g->AttunementType = 0; g->AttunementTimer = 0; }
        g->AttunementCount = (byte)count;
    }

    private static void SpendAetherflow(SummonerGauge* g)
    {
        if ((g->AetherFlags & AetherFlags.Aetherflow2) != 0) g->AetherFlags &= ~AetherFlags.Aetherflow2;
        else g->AetherFlags &= ~AetherFlags.Aetherflow1;
    }
}
