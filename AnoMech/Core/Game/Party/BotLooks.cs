using System;
using System.Linq;

namespace AnoMech.Core.Game.Party;

// Values are the game's Race rows, Random aside.
public enum BotLookChoice
{
    Random = 0,
    Hyur = 1,
    Elezen = 2,
    Lalafell = 3,
    Miqote = 4,
    Roegadyn = 5,
    AuRa = 6,
    Hrothgar = 7,
    Viera = 8,
}

// A body as character creation makes it: the CustomizeData bytes of the same names.
public sealed record BotLook(
    byte Race, byte Tribe, byte Sex, byte Height, byte Face, byte Hair, byte SkinColor, byte HairColor, byte EyeColor,
    byte Eyebrows, byte Eyes, byte Nose, byte Jaw, byte Mouth, byte FurPattern, byte Muscle, byte EarsOrTail, byte Bust)
{
    public static readonly BotLook Default = new(Race: 3, Tribe: 5, Sex: 1, Height: 50, Face: 1, Hair: 1, SkinColor: 1, HairColor: 1, EyeColor: 1,
        Eyebrows: 1, Eyes: 0, Nose: 1, Jaw: 1, Mouth: 0, FurPattern: 1, Muscle: 50, EarsOrTail: 1, Bust: 50);
}

// What the bots look like. Drawn once per stay, so everybody keeps their face through restarts.
public static class BotLooks
{
    private const int Races = 8;
    private const int Colors = 192;
    private const byte Hrothgar = (byte)BotLookChoice.Hrothgar;
    private const byte Helions = 13;
    private const int ShibaPartyOneIn = 25;

    // Skin and hair colour rows.
    private static readonly (byte Fur, byte Hair)[] Shibas = [(168, 136), (95, 159)];

    private static BotLook[]? looks;
    private static BotLookChoice drawnFor;

    public static BotLook For(PartyRole role)
    {
        var choice = Plugin.Config.BotLooks;
        if (looks is null || drawnFor != choice)
        {
            looks = Party(choice, Random.Shared);
            drawnFor = choice;
        }
        return looks[(int)role];
    }

    public static void NewStay() => looks = null;

    internal static BotLook[] Party(BotLookChoice choice, Random rng)
    {
        var shibas = choice == BotLookChoice.Random && rng.Next(ShibaPartyOneIn) == 0;
        return Enum.GetValues<PartyRole>().Select((_, i) => shibas ? Shiba(Shibas[i % Shibas.Length], rng) : Draw(choice, rng)).ToArray();
    }

    // Ranges every tribe and sex of the race has in CharaMakeType; hair only from the first styles, which nothing unlocks.
    internal static BotLook Draw(BotLookChoice choice, Random rng)
    {
        var race = choice == BotLookChoice.Random ? (byte)(rng.Next(Races) + 1) : (byte)choice;
        var hrothgar = race == Hrothgar;
        return new(
            Race: race,
            Tribe: (byte)(race * 2 - rng.Next(2)),
            Sex: (byte)rng.Next(2),
            Height: Between(0, 100),
            Face: hrothgar ? Between(5, 8) : Between(1, 4),
            Hair: hrothgar ? Between(9, 24) : Between(1, race == (byte)BotLookChoice.Viera ? 17 : 12),
            SkinColor: (byte)rng.Next(Colors),
            HairColor: (byte)rng.Next(Colors),
            EyeColor: (byte)rng.Next(Colors),
            Eyebrows: Between(0, 3),
            Eyes: Between(0, 4),
            Nose: Between(0, 4),
            Jaw: Between(0, 2),
            Mouth: Between(0, 2),
            FurPattern: hrothgar ? Between(1, 5) : (byte)0,
            Muscle: Between(0, 100),
            EarsOrTail: Between(1, 4),
            Bust: Between(0, 100));

        byte Between(int from, int to) => (byte)rng.Next(from, to + 1);
    }

    private static BotLook Shiba((byte Fur, byte Hair) coat, Random rng)
        => Draw(BotLookChoice.Hrothgar, rng) with { Tribe = Helions, SkinColor = coat.Fur, HairColor = coat.Hair };
}
