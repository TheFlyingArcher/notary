using System.Collections.Generic;
using Notary.Security;

namespace Notary.Contract;

/// <summary>
/// What a certificate signing request asks for, once its signature has been verified
/// </summary>
/// <param name="Subject">The requested name; empty when the request has none. It has not been validated</param>
/// <param name="SubjectAlternativeNames">The requested alternative names that Notary supports</param>
/// <param name="Key">The algorithm and size of the public key</param>
/// <param name="PublicKey">The public key as a DER SubjectPublicKeyInfo</param>
/// <param name="PublicKeyFingerprint">The SHA-256 of <paramref name="PublicKey"/> in lowercase hexadecimal</param>
/// <param name="Ignored">Parts of the request that will not carry over to a certificate, described for the user</param>
public sealed record CsrDetails(
    DistinguishedName Subject,
    IReadOnlyList<SubjectAlternativeName> SubjectAlternativeNames,
    KeySpec Key,
    byte[] PublicKey,
    string PublicKeyFingerprint,
    IReadOnlyList<string> Ignored);
