using AnoMech.Multiplayer;
using AnoMech.Network;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace AnoMech.Tests;

public class ConfigurationTests
{
    [Test]
    public void PasswordSavedBeforeOriginsBindsToTheSavedRelay()
    {
        var config = new Configuration { RelayServerUrl = "relay.example.com", RelayAccessToken = "secret" };
        Assert.That(config.TokenForRelay("relay.example.com"), Is.EqualTo("secret"));
        Assert.That(config.RelayTokenOrigin, Is.EqualTo("wss://relay.example.com:443"));
    }

    [TestCase("wss://relay.example.com/path", "secret")]
    [TestCase("other.example.com", "")]
    [TestCase("relay.example.com:8443", "")]
    [TestCase("ws://relay.example.com:443", "")]
    [TestCase("not a url ::", "")]
    public void SavedPasswordOnlyReturnedForTheRelayItWasEnteredFor(string url, string expected)
    {
        var config = new Configuration { RelayServerUrl = "relay.example.com", RelayAccessToken = "secret" };
        Assert.That(config.TokenForRelay(url), Is.EqualTo(expected));
    }

    // Before the switch and the length were kept apart there was one number, 0 for off.
    [TestCase("{\"PullCountdownSeconds\":0}", false, 16)]
    [TestCase("{\"PullCountdownSeconds\":10}", true, 10)]
    [TestCase("{\"PullCountdownSeconds\":16}", true, 16)]
    [TestCase("{\"PullCountdownSeconds\":20}", true, 20)]
    [TestCase("{\"PullCountdownSeconds\":60}", true, 30)]
    [TestCase("{}", true, 16)]
    public void AnOldCountdownIsCarriedOver(string saved, bool on, int length)
    {
        var config = JsonConvert.DeserializeObject<Configuration>(saved)!;
        Assert.That((config.PullCountdown, config.CountdownLength, config.PullCountdownSeconds), Is.EqualTo((on, length, on ? length : 0)));
    }

    [Test]
    public void ACountdownComesBackAsItWasSaved([Values] bool on, [Values(5, 23, 30)] int length, [Values] bool oldNumberLast)
    {
        var json = JObject.FromObject(new Configuration { PullCountdown = on, CountdownLength = length });
        var old = json.Property("PullCountdownSeconds")!;
        old.Remove();
        if (oldNumberLast) json.Add(old);
        else json.AddFirst(old);
        var config = json.ToObject<Configuration>()!;
        Assert.That((config.PullCountdown, config.CountdownLength, config.PullCountdownSeconds), Is.EqualTo((on, length, on ? length : 0)));
    }

    [Test]
    public void ActiveServerFollowsTheChoice()
    {
        var config = new Configuration { RelayServerUrl = " relay.example.com " };
        Assert.That(config.ActiveRelayUrl(), Is.EqualTo(DefaultRelay.Url));
        config.UseCustomRelay = true;
        Assert.That(config.ActiveRelayUrl(), Is.EqualTo("relay.example.com"));
    }

    [Test]
    public void PerInstallCredentialIsStable()
    {
        var config = new Configuration();
        var first = config.EnsurePeerSecret();
        Assert.That(RelayWire.IsValidSecret(first));
        Assert.That(config.EnsurePeerSecret(), Is.EqualTo(first));
    }

    [Test]
    public void InvalidSavedCredentialIsReplaced()
    {
        var config = new Configuration { PeerSecret = "tampered" };
        Assert.That(RelayWire.IsValidSecret(config.EnsurePeerSecret()));
        Assert.That(config.PeerSecret, Is.Not.EqualTo("tampered"));
    }

    [Test]
    public void MechanicFoldersStartClosedAndRememberBeingOpened()
    {
        var config = new Configuration();
        Assert.That(config.OpenMechanicFolders, Is.Empty);
        Assert.That(config.SetMechanicFolderOpen("P1", true), Is.True);
        Assert.That(config.SetMechanicFolderOpen("P1", true), Is.False, "nothing new to save");

        var reloaded = System.Text.Json.JsonSerializer.Deserialize<Configuration>(System.Text.Json.JsonSerializer.Serialize(config))!;
        Assert.That(reloaded.OpenMechanicFolders, Is.EqualTo(new[] { "P1" }));
        Assert.That(reloaded.SetMechanicFolderOpen("P1", false), Is.True);
        Assert.That(reloaded.OpenMechanicFolders, Is.Empty);
    }
}
