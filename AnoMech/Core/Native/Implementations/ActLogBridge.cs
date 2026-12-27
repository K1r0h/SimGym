using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using AnoMech.Core.Native.Interfaces;
using Dalamud.Plugin.Ipc;
using Lumina.Excel.Sheets;

namespace AnoMech.Core.Native.Implementations;

// Writes the sim's packets into IINACT's network log as FFXIV_ACT_Plugin lines, so log readers (cactbot)
// see the fight: the packets go straight to the game's per-opcode handlers, past IINACT's packet hook.
// Needs IINACT's "IINACT.WriteLogLine" IPC; without it every call is a no-op. IINACT adds the type,
// timestamp and hash, so each line here is the fields after the timestamp.
internal static class ActLogBridge
{
    private const uint NoTarget = 0xE0000000;
    private const int StartsCasting = 20;
    private const int Ability = 21;
    private const int AoeAbility = 22;
    private const int WasDefeated = 25;
    private const int GainsEffect = 26;
    private const int HeadMarker = 27;
    private const int LosesEffect = 30;
    private const int Tether = 35;
    private const int DirectorControl = 33;
    private const int StartsCastingExtra = 263;
    private const int ActorSetPos = 271;
    private const int ActorControlExtra = 273;

    // Sims start mid-fight, so the cast a log reader keys a phase on may never happen. First cast of a sim's
    // mechanic -> the skipped cast to announce before it (cactbot's FRU phase tracker).
    private static readonly Dictionary<uint, uint> PhaseOpeners = new()
    {
        [0x9D05] = 0x9CFF, // Diamond Dust <- Quadruple Slap (p2-dd)
        [0x9D4A] = 0x9D49, // Ultimate Relativity <- Hell's Judgment (p3-ur)
        [0x9D6D] = 0x9D36, // Darklit Dragonsong <- Materialization (p4-dld)
    };
    private static readonly HashSet<uint> openersSent = new();

    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private static ICallGateSubscriber<int, string, bool>? writer;
    private static bool unavailable;
    private static DateTime retryAfter = DateTime.MinValue;

    // Last status list seen per entity: (status id, source) -> remaining time.
    private static readonly Dictionary<uint, Dictionary<(ushort, uint), float>> statuses = new();

    // The name each entity id was placed under first this pull.
    private static readonly Dictionary<uint, string> placedAs = new();

    // The sim gives a later boss the entity id of an earlier one, which retail never does. Cactbot keeps placements by
    // id, so the new boss's model state would read as the old one's (FRU phase 1's safe spot, called again in phase 2).
    internal static bool TookOverId(uint entityId, string name)
        => name.Length > 0 && placedAs.TryGetValue(entityId, out var first) && first != name;

    // A spawn is placed a few frames before its actor, and so its name, is there.
    internal static void NotePlaced(uint entityId, string name)
    {
        if (name.Length > 0) placedAs.TryAdd(entityId, name);
    }

    internal static void ForgetPlaced() => placedAs.Clear();

    private static void Write(int type, string line)
    {
        if (unavailable && DateTime.UtcNow < retryAfter) return;
        try
        {
            writer ??= Plugin.PluginInterface.GetIpcSubscriber<int, string, bool>("IINACT.WriteLogLine");
            writer.InvokeFunc(type, line);
            unavailable = false;
        }
        catch (Exception)
        {
            // IINACT missing, too old, or not loaded yet: try again in a few seconds.
            unavailable = true;
            retryAfter = DateTime.UtcNow.AddSeconds(5);
        }
    }

    private static ICallGateSubscriber<bool, bool>? simulatorRunning;
    private static DateTime nextReport = DateTime.MinValue;
    private const double ReportEverySeconds = 5;

    // IINACT keeps the lines of a stay in a log of their own, so they never end up in an upload of real pulls.
    // Repeated during the stay: IINACT may be reloaded meanwhile, and drops a report that stops coming.
    public static void ReportStay(bool inside)
    {
        nextReport = DateTime.UtcNow.AddSeconds(ReportEverySeconds);
        try
        {
            simulatorRunning ??= Plugin.PluginInterface.GetIpcSubscriber<bool, bool>("IINACT.SetSimulatorRunning");
            simulatorRunning.InvokeFunc(inside);
        }
        catch (Exception)
        {
            // IINACT missing or without the split.
        }
    }

    public static void TickStay()
    {
        if (DateTime.UtcNow >= nextReport) ReportStay(true);
    }

    // The director's wipe line (ActorControl 4000000F). Cactbot only resets its per-pull data on entering
    // combat, and a wipe line seen in combat only ends it; the sim restarts without leaving combat, so the
    // second line is what resets it.
    public static void NewPull()
    {
        statuses.Clear();
        openersSent.Clear();
        ForgetPlaced();
        Write(DirectorControl, "80030000|4000000F|00|00|00|00");
        Write(DirectorControl, "80030000|4000000F|00|00|00|00");
    }

