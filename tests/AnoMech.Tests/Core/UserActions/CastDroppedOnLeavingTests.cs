using AnoMech.Core.Native.Interfaces;
using AnoMech.Core.UserActions;

namespace AnoMech.Tests;

// Player ticket 899763: left after a wipe mid-cast, and the character stayed "casting" in the inn.
public class CastDroppedOnLeavingTests
{
    private const uint GlareIII = 25859;

    private FakeGame fake = null!;
    private readonly CastInterruptHandler handler = new();

    [SetUp]
    public void Start()
    {
        fake = FakeGame.Install();
        DalamudServices.Install(nameof(Plugin.Log), TraceLog.Create(() => 0f));
    }

    private void Casting()
    {
        (fake.BattleCharas.Player.IsCasting, fake.BattleCharas.Player.CastActionId) = (true, GlareIII);
        fake.PlayerConditions.Casting = true;
    }

    private int Cancels => fake.Timeline.Rows.Count(r => r["kind"] == "ac_self" && r["id"] == "0xF");

    [Test]
    public void LeavingTheSimEndsTheCast([Values] bool byStop)
    {
        Natives.Zone.Enter(1238, default);
        Casting();
        if (byStop) handler.OnStop(); else handler.OnRunEnd();
        Assert.That(fake.BattleCharas.Player.IsCasting, Is.False);
        Assert.That(Cancels, Is.EqualTo(1));
    }

    // The bar can be gone with the client still waiting for the server's word.
    [Test]
    public void TheCastingConditionAloneIsEnough()
    {
        Natives.Zone.Enter(1238, default);
        fake.PlayerConditions.Casting = true;
        handler.OnStop();
        Assert.That(Cancels, Is.EqualTo(1));
    }

    [Test]
    public void NothingIsSentWithoutACast()
    {
        Natives.Zone.Enter(1238, default);
        handler.OnStop();
        Assert.That(Cancels, Is.Zero);
    }

    [Test]
    public void ARealCastOutsideTheSimIsLeftAlone()
    {
        Casting();
        handler.OnStop();
        Assert.That(Cancels, Is.Zero);
        Assert.That(fake.BattleCharas.Player.IsCasting, Is.True);
    }
}
