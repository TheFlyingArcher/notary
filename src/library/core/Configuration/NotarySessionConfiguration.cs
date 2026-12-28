using System;

namespace Notary.Configuration;

/// <summary>
/// How long a signed-in user may be idle before being asked whether they are still there, and how long they have to
/// answer before being logged out
/// </summary>
public class NotarySessionConfiguration
{
    /// <summary>
    /// The shortest idle period that is accepted
    /// </summary>
    public const int MinimumIdleTimeoutMinutes = 2;

    /// <summary>
    /// The longest idle period that is accepted
    /// </summary>
    public const int MaximumIdleTimeoutMinutes = 60;

    /// <summary>
    /// The shortest countdown that is accepted
    /// </summary>
    public const int MinimumIdlePromptSeconds = 31;

    /// <summary>
    /// The longest countdown that is accepted
    /// </summary>
    public const int MaximumIdlePromptSeconds = 300;

    /// <summary>
    /// Get or set the number of minutes without activity before the user is prompted. Defaults to 5.
    /// </summary>
    [NotaryEnvironmentVariable("NOTARY_IDLE_TIMEOUT_MINUTES")]
    public int IdleTimeoutMinutes { get; set; } = 5;

    /// <summary>
    /// Get or set the number of seconds the user has to answer the prompt. Defaults to 60.
    /// </summary>
    [NotaryEnvironmentVariable("NOTARY_IDLE_PROMPT_SECONDS")]
    public int IdlePromptSeconds { get; set; } = 60;

    /// <summary>
    /// Get how long the user has to answer the prompt
    /// </summary>
    public TimeSpan IdlePromptDuration => TimeSpan.FromSeconds(IdlePromptSeconds);

    /// <summary>
    /// Get the idle period to apply to a session. It is the configured period, shortened to the lifetime of the
    /// sign-in token when that is less, but never below <see cref="MinimumIdleTimeoutMinutes"/>.
    /// </summary>
    /// <param name="tokenLifetime">How long the ID token was issued for, or null when it is not known</param>
    public TimeSpan GetEffectiveIdleTimeout(TimeSpan? tokenLifetime)
    {
        var configured = TimeSpan.FromMinutes(IdleTimeoutMinutes);

        if (tokenLifetime is not { } lifetime || lifetime <= TimeSpan.Zero || lifetime >= configured)
        {
            return configured;
        }

        var minimum = TimeSpan.FromMinutes(MinimumIdleTimeoutMinutes);
        return lifetime < minimum ? minimum : lifetime;
    }

    /// <summary>
    /// Validate the settings
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when a setting is out of range</exception>
    public void Validate()
    {
        if (IdleTimeoutMinutes < MinimumIdleTimeoutMinutes || IdleTimeoutMinutes > MaximumIdleTimeoutMinutes)
        {
            throw new InvalidOperationException(
                $"NOTARY_IDLE_TIMEOUT_MINUTES is {IdleTimeoutMinutes}; it must be from {MinimumIdleTimeoutMinutes} to {MaximumIdleTimeoutMinutes}.");
        }

        if (IdlePromptSeconds < MinimumIdlePromptSeconds || IdlePromptSeconds > MaximumIdlePromptSeconds)
        {
            throw new InvalidOperationException(
                $"NOTARY_IDLE_PROMPT_SECONDS is {IdlePromptSeconds}; it must be from {MinimumIdlePromptSeconds} to {MaximumIdlePromptSeconds}.");
        }
    }
}
