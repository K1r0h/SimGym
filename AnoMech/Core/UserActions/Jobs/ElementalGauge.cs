using System;

namespace AnoMech.Core.UserActions.Jobs;

// Black Mage's elemental gauge and MP, and what the server does to them from level 70 on: no game client needed.
// Stance: Astral Fire above 0, Umbral Ice below. NextPolyglot: seconds, 0 while Enochian is down.
internal readonly record struct ElementalGauge(int Stance, int Hearts, int AstralSoul, bool Paradox, int Polyglot, float NextPolyglot, int Mana)
{
    public const uint Fire = 141, FireII = 147, HighFireII = 25794, FireIII = 152, FireIV = 3577;
    public const uint Blizzard = 142, BlizzardII = 25793, HighBlizzardII = 25795, BlizzardIII = 154, BlizzardIV = 3576;
    public const uint Freeze = 159, Flare = 162, FlareStar = 36989, Despair = 16505, Scathe = 156;
    public const uint UmbralSoul = 16506, Transpose = 149, Manafont = 158, ParadoxSpell = 25797, Amplifier = 25796;

    public const int FullMana = 10000;
    public const float PolyglotSeconds = 30f;
    private const int FlareMinimum = 800;

    public static ElementalGauge Fresh => new() { Mana = FullMana };

    public bool Enochian => Stance != 0;

    public static int MaxPolyglot(int level) => level >= 98 ? 3 : level >= 80 ? 2 : level >= 70 ? 1 : 0;

    // Thunderhead comes with gaining Astral Fire or Umbral Ice, or changing between them.
    public static bool GainsAspect(int stance, uint actionId)
    {
        var after = StanceAfter(stance, actionId, inCombat: true);
        return after != 0 && Math.Sign(after) != Math.Sign(stance);
    }

    // free: Fire III under Firestarter.
    public ElementalGauge After(uint actionId, int level, bool free, bool inCombat)
    {
        var next = this with { Stance = StanceAfter(Stance, actionId, inCombat), Mana = Math.Clamp(Mana - Cost(actionId, free), 0, FullMana) };
        switch (actionId)
        {
            case Fire or FireII or HighFireII or FireIII or FireIV when Stance > 0 && !free:
                next = next with { Hearts = Math.Max(Hearts - 1, 0) };
                break;
            case Flare:
                next = next with { Hearts = 0 };
                break;
            case BlizzardIV or Freeze when Stance < 0:
                next = next with { Hearts = 3 };
                break;
            case UmbralSoul when Stance < 0:
                next = next with { Hearts = inCombat ? Math.Min(Hearts + 1, 3) : 3 };
                break;
            case Manafont:
                next = next with { Hearts = 3, Paradox = level >= 90, Mana = FullMana };
                break;
            case ParadoxSpell:
                next = next with { Paradox = false };
                break;
            case Amplifier:
                next = next with { Polyglot = Math.Min(Polyglot + 1, MaxPolyglot(level)) };
                break;
        }

        if (actionId is Blizzard or BlizzardII or HighBlizzardII or BlizzardIII or BlizzardIV or Freeze or UmbralSoul)
            next = next with { Mana = Math.Min(next.Mana + (actionId == UmbralSoul && !inCombat ? FullMana : IceMana(Stance)), FullMana) };
        if (level >= 100)
            next = actionId switch
            {
                FireIV => next with { AstralSoul = Math.Min(AstralSoul + 1, 6) },
                Flare => next with { AstralSoul = Math.Min(AstralSoul + 3, 6) },
                FlareStar => next with { AstralSoul = 0 },
                _ => next,
            };
        return next.Settled(this, level);
    }

    // What follows from the stance the action left.
    private ElementalGauge Settled(ElementalGauge before, int level)
    {
        // UNVERIFIED: that the hearts go too.
        if (Stance == 0) return this with { Hearts = 0, AstralSoul = 0, Paradox = false, NextPolyglot = 0f };
        var marked = level >= 90 && (before.Stance == 3 && Stance < 0 || before is { Stance: -3, Hearts: 3 } && Stance > 0);
        return this with
        {
            Paradox = Paradox || marked,
            AstralSoul = Stance > 0 ? AstralSoul : 0,
            NextPolyglot = MaxPolyglot(level) == 0 ? 0f : NextPolyglot > 0f ? NextPolyglot : PolyglotSeconds,
        };
    }

    // The timer starts over at the most stacks too, where the new one is lost.
    public ElementalGauge Passed(float seconds, int level)
    {
        if (!Enochian || MaxPolyglot(level) == 0) return this with { NextPolyglot = 0f };
        var left = (NextPolyglot > 0f ? NextPolyglot : PolyglotSeconds) - seconds;
        var gained = 0;
        for (; left <= 0f; left += PolyglotSeconds) gained++;
        return this with { NextPolyglot = left, Polyglot = Math.Max(Polyglot, Math.Min(Polyglot + gained, MaxPolyglot(level))) };
    }

    // The server's tick, every 3s. Under Astral Fire there is none, Lucid Dreaming's included.
    public ElementalGauge ManaTick(bool lucidDreaming)
        => Stance > 0 ? this : this with { Mana = Math.Min(Mana + 200 + (lucidDreaming ? 550 : 0), FullMana) };

    private static int StanceAfter(int stance, uint actionId, bool inCombat) => actionId switch
    {
        Fire => stance < 0 ? 0 : Math.Min(stance + 1, 3),
        Blizzard => stance > 0 ? 0 : Math.Max(stance - 1, -3),
        FireII or HighFireII or FireIII => 3,
        BlizzardII or HighBlizzardII or BlizzardIII => -3,
        Flare or Despair or Manafont when stance > 0 => 3,
        UmbralSoul when stance < 0 => inCombat ? Math.Max(stance - 1, -3) : -3,
        Transpose => -Math.Sign(stance),
        _ => stance,
    };

    // By the stance the spell was cast in, so Blizzard III out of Astral Fire gives nothing.
    private static int IceMana(int stance) => stance switch { -3 => 10000, -2 => 5000, -1 => 2500, _ => 0 };

    private int Cost(uint actionId, bool free) => actionId switch
    {
        FireIII when free => 0,
        FireIII => FireCost(2000),
        Fire or FireIV => FireCost(800),
        FireII or HighFireII => FireCost(1500),
        // Two thirds with a heart, down to what the button asks for.
        Flare => Hearts > 0 ? Math.Max(Mana * 66 / 100, FlareMinimum) : Mana,
        Despair => Mana,
        ParadoxSpell => Stance > 0 ? 1600 : 0,
        Scathe => 800,
        Blizzard when Stance == 0 => 400,
        BlizzardII or HighBlizzardII or BlizzardIII when Stance == 0 => 800,
        _ => 0,
    };

    // UNVERIFIED for Fire II and High Fire II, which go by the tooltip.
    private int FireCost(int cost) => Stance < 0 ? 0 : Stance > 0 && Hearts == 0 ? 2 * cost : cost;
}
