using System;
using System.Numerics;
using AnoMech.Core.Native.Implementations;
using AnoMech.Core.Native.Interfaces;
using FFXIVClientStructs.FFXIV.Client.Game;

namespace AnoMech.Tests;

// The layouts IINACT writes for the server's own packets, which log readers match field by field.
public class ActLogBridgeTests
{
    [TestCase(0x4000FE01u, 114.1421f, 0f, 85.8579f, -MathF.PI / 4f, "4000FE01|-0.7854|00|00|114.1421|85.8579|0.0000")]
    [TestCase(0x400091B5u, 99.9757f, 0.0242f, 100.8719f, 2.402f, "400091B5|2.4020|00|00|99.9757|100.8719|0.0242")]
    public void SetPosPutsHeightLast(uint id, float x, float height, float z, float rotation, string expected)
        => Assert.That(ActLogBridge.SetPosLine(id, new Vector3(x, height, z), rotation), Is.EqualTo(expected));

    [TestCase(4u, "40009194|003F|4|0|0|0")]
    [TestCase(28u, "40009194|003F|1C|0|0|0")]
    public void ModelStateIsUnpaddedHex(uint state, string expected)
        => Assert.That(ActLogBridge.ControlExtraLine(0x40009194, 0x3F, state, 0, 0, 0), Is.EqualTo(expected));

    // With no game to look the actors up in, anything it writes throws.
    [Test]
    public void WhatBotsAreOnlyShownToDoStaysOut()
    {
        var effect = new ActionEffectData(16495, ActionType.Action, 0f, 16495, 0, 0, 0f, Vector3.Zero);
        var cast = new ActorCastData(25865, ActionType.Action, 1.5f, 0f, false, 0f, Vector3.Zero);
        Assert.Multiple(() =>
        {
            Assert.That(() => ActLogBridge.Effect(0x10FFFE01, effect, 1), Throws.Exception);
            Assert.That(() => ActLogBridge.Cast(0x10FFFE01, cast), Throws.Exception);
            Assert.That(() => ActLogBridge.Effect(0x10FFFE01, effect with { Unlogged = true }, 1), Throws.Nothing);
            Assert.That(() => ActLogBridge.Cast(0x10FFFE01, cast with { Unlogged = true }), Throws.Nothing);
        });
    }

    [Test]
    public void ADefeatNamesNoKiller()
        => Assert.That(ActLogBridge.DefeatLine(0x40009194, "Ice Veil"), Is.EqualTo("40009194|Ice Veil|E0000000|"));

    // FRU's full pull gives phase 2's boss Fatebreaker's id; on a clone's id it called phase 1's safe spot again.
    [Test]
    public void ABossOnAnEarlierActorsIdIsKnownAsAnother()
    {
        ActLogBridge.ForgetPlaced();
        ActLogBridge.NotePlaced(0x4000FE20, "");
        Assert.That(ActLogBridge.TookOverId(0x4000FE20, "Fatebreaker"), Is.False);
        ActLogBridge.NotePlaced(0x4000FE20, "Fatebreaker");
        ActLogBridge.NotePlaced(0x4000FE20, "Usurper of Frost");
        Assert.That(ActLogBridge.TookOverId(0x4000FE20, "Fatebreaker"), Is.False);
        Assert.That(ActLogBridge.TookOverId(0x4000FE20, "Usurper of Frost"), Is.True);
        ActLogBridge.ForgetPlaced();
        Assert.That(ActLogBridge.TookOverId(0x4000FE20, "Usurper of Frost"), Is.False);
    }
}
