using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using AnoMech.Core.Game;

namespace AnoMech.Scenarios.Fru.P2Usurper;

// The crystals always stand on the same spots. When each crystal of light falls is up to the party in
// retail; here it is rolled over the span real parties take.
public sealed class FruP2IntermissionState
{
    public const float LightRadius = 15f;
    public const float DarkRadius = 8f;

    public const float EarliestFall = 54.5f;
    public const float LatestFall = 61f;

    public const int BlizzardRounds = 6;
    public static float BlizzardAt(int round) => 46.87f + 5.38f * round;
    public const int StormRounds = 5;
    public static float StormAt(int round) => 47.9f + 3.32f * round;
    public const int RayRounds = 3;
    public static float RayAt(int round) => 57.96f + 2.07f * round;

    // Clockwise from north.
    public IReadOnlyList<float> LightFallsAt { get; }

    public FruP2IntermissionState(Rng rng, FruP2IntermissionStateOverrides overrides)
        => LightFallsAt = Enumerable.Range(0, 4)
            .Select(_ => EarliestFall + rng.NextSingle() * (LatestFall - EarliestFall))
            .Select(rolled => overrides.LightFallsAt ?? rolled)
            .ToList();

    // Clockwise from north.
    public static Vector3 Light(int crystal) => At(crystal * 2, LightRadius);

    // Clockwise from northeast.
    public static Vector3 Dark(int crystal) => At(crystal * 2 + 1, DarkRadius);

    private static Vector3 At(int octant, float radius)
        => new(MathF.Sin(octant * MathF.PI / 4f) * radius, 0, -MathF.Cos(octant * MathF.PI / 4f) * radius);
}
