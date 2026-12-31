using System.Collections.Generic;
using System.Linq;
using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.SimObjects;

namespace AnoMech.Core.Game;

// Plays the server's side of the enemy list: a Hater packet about once a second with every
// listed enemy, so an enemy joins or leaves the list up to a second after it qualifies, as in
// retail. The game resolves each name when the packet lands, so the resend also fills in an
// enemy whose actor arrived after the previous one.
public sealed class EnemyList
{
    private const float SendInterval = 1f;

    // For an enemy without an enmity list.
    private const byte PlayerEnmity = 100;

    private readonly List<Hater> haters = new();
    private float untilNextSend;
    private bool sentAny;

    private readonly List<Hater> party = new();
    private float untilNextParty;
    private (uint Enemy, SimCharacter? Top) sentParty;

    public void Tick(IEnumerable<SimEnemy> enemies, SimCharacter? player, float deltaSeconds)
    {
        var listed = enemies as IReadOnlyCollection<SimEnemy> ?? enemies.ToList();
        TickParty(listed, deltaSeconds);
        untilNextSend -= deltaSeconds;
        if (untilNextSend > 0f) return;
        untilNextSend = SendInterval;

        haters.Clear();
        foreach (var enemy in listed)
            if (enemy.IsActive && enemy.InEnemyList && enemy.EntityId != 0)
                haters.Add(new Hater(enemy.EntityId, enemy.Enmity is { } list && player is not null ? (byte)(100 * list.ShareOf(player)) : PlayerEnmity));

        // Nobody else sends one in the inn, so an empty list only needs sending once.
        if (haters.Count == 0 && !sentAny) return;
        Natives.HaterList.Receive(haters);
        sentAny = haters.Count > 0;
    }

    // The party's enmity on whichever enemy the player has targeted. Right away on another target or a new leader.
    private void TickParty(IReadOnlyCollection<SimEnemy> enemies, float deltaSeconds)
    {
        untilNextParty -= deltaSeconds;
        var target = Natives.HaterList.PlayerTarget;
        var enemy = target == 0 ? null : enemies.FirstOrDefault(e => e is { IsActive: true, Dead: false, Enmity: not null } && e.EntityId == target);
        var now = (enemy?.EntityId ?? 0, enemy?.Enmity?.Top);
        if (now == sentParty && (untilNextParty > 0f || enemy is null)) return;
        untilNextParty = SendInterval;
        sentParty = now;
        party.Clear();
        if (enemy is { Enmity: { } list })
            foreach (var who in list.Ranked)
                if (who.EntityId != 0) party.Add(new Hater(who.EntityId, (byte)(100 * list.ShareOf(who))));
        Natives.HaterList.ReceiveParty(now.Item1, party);
    }

    public void Clear()
    {
        if (sentParty.Enemy != 0) Natives.HaterList.ReceiveParty(0, []);
        sentParty = default;
        untilNextParty = 0f;
        if (sentAny) Natives.HaterList.Receive([]);
        haters.Clear();
        untilNextSend = 0f;
        sentAny = false;
    }
}
