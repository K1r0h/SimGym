using System;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.SimObjects;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Core.UserActions.Jobs;

// Black Mage's elemental gauge, Polyglot and MP, by the rules in ElementalGauge. The gauge's EnochianTimer is the time to
// the next Polyglot; Astral Fire and Umbral Ice have none. Foul and Xenoglossy spend theirs in JobActions.
internal sealed unsafe class BlackMageStateHandler : IUserActionHandler
{
    private const ushort Firestarter = 165, LucidDreaming = 1204;
    private const float ManaTickSeconds = 3f;

    private float nextPolyglot;
    private int mana = ElementalGauge.FullMana;
    private float nextManaTick = ManaTickSeconds;
    private bool manaIsOurs;
    // As of the last frame: the press that spends it is handled after it is gone.
    private bool firestarter;
    private bool wasDead;
    private int raisesSeen;

    public void OnScenarioStart()
    {
        nextPolyglot = 0f;
        mana = ElementalGauge.FullMana;
        nextManaTick = ManaTickSeconds;
        firestarter = false;
    }

    // The server never heard of the MP spent in here.
    public void OnStop()
    {
        if (!manaIsOurs) return;
        manaIsOurs = false;
        mana = ElementalGauge.FullMana;
        BattleCharaProxy.LocalPlayer.SetMana(BattleCharaProxy.LocalPlayer.MaxMana);
    }

    public void OnAction(ActionType actionType, uint actionId)
    {
        if (actionType != ActionType.Action || PlayerJob.Current != JobId.BlackMage) return;
        if (Plugin.Game?.Player is not { } player) return;
        using (var edit = JobGaugeEdit.Begin())
        {
            if (edit.Gauge == null) return;
            var before = Read(edit.Gauge, nextPolyglot, mana);
            Keep(edit.Gauge, before.After(actionId, Level, free: firestarter && actionId == ElementalGauge.FireIII, Plugin.Game.World.Party.InCombat));
            if (actionId == ElementalGauge.ParadoxSpell && before.Stance > 0) player.AddStatus(Firestarter).GrantedBy(player);
        }
        ShowMana();
    }

    public void OnTick(float deltaSeconds)
    {
        if (PlayerJob.Current != JobId.BlackMage || Plugin.Game?.Player is not { } player) return;
        firestarter = player.HasStatus(Firestarter);
        using (var edit = JobGaugeEdit.Begin())
        {
            if (edit.Gauge == null) return;
            // UNVERIFIED: that Polyglot goes too.
            if (player.Dead)
            {
                Keep(edit.Gauge, ElementalGauge.Fresh with { Mana = 0 });
                wasDead = true;
                BattleCharaProxy.LocalPlayer.SetMana(0);
                return;
            }
            if (wasDead)
            {
                wasDead = false;
                mana = player.TimesRaised != raisesSeen ? (int)SimCharacter.RaisedMana : ElementalGauge.FullMana;
                nextManaTick = ManaTickSeconds;
            }
            raisesSeen = player.TimesRaised;
            var gauge = Read(edit.Gauge, nextPolyglot, mana).Passed(deltaSeconds, Level);
            for (nextManaTick -= deltaSeconds; nextManaTick <= 0f; nextManaTick += ManaTickSeconds)
                gauge = gauge.ManaTick(player.HasStatus(LucidDreaming));
            Keep(edit.Gauge, gauge);
        }
        ShowMana();
    }

    // Every frame: status lists, and a multiplayer host's, carry an MP of their own.
    private void ShowMana()
    {
        var player = BattleCharaProxy.LocalPlayer;
        manaIsOurs = true;
        if (player.Mana != mana) player.SetMana((uint)mana);
    }

    private static int Level => Plugin.ObjectTable.LocalPlayer?.Level ?? 0;

    internal static ElementalGauge Read(JobGaugeManager* jgm, float nextPolyglot, int mana)
    {
        var g = &jgm->BlackMage;
        return new ElementalGauge(g->ElementStance, g->UmbralHearts, g->AstralSoulStacks, g->ParadoxActive, g->PolyglotStacks, nextPolyglot, mana);
    }

    private void Keep(JobGaugeManager* jgm, ElementalGauge gauge)
    {
        nextPolyglot = gauge.NextPolyglot;
        mana = gauge.Mana;
        Write(jgm, gauge);
    }

    internal static void Write(JobGaugeManager* jgm, ElementalGauge gauge)
    {
        var g = &jgm->BlackMage;
        g->ElementStance = (sbyte)gauge.Stance;
        g->EnochianActive = gauge.Enochian;
        g->UmbralHearts = (byte)gauge.Hearts;
        g->AstralSoulStacks = gauge.AstralSoul;
        g->ParadoxActive = gauge.Paradox;
        g->PolyglotStacks = (byte)gauge.Polyglot;
        g->EnochianTimer = (short)MathF.Ceiling(gauge.NextPolyglot * 1000f);
    }
}