    // ── Lookups ─────────────────────────────────────────────────────────────

    private static string Clean(string s) => s.Replace('|', '❘').Replace('\r', ' ').Replace('\n', ' ');

    private static string ActorName(uint entityId)
    {
        if (entityId == 0 || entityId == NoTarget) return "";
        var obj = Plugin.ObjectTable.SearchByEntityId(entityId);
        return obj == null ? "" : Clean(obj.Name.TextValue);
    }

    private static (Vector3 Pos, float Heading, uint Hp, uint MaxHp, uint Mp, uint MaxMp) ActorState(uint entityId)
    {
        if (entityId == 0 || entityId == NoTarget) return default;
        var obj = Plugin.ObjectTable.SearchByEntityId(entityId);
        if (obj == null) return default;
        if (obj is Dalamud.Game.ClientState.Objects.Types.ICharacter c)
            return (obj.Position, obj.Rotation, c.CurrentHp, c.MaxHp, c.CurrentMp, c.MaxMp);
        return (obj.Position, obj.Rotation, 0, 0, 0, 0);
    }

    private static string ActionName(uint id)
        => Plugin.DataManager.GetExcelSheet<Lumina.Excel.Sheets.Action>().TryGetRow(id, out var row)
            ? Clean(row.Name.ExtractText()) : "";

    private static string StatusName(uint id)
        => Plugin.DataManager.GetExcelSheet<Status>().TryGetRow(id, out var row)
            ? Clean(row.Name.ExtractText()) : "";

    // ACT's x/y are the ground plane (game X/Z), z is height.
    private static string Pos(Vector3 p, float heading)
        => string.Format(Inv, "{0:0.00}|{1:0.00}|{2:0.00}|{3:0.00}", p.X, p.Z, p.Y, heading);

    // ── Lines ───────────────────────────────────────────────────────────────

    public static void Cast(uint sourceId, ActorCastData cast)
    {
        if (cast.Unlogged) return;
        var targetId = cast.Target?.ObjectId ?? NoTarget;
        if (targetId == 0) targetId = NoTarget;
        var src = ActorState(sourceId);
        var pos = Pos(cast.Position, cast.Rotation == 0 ? src.Heading : cast.Rotation);
        // A full phase casts the opener itself.
        openersSent.Add(cast.ActionId);
        if (PhaseOpeners.TryGetValue(cast.ActionId, out var opener) && openersSent.Add(opener))
            // No source name: phase trackers match the id alone, while the cast's own trigger (Quadruple Slap's
            // tank buster call) also wants the boss name, so it stays quiet.
            Write(StartsCasting, string.Format(Inv, "{0:X8}||{1:X}|{2}|{3:X8}||0.000|{4}",
                sourceId, opener, ActionName(opener), NoTarget, pos));
        Write(StartsCasting, string.Format(Inv, "{0:X8}|{1}|{2:X}|{3}|{4:X8}|{5}|{6:0.000}|{7}",
            sourceId, ActorName(sourceId), cast.ActionId, ActionName(cast.ActionId),
            targetId, ActorName(targetId), cast.CastTime, pos));
        // Cast location (ground-targeted AoEs); cactbot reads e.g. Icicle Impact spawn directions from this.
        Write(StartsCastingExtra, string.Format(Inv, "{0:X8}|{1:X4}|{2}", sourceId, cast.ActionId, pos));
    }

    public static void Effect(uint sourceId, ActionEffectData effect, uint sequence)
    {
        if (effect.Unlogged) return;
        var targets = effect.Targets;
        var name = ActionName(effect.ActionId);
        var src = ActorState(sourceId);
        var srcState = string.Format(Inv, "{0}|{1}|{2}|{3}|||{4}", src.Hp, src.MaxHp, src.Mp, src.MaxMp, Pos(src.Pos, src.Heading));
        var count = targets?.Count ?? 0;
        if (count == 0)
        {
            WriteAbility(Ability, sourceId, effect.ActionId, name, NoTarget, srcState, sequence, 0, 0);
            return;
        }
        for (var i = 0; i < count; i++)
            WriteAbility(count > 1 ? AoeAbility : Ability, sourceId, effect.ActionId, name,
                targets![i].Id.ObjectId, srcState, sequence, i, count);
    }

