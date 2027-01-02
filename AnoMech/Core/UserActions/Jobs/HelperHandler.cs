using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// The Automaton Queen and Living Shadow on the field, with their gauge timers. What they do to the boss's HP is
// DamageRace's, by the same table. Runs before JobActionHandler, which spends the battery.
internal sealed unsafe class HelperHandler : IUserActionHandler
{
    private const int QueenCost = 50;
    private const byte QueenIsOut = 2;   // MachinistGauge.TimerActive

    private SimPet? body;
    private readonly List<Helpers.Hit> toCome = [];
    private uint calledBy;
    private float since, leaves;

    public void OnScenarioStart() => Gone(dismiss: false);
    public void OnDeath() => Gone();
    public void OnRunEnd() => Gone();
    public void OnStop() => Gone();

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || Plugin.Game is not { } game) return;
        if (actionId == Helpers.QueenOverdrive && calledBy == Helpers.AutomatonQueen)
        {
            Hasten(game.World.DutyLevel);
            return;
        }
        if (Helpers.CalledBy(actionId, game.World.DutyLevel) is not { } kind) return;
        if (actionId == Helpers.AutomatonQueen) SpendAllBattery();
        calledBy = actionId;
        since = 0f;
        leaves = kind.Leaves;
        toCome.Clear();
        toCome.AddRange(kind.Hits);
        body = game.World.SpawnPet(kind.BaseId, kind.NameId);
        ShowTimer();
    }

    private void Hasten(int level)
    {
        toCome.Clear();
        toCome.AddRange(Helpers.Finish(level).Select(h => h with { At = since + h.At }));
        leaves = toCome[^1].At + 2f;
    }

    // She takes all there is, from 50 up; the sheet names only the 50, which JobActionHandler spends.
    private static void SpendAllBattery()
    {
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        edit.Gauge->Machinist.LastSummonBatteryPower = edit.Gauge->Machinist.Battery;
        edit.Gauge->Machinist.Battery = Math.Min(edit.Gauge->Machinist.Battery, (byte)QueenCost);
    }

    public void OnTick(float deltaSeconds)
    {
        if (calledBy == 0 || Plugin.Game is not { Player: { } player } game) return;
        since += deltaSeconds;
        var target = game.World.Children.OfType<SimEnemy>().Where(e => e.IsActive && e.Targetable)
            .MinBy(e => Vector3.Distance(e.Position, player.Position));
        if (body is { IsActive: true }) body.Fight(target);
        while (toCome.Count > 0 && since >= toCome[0].At - toCome[0].WindUp)
        {
            if (target is not null && body is { IsActive: true, PacketSpawnPending: false }) body.PlayAction(toCome[0].ActionId, target: target);
            toCome.RemoveAt(0);
        }
        if (since >= leaves) Gone();
        else ShowTimer();
    }

    private void Gone(bool dismiss = true)
    {
        if (calledBy == 0) return;
        since = leaves = 0f;
        ShowTimer();
        calledBy = 0;
        toCome.Clear();
        if (dismiss) body?.Despawn();
        body = null;
    }

    // UNVERIFIED in game: that the client's timers start from these seconds.
    private void ShowTimer()
    {
        using var edit = JobGaugeEdit.Begin();
        if (edit.Gauge == null) return;
        var left = MathF.Max(0f, leaves - since) * 1000f;
        if (calledBy == Helpers.LivingShadow) edit.Gauge->DarkKnight.ShadowTimer = (ushort)left;
        else if (calledBy == Helpers.AutomatonQueen)
        {
            edit.Gauge->Machinist.SummonTimeRemaining = (short)left;
            edit.Gauge->Machinist.TimerActive = (byte)(left > 0f ? edit.Gauge->Machinist.TimerActive | QueenIsOut : edit.Gauge->Machinist.TimerActive & ~QueenIsOut);
        }
    }
}
