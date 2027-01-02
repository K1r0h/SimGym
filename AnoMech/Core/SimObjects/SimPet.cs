using System;
using AnoMech.Core.Game;
using AnoMech.Core.Game.Geometry;
using AnoMech.Core.Game.Motion;
using AnoMech.Core.Native.Interfaces;

namespace AnoMech.Core.SimObjects;

// The player's own Carbuncle or faerie, which keeps by them, or a Queen or shadow that goes for the boss (Fight). No part of
// the party, and no enemy.
public sealed class SimPet : SimNpc
{
    private const float Reach = 2.5f, Speed = 7f, FightReach = 1f, FightSpeed = 12f, TurnSpeed = MathF.PI * 8f / 3f;

    public uint BNpcBaseId { get; }
    public bool StandsStill { get; private init; }

    private SimPet(IBattleCharaProxy proxy, uint baseId, SimWorld world)
        : base(proxy, world.Coordinates,
            self => new SimulatedMotion(() => self.Proxy, world.Coordinates, self.ActorControl, ObstacleField.Empty, TurnSpeed, npc: true))
        => BNpcBaseId = baseId;

    internal static SimPet? Spawn(uint baseId, uint nameId, SimWorld world, System.Numerics.Vector3? standsAt = null)
    {
        if (world.Party.Player is not { } player || !Natives.BattleCharas.LocalPlayer.Exists) return null;
        var at = new Placement(standsAt ?? player.Position + new System.Numerics.Vector3(1.5f, 0f, 1.5f), player.Rotation);
        var config = new EnemySpawnConfig(baseId, nameId, Level: world.DutyLevel, EnemyList: EnemyListMode.Never, Engaged: false, IsHostile: false,
            Placement: at, IsPlayersPet: true);
        if (Natives.BattleCharas.SpawnBattleNpcFromPacket(config, world.Coordinates.ToGlobal(at), out var entityId) is not { } chara) return null;
        var pet = new SimPet(chara, baseId, world) { StandsStill = standsAt is not null };
        pet.BeginPacketSpawn(entityId, at);
        if (standsAt is null) ((SimulatedMotion)pet.Motion).Follow(player, Speed, Reach);
        return pet;
    }

    private SimCharacter? goesFor;

    // Onto the boss, or back to the player while there is none. What it does there is the caller's.
    internal void Fight(SimEnemy? enemy)
    {
        SimCharacter? wanted = enemy ?? (SimCharacter?)Plugin.Game.World.Party.Player;
        if (ReferenceEquals(wanted, goesFor)) return;
        goesFor = wanted;
        ((SimulatedMotion)Motion).Follow(wanted, FightSpeed, enemy is null ? Reach : FightReach);
        ((SimulatedMotion)Motion).KeepFacing(enemy);
    }
}
