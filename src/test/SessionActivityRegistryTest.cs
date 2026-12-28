using System;
using System.Collections.Generic;
using System.Security.Claims;
using Microsoft.Extensions.Time.Testing;
using Notary.Configuration;
using Notary.Session;

namespace Notary.Test;

[TestFixture]
public class SessionActivityRegistryTest
{
    private const string Id = "session-1";

    private FakeTimeProvider _time;
    private SessionActivityRegistry _registry;

    [SetUp]
    public void SetUp()
    {
        _time = new FakeTimeProvider();
        _registry = CreateRegistry();
    }

    // The defaults allow 7 minutes of silence
    private SessionActivityRegistry CreateRegistry() =>
        new(new SessionPolicy(new NotarySessionConfiguration(), _time), _time);

    [Test]
    public void IsActive_UnknownSession_ReturnsFalse()
    {
        Assert.That(_registry.IsActive(Id), Is.False);
    }

    [Test]
    public void IsActive_JustTouched_ReturnsTrue()
    {
        _registry.Touch(Id, null);

        Assert.That(_registry.IsActive(Id), Is.True);
    }

    [Test]
    public void IsActive_QuietTooLong_ReturnsFalse()
    {
        _registry.Touch(Id, null);
        _time.Advance(TimeSpan.FromMinutes(8));

        Assert.That(_registry.IsActive(Id), Is.False);
    }

    [Test]
    public void Touch_BeforeTheDeadline_RenewsTheSession()
    {
        _registry.Touch(Id, null);
        _time.Advance(TimeSpan.FromMinutes(6));
        _registry.Touch(Id, null);
        _time.Advance(TimeSpan.FromMinutes(6));

        Assert.That(_registry.IsActive(Id), Is.True);
    }

    [Test]
    public void Observe_OlderCookieTime_KeepsTheNewerActivity()
    {
        var signedIn = _time.GetUtcNow();
        _registry.Touch(Id, null);
        _time.Advance(TimeSpan.FromMinutes(6));
        _registry.Touch(Id, null);
        _time.Advance(TimeSpan.FromMinutes(2));

        Assert.That(_registry.Observe(Id, signedIn, null), Is.True);
    }

    [Test]
    public void Observe_AfterRestart_RefillsFromTheCookie()
    {
        var restarted = CreateRegistry();

        Assert.That(restarted.Observe(Id, _time.GetUtcNow() - TimeSpan.FromMinutes(1), null), Is.True);
        Assert.That(restarted.IsActive(Id), Is.True);
    }

    [Test]
    public void Observe_StaleCookie_ReturnsFalse()
    {
        Assert.That(_registry.Observe(Id, _time.GetUtcNow() - TimeSpan.FromMinutes(8), null), Is.False);
    }

    [Test]
    public void End_LoggedOutSession_StaysEndedWhateverHappensNext()
    {
        _registry.Touch(Id, null);
        _registry.End(Id);
        _time.Advance(TimeSpan.FromSeconds(1));
        _registry.Touch(Id, null);

        Assert.That(_registry.Observe(Id, _time.GetUtcNow(), null), Is.False);
    }

    [Test]
    public void End_UnknownSession_IsRemembered()
    {
        _registry.End(Id);

        Assert.That(_registry.Observe(Id, _time.GetUtcNow(), null), Is.False);
    }

    [Test]
    public void Touch_LongQuietSessions_AreForgotten()
    {
        _registry.Touch(Id, null);
        _registry.End("logged-out");
        _time.Advance(SessionPolicy.LongestAllowedSilence + TimeSpan.FromSeconds(1));
        _registry.Touch("session-2", null);

        Assert.That(_registry.Count, Is.EqualTo(1));
    }

    [Test]
    public void Claims_SignIn_CarriesASessionIdAndTokenLifetime()
    {
        var identity = new ClaimsIdentity("test");
        var issued = new DateTime(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

        NotarySessionClaims.AddTo(identity, issued, issued.AddHours(10));
        var user = new ClaimsPrincipal(identity);

        Assert.That(NotarySessionClaims.GetSessionId(user), Has.Length.EqualTo(32));
        Assert.That(NotarySessionClaims.GetTokenLifetime(user), Is.EqualTo(TimeSpan.FromHours(10)));
    }

    [Test]
    public void Claims_TokenWithoutTimes_HasNoLifetime()
    {
        var identity = new ClaimsIdentity("test");

        NotarySessionClaims.AddTo(identity, DateTime.MinValue, DateTime.MinValue);

        Assert.That(NotarySessionClaims.GetTokenLifetime(new ClaimsPrincipal(identity)), Is.Null);
    }

    [Test]
    public void Claims_NoUser_HasNothing()
    {
        Assert.That(NotarySessionClaims.GetSessionId(null), Is.Null);
        Assert.That(NotarySessionClaims.GetTokenLifetime(null), Is.Null);
    }

    [Test]
    public void Claims_LastActivity_SurvivesTheTicket()
    {
        var items = new Dictionary<string, string>();

        Assert.That(NotarySessionClaims.GetLastActivity(items), Is.Null);
        NotarySessionClaims.SetLastActivity(items, _time.GetUtcNow());

        Assert.That(NotarySessionClaims.GetLastActivity(items), Is.EqualTo(_time.GetUtcNow()));
    }
}