    private static void WriteAbility(int type, uint sourceId, uint actionId, string name, uint targetId,
                                     string srcState, uint sequence, int index, int count)
    {
        var tgt = ActorState(targetId);
        var tgtState = targetId == NoTarget
            ? "|||||||||"
            : string.Format(Inv, "{0}|{1}|{2}|{3}|||{4}", tgt.Hp, tgt.MaxHp, tgt.Mp, tgt.MaxMp, Pos(tgt.Pos, tgt.Heading));
        // 8 flag/value pairs: no damage numbers, consumers only key on ids, names and positions.
        const string effects = "0|0|0|0|0|0|0|0|0|0|0|0|0|0|0|0";
        // Trailing fields 47-53 (owner, display type, action/animation id, lock time, rotation): cactbot's
        // capturing Ability regexes (e.g. FRU Sinbound Holy rotation) require the full latest-format line.
        Write(type, string.Format(Inv, "{0:X8}|{1}|{2:X}|{3}|{4:X8}|{5}|{6}|{7}|{8}|{9:X8}|{10}|{11}||||{2:X}|{2:X}|0.600|0000",
            sourceId, ActorName(sourceId), actionId, name, targetId, ActorName(targetId),
            effects, tgtState, srcState, sequence, index, count));
    }

    public static void StatusList(uint entityId, IReadOnlyList<StatusSlot> list)
    {
        var now = new Dictionary<(ushort, uint), float>();
        foreach (var s in list)
            if (s.StatusId != 0) now[(s.StatusId, s.SourceEntityId)] = s.RemainingTime;
        statuses.TryGetValue(entityId, out var before);
        before ??= new Dictionary<(ushort, uint), float>();
        var target = ActorState(entityId);

        foreach (var s in list)
        {
            if (s.StatusId == 0) continue;
            var key = (s.StatusId, s.SourceEntityId);
            // New, or reapplied (the timer jumped up).
            if (before.TryGetValue(key, out var old) && s.RemainingTime <= old + 0.5f) continue;
            var source = ActorState(s.SourceEntityId);
            Write(GainsEffect, string.Format(Inv, "{0:X}|{1}|{2:0.00}|{3:X8}|{4}|{5:X8}|{6}|{7:X2}|{8}|{9}",
                s.StatusId, StatusName(s.StatusId), s.RemainingTime, s.SourceEntityId, ActorName(s.SourceEntityId),
                entityId, ActorName(entityId), s.Param & 0xFF, target.MaxHp, source.MaxHp));
        }
        foreach (var (key, _) in before)
        {
            if (now.ContainsKey(key)) continue;
            Write(LosesEffect, string.Format(Inv, "{0:X}|{1}|0.00|{2:X8}|{3}|{4:X8}|{5}|00",
                key.Item1, StatusName(key.Item1), key.Item2, ActorName(key.Item2), entityId, ActorName(entityId)));
        }
        statuses[entityId] = now;
    }

    // Enemies only: the sim moves its players in ways the server never would. A walk is another line
    // (270), which nothing reads yet.
    public static void SetPos(uint entityId, Vector3 position, float rotation)
    {
        if (entityId >> 28 != 4) return;
        NotePlaced(entityId, ActorName(entityId));
        Write(ActorSetPos, SetPosLine(entityId, position, rotation));
    }

    internal static string SetPosLine(uint entityId, Vector3 position, float rotation)
        => string.Format(Inv, "{0:X8}|{1:0.0000}|00|00|{2:0.0000}|{3:0.0000}|{4:0.0000}",
            entityId, rotation, position.X, position.Z, position.Y);

    internal static string ControlExtraLine(uint entityId, uint category, uint arg1, uint arg2, uint arg3, uint arg4)
        => string.Format(Inv, "{0:X8}|{1:X4}|{2:X}|{3:X}|{4:X}|{5:X}", entityId, category, arg1, arg2, arg3, arg4);

    // The killer stays unknown, as retail writes it for some deaths.
    internal static string DefeatLine(uint entityId, string name)
        => string.Format(Inv, "{0:X8}|{1}|{2:X8}|", entityId, name, NoTarget);

    // ActorControl categories that have a log line of their own.
    public static void ActorControl(uint entityId, uint category, uint arg1, uint arg2, uint arg3, uint arg4)
    {
        switch (category)
        {
            case 0x0E when entityId >> 28 == 4: // death animation; a party member's would count as a real death
                Write(WasDefeated, DefeatLine(entityId, ActorName(entityId)));
                break;
            case 0x22: // head marker: arg1 = lockon id
                Write(HeadMarker, string.Format(Inv, "{0:X8}|{1}|0000|0000|{2:X4}|0000|0000|0000",
                    entityId, ActorName(entityId), arg1));
                break;
            case 0x23: // tether: arg2 = tether id, arg3 = target
                Write(Tether, string.Format(Inv, "{0:X8}|{1}|{2:X8}|{3}|0000|0000|{4:X4}|{2:X8}|000F|0000",
                    entityId, ActorName(entityId), arg3, ActorName(arg3), arg2));
                break;
            case 0x3F: // model state: arg1 = the state
                if (!TookOverId(entityId, ActorName(entityId))) Write(ActorControlExtra, ControlExtraLine(entityId, category, arg1, arg2, arg3, arg4));
                break;
        }
    }
}
