using System;
using System.Collections.Generic;

namespace Notary.Contract;

/// <summary>
/// A request to certify the public key in a certificate signing request (CSR). The CSR proves who holds the private
/// key; everything else here is decided by the person issuing the certificate, not read from the CSR
/// </summary>
/// <param name="Csr">The CSR, PEM or DER</param>
/// <param name="CaSlug">The slug of the issuing certificate authority</param>
/// <param name="Name">The certificate's display name in Notary</param>
/// <param name="Subject">The subject to certify</param>
/// <param name="SubjectAlternativeNames">The alternative names to certify</param>
/// <param name="NotAfter">When the certificate expires; it is valid from the moment it is issued</param>
/// <param name="KeyUsages">Key usages for a CA that leaves them open; empty for a CA whose purpose sets them</param>
/// <param name="ExtendedKeyUsages">Extended key usage OIDs for a CA that leaves them open; empty for a CA whose purpose sets them</param>
/// <param name="RequestedBySlug">Who is issuing the certificate</param>
/// <param name="Attestation">
/// Proof that the key is on a YubiKey, or null. If it is supplied, nothing is issued unless it passes
/// </param>
public sealed record CsrIssueRequest(
    byte[] Csr,
    string CaSlug,
    string Name,
    DistinguishedName Subject,
    IReadOnlyList<SubjectAlternativeName> SubjectAlternativeNames,
    DateTime NotAfter,
    IReadOnlyList<CertificateKeyUsage> KeyUsages,
    IReadOnlyList<string> ExtendedKeyUsages,
    string RequestedBySlug,
    YubiKeyAttestationFiles Attestation = null);
