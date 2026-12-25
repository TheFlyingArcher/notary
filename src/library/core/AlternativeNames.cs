using System.Linq;
using System.Net;
using System.Net.Sockets;
using Notary.Contract;

namespace Notary;

/// <summary>
/// Checks that a subject alternative name can be written to a certificate
/// </summary>
public static class AlternativeNames
{
    /// <summary>
    /// Check that a name suits its kind. DNS, e-mail and URI names are stored as ASCII, so an international name must
    /// be given in its encoded form.
    /// </summary>
    /// <param name="name">The name to check</param>
    /// <returns>Success, or an Invalid result naming the problem</returns>
    public static Result Check(SubjectAlternativeName name)
    {
        // Its own message says what form is expected, which also suits an empty one
        if (name is { Kind: SanKind.UserPrincipal })
            return UserPrincipalName.Check(name.Name);

        if (string.IsNullOrWhiteSpace(name?.Name))
            return Invalid("An alternative name cannot be empty.");

        return name.Kind switch
        {
            SanKind.IpAddress => IsIpAddress(name.Name)
                ? Result.Ok()
                : Invalid($"'{name.Name}' is not an IP address. Use a form such as 192.0.2.1 or 2001:db8::1."),
            _ => name.Name.All(c => c is > ' ' and <= '~')
                ? Result.Ok()
                : Invalid($"'{name.Name}' contains a space or a non-ASCII character. Write an international domain name in its encoded form, such as xn--bcher-kva.example.")
        };
    }

    private static bool IsIpAddress(string value)
    {
        // TryParse also accepts ports, zones, brackets and shortened forms, which a certificate cannot hold as written
        if (!value.All(c => char.IsAsciiHexDigit(c) || c is '.' or ':') || !IPAddress.TryParse(value, out var address))
            return false;

        return address.AddressFamily == AddressFamily.InterNetworkV6 || address.ToString() == value;
    }

    private static Result Invalid(string message) => Result.Fail(ResultStatus.Invalid, message);
}
