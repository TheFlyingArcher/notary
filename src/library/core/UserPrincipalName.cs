using System.Linq;

namespace Notary;

/// <summary>
/// The user principal name (UPN) that Windows smart card logon reads from a certificate, e.g. alice@example.com
/// </summary>
public static class UserPrincipalName
{
    /// <summary>
    /// The Microsoft OID that marks an otherName subject alternative name as a UPN
    /// </summary>
    public const string Oid = "1.3.6.1.4.1.311.20.2.3";

    /// <summary>
    /// Check that a UPN has the form user@suffix, with one '@' and no spaces or control characters
    /// </summary>
    /// <param name="value">The UPN to check</param>
    public static Result Check(string value)
    {
        string[] parts = value?.Split('@') ?? [];

        bool isValid = parts.Length == 2
            && parts.All(p => p.Length > 0)
            && !value.Any(c => char.IsWhiteSpace(c) || char.IsControl(c));

        return isValid
            ? Result.Ok()
            : Result.Fail(ResultStatus.Invalid, "A user principal name must look like user@example.com, with no spaces.");
    }
}
