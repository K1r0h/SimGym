using System;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game.Ai;
using AnoMech.Core.Game.Party;
using static AnoMech.Scenarios.Fru.P5ParadiseRegained.FruP5PolarizingStrikes;

namespace AnoMech.Scenarios.Fru.P5ParadiseRegained;

// One for every region on purpose: the main tank's group southwest, tanks, melee, ranged and healers up front in turn, then across.
internal static class FruP5PolarizingStrikesAi
{
    public static void Run(AiManager ai, float castAt, float prepositionAt)
    {
        ai.Move(prepositionAt, () => ByRole(PolarizingPreposition), jitter: 0f, arrivalTime: castAt - 0.35f);
        ai.Move(castAt - 0.35f, () => ByRole(role => LineSpot(role, 0, dodged: false)), jitter: 0f, arrivalTime: castAt + LinesAimedAt(0));
        for (var round = 0; round < Rounds; round++)
        {
            var r = round;
            if (r > 0) ai.Move(castAt + LinesAt(r) - 1.4f, () => ByRole(role => LineSpot(role, r, dodged: false)), jitter: 0f, arrivalTime: castAt + LinesAimedAt(r));
            ai.Move(castAt + LinesAt(r) + 1.2f, () => ByRole(role => LineSpot(role, r, dodged: true)), jitter: 0f, arrivalTime: castAt + EchoAt(r));
        }
    }

    private static float LinesAimedAt(int round) => LinesAt(round) - 0.1f;

    private static int BaitOrder(PartyRole role) => role switch
    {
        PartyRole.MainTank or PartyRole.OffTank => 0,
        PartyRole.MeleeDpsA or PartyRole.MeleeDpsB => 1,
        PartyRole.PhysRangedDps or PartyRole.CasterDps => 2,
        _ => 3,
    };

    private static bool StartsWest(PartyRole role)
        => role is PartyRole.MainTank or PartyRole.RegenHealer or PartyRole.MeleeDpsA or PartyRole.PhysRangedDps;

    private static Vector3? PolarizingPreposition(PartyRole role)
        => BaitOrder(role) == 0 ? new Vector3(0f, 0f, -3.5f) : LineSpot(role, 0, dodged: false);

    private static Vector3? LineSpot(PartyRole role, int round, bool dodged)
    {
        var order = BaitOrder(role);
        var crossed = dodged ? order <= round : order < round;
        var sign = StartsWest(role) != crossed ? -1f : 1f;
        if (!dodged)
        {
            var depth = order == round ? 4f : 6f;
            return new Vector3(sign * depth, 0f, depth);
        }
        var next = order == Math.Min(round + 1, 3);
        return new Vector3(sign * (next ? 0.6f : 1.8f), 0f, next ? 6.2f : 8.5f);
    }

    private static IAiMove ByRole(Func<PartyRole, Vector3?> at)
        => AiMove.Create(Enum.GetValues<PartyRole>().Select(role => at(role) is { } p ? new Vector2(p.X, p.Z) : (Vector2?)null).ToArray()).NaturalOrder();
}
