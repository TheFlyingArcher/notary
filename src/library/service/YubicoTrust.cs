using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Org.BouncyCastle.OpenSsl;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;

namespace Notary.Service
{
    /// <summary>
    /// A CA that issues the certificates in slot f9 of YubiKeys
    /// </summary>
    /// <param name="Certificate">The CA's certificate</param>
    /// <param name="RequiresRsaDeviceKey">
    /// Whether its devices must have an RSA attestation key. An elliptic curve key can be extracted from firmware
    /// before 5.7 (YSA-2024-03), and Yubico's own attestation keys on that firmware are RSA
    /// </param>
    internal sealed record YubicoIssuer(X509Certificate Certificate, bool RequiresRsaDeviceKey);

    /// <summary>
    /// The Yubico CAs whose devices can attest a PIV key
    /// </summary>
    internal sealed class YubicoTrust
    {
        // Yubico has separate CAs for its FIDO, OpenPGP and YubiHSM attestations, which say nothing about a PIV key
        private const string PivIssuerPrefix = "CN=Yubico PIV Attestation ";

        // The new root allows three CAs below it
        private const int MaxCasBelowRoot = 3;

        private YubicoTrust(IReadOnlyList<YubicoIssuer> pivIssuers)
        {
            PivIssuers = pivIssuers;
        }

        /// <summary>
        /// The CAs that may issue a PIV device certificate. Each has been checked up to its root
        /// </summary>
        public IReadOnlyList<YubicoIssuer> PivIssuers { get; }

        /// <summary>
        /// Load the certificates built into this library
        /// </summary>
        /// <exception cref="InvalidOperationException">They are missing or do not belong together</exception>
        public static YubicoTrust Load() => Create(
            ReadResource("yubico-piv-ca-1.pem").Single(),
            ReadResource("yubico-ca-1.pem").Single(),
            ReadResource("yubico-intermediate.pem"));

        /// <summary>
        /// Trust the older root itself, and the PIV CAs below the newer root
        /// </summary>
        /// <exception cref="InvalidOperationException">A PIV CA does not lead to the newer root, or there is none</exception>
        internal static YubicoTrust Create(X509Certificate olderRoot, X509Certificate newerRoot, IReadOnlyList<X509Certificate> intermediates)
        {
            var pivCas = intermediates
                .Where(c => c.SubjectDN.ToString().StartsWith(PivIssuerPrefix, StringComparison.Ordinal))
                .ToList();
            if (pivCas.Count == 0)
                throw new InvalidOperationException("The Yubico certificates contain no PIV attestation CA.");

            foreach (var root in new[] { olderRoot, newerRoot })
            {
                if (!IsIssuedBy(root, root))
                    throw new InvalidOperationException($"{root.SubjectDN} is not a root CA.");
            }

            foreach (var ca in pivCas)
            {
                if (!LeadsTo(newerRoot, ca, intermediates))
                    throw new InvalidOperationException($"{ca.SubjectDN} does not lead to {newerRoot.SubjectDN}.");
            }

            return new YubicoTrust(
            [
                new YubicoIssuer(olderRoot, RequiresRsaDeviceKey: true),
                .. pivCas.Select(ca => new YubicoIssuer(ca, RequiresRsaDeviceKey: false))
            ]);
        }

        private static bool LeadsTo(X509Certificate root, X509Certificate ca, IReadOnlyList<X509Certificate> intermediates)
        {
            for (int count = 0; ca is not null && count < MaxCasBelowRoot; count++)
            {
                if (IsIssuedBy(ca, root))
                    return true;

                ca = intermediates.FirstOrDefault(i => IsIssuedBy(ca, i));
            }

            return false;
        }

        // Both must be CAs, which is all that is bundled
        private static bool IsIssuedBy(X509Certificate ca, X509Certificate issuer)
        {
            if (ca.GetBasicConstraints() < 0 || issuer.GetBasicConstraints() < 0 || !ca.IssuerDN.Equivalent(issuer.SubjectDN))
                return false;

            try
            {
                ca.Verify(issuer.GetPublicKey());
                return true;
            }
            catch (GeneralSecurityException)
            {
                return false;
            }
        }

        private static List<X509Certificate> ReadResource(string name)
        {
            using var stream = typeof(YubicoTrust).Assembly.GetManifestResourceStream($"Yubico/{name}")
                ?? throw new InvalidOperationException($"The Yubico certificate file {name} is missing.");
            using var reader = new PemReader(new StreamReader(stream));

            List<X509Certificate> certificates = [];
            while (reader.ReadObject() is X509Certificate certificate)
                certificates.Add(certificate);

            return certificates;
        }
    }
}
