using System;
using System.Collections.Generic;
using System.Formats.Asn1;
using System.Globalization;
using System.Linq;
using log4net;
using Notary.Contract;
using Notary.Interface.Service;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;

namespace Notary.Service
{
    /// <summary>
    /// Checks YubiKey PIV attestations. The certificates are untrusted: they are never logged, and anything wrong with
    /// them is an Invalid result, not an exception.
    /// </summary>
    /// <remarks>
    /// The caller supplies exactly two certificates, and the device certificate must come directly from a CA built into
    /// Notary. Do not relax this to build a chain from whatever is supplied. An ordinary slot's key can sign anything,
    /// and it has a genuine attestation that leads to Yubico, so its owner could add a forged attestation below that.
    /// </remarks>
    public sealed class YubiKeyAttestationVerifier : IYubiKeyAttestationVerifier
    {
        /// <summary>
        /// The largest certificate accepted, in bytes
        /// </summary>
        internal const int MaxLength = 16 * 1024;

        private const string SubjectPrefix = "YubiKey PIV Attestation ";

        private const string FirmwareOid = "1.3.6.1.4.1.41482.3.3";
        private const string SerialOid = "1.3.6.1.4.1.41482.3.7";
        private const string PolicyOid = "1.3.6.1.4.1.41482.3.8";
        private const string FormFactorOid = "1.3.6.1.4.1.41482.3.9";

        // Added to the form factor of FIPS models
        private const byte FipsMark = 0x80;

        private static readonly HashSet<string> _signatureAlgorithms =
        [
            PkcsObjectIdentifiers.Sha256WithRsaEncryption.Id,
            PkcsObjectIdentifiers.Sha384WithRsaEncryption.Id,
            PkcsObjectIdentifiers.Sha512WithRsaEncryption.Id,
            X9ObjectIdentifiers.ECDsaWithSha256.Id,
            X9ObjectIdentifiers.ECDsaWithSha384.Id,
            X9ObjectIdentifiers.ECDsaWithSha512.Id
        ];

        private static readonly HashSet<string> _knownExtensions =
        [
            X509Extensions.BasicConstraints.Id,
            X509Extensions.KeyUsage.Id,
            FirmwareOid,
            SerialOid,
            PolicyOid,
            FormFactorOid
        ];

        private readonly Lazy<YubicoTrust> _trust;
        private readonly TimeProvider _time;
        private readonly ILog _log;

        public YubiKeyAttestationVerifier(ILog log) : this(YubicoTrust.Load, TimeProvider.System, log)
        {
        }

        /// <summary>
        /// For tests, which cannot make a certificate signed by Yubico
        /// </summary>
        internal YubiKeyAttestationVerifier(Func<YubicoTrust> trust, TimeProvider time, ILog log)
        {
            _trust = new Lazy<YubicoTrust>(trust);
            _time = time;
            _log = log;
        }

        /// <inheritdoc />
        public Result<YubiKeyAttestation> Verify(byte[] attestation, byte[] device, byte[] publicKey)
        {
            ArgumentNullException.ThrowIfNull(publicKey);

            YubicoTrust trust;
            try
            {
                trust = _trust.Value;
            }
            catch (Exception ex)
            {
                _log.Error("The Yubico certificates built into Notary could not be loaded", ex);
                return Result<YubiKeyAttestation>.Fail(ResultStatus.Failed, "YubiKey attestations cannot be checked because of a problem with this installation of Notary.");
            }

            var attestationCertificate = Read(attestation, "attestation certificate");
            if (!attestationCertificate.IsSuccess)
                return Invalid(attestationCertificate.Error);

            var deviceCertificate = Read(device, "device certificate");
            if (!deviceCertificate.IsSuccess)
                return Invalid(deviceCertificate.Error);

            try
            {
                return Verify(trust, attestationCertificate.Value, deviceCertificate.Value, publicKey);
            }
            catch (Exception)
            {
                // BouncyCastle reports malformed input with many exception types. The cause describes the input, which
                // is not ours to log or repeat
                return Invalid("The attestation could not be read.");
            }
        }

        private Result<YubiKeyAttestation> Verify(YubicoTrust trust, X509Certificate attestation, X509Certificate device, byte[] publicKey)
        {
            if (IsAttestation(device) && !IsAttestation(attestation))
                return Invalid("The two certificates are the wrong way round.");

            // Nothing in the device certificate, its key included, is used until Yubico's signature on it has been checked
            var error = CheckDevice(trust, device) ?? CheckAttestation(attestation, device);
            if (error is not null)
                return Invalid(error);

            var slot = ReadSlot(attestation);
            if (slot is null)
                return Invalid("The attestation is not for a PIV slot that Notary knows.");

            if (!PublicKeys.AreSame(attestation.GetPublicKey(), PublicKeyFactory.CreateKey(publicKey)))
                return Invalid("The attestation is for a different key than the one in the certificate signing request.");

            return ReadDetails(attestation, slot);
        }

        /// <returns>What is wrong with the device certificate, or null</returns>
        private string CheckDevice(YubicoTrust trust, X509Certificate device)
        {
            var issuers = trust.PivIssuers.Where(i => i.Certificate.SubjectDN.Equivalent(device.IssuerDN)).ToList();
            if (issuers.Count == 0)
                return "The device certificate was not issued by a Yubico CA that Notary knows. Its original certificate may have been replaced, or the model may not be supported.";

            var issuer = issuers.FirstOrDefault(i => IsSignedBy(device, i.Certificate.GetPublicKey()));
            if (issuer is null)
                return "The device certificate is not signed by Yubico.";

            if (device.GetBasicConstraints() < 0)
                return "The device certificate may not issue attestations.";

            if (issuer.RequiresRsaDeviceKey && device.GetPublicKey() is not RsaKeyParameters)
                return "The device certificate has a type of key that cannot be trusted on this firmware.";

            return CheckCommon(device, "device certificate");
        }

        /// <returns>What is wrong with the attestation certificate, or null</returns>
        private string CheckAttestation(X509Certificate attestation, X509Certificate device)
        {
            if (!attestation.IssuerDN.Equivalent(device.SubjectDN) || !IsSignedBy(attestation, device.GetPublicKey()))
                return "The attestation was not made by the YubiKey that the device certificate belongs to.";

            return CheckCommon(attestation, "attestation certificate");
        }

        private string CheckCommon(X509Certificate certificate, string name)
        {
            if (!certificate.IsValid(_time.GetUtcNow().UtcDateTime))
                return $"The {name} has expired or is not valid yet.";

            return certificate.GetCriticalExtensionOids().Any(oid => !_knownExtensions.Contains(oid))
                ? $"The {name} has a critical extension that Notary does not know."
                : null;
        }

        private static bool IsSignedBy(X509Certificate certificate, AsymmetricKeyParameter key)
        {
            if (!_signatureAlgorithms.Contains(certificate.SigAlgOid))
                return false;

            // An ECDSA signature is itself DER, which verification parses
            if (key is ECPublicKeyParameters)
                UntrustedDer.EnsureShallow(certificate.GetSignature());

            try
            {
                certificate.Verify(key);
                return true;
            }
            catch (GeneralSecurityException)
            {
                return false;
            }
        }

        private static bool IsAttestation(X509Certificate certificate) =>
            ReadCommonName(certificate)?.StartsWith(SubjectPrefix, StringComparison.Ordinal) == true;

        private static string ReadCommonName(X509Certificate certificate) =>
            certificate.SubjectDN.GetValueList(X509Name.CN) is [string name] ? name : null;

        private static string ReadSlot(X509Certificate attestation)
        {
            if (!IsAttestation(attestation))
                return null;

            var slot = ReadCommonName(attestation)[SubjectPrefix.Length..].ToLowerInvariant();

            return slot.Length == 2
                && byte.TryParse(slot, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out byte id)
                && id is 0x9a or 0x9c or 0x9d or 0x9e or (>= 0x82 and <= 0x95)
                    ? slot
                    : null;
        }

        private static Result<YubiKeyAttestation> ReadDetails(X509Certificate attestation, string slot)
        {
            // Apart from the serial number these are bare bytes, not DER. Yubico does not document that, but real
            // attestations and other verifiers agree
            if (ReadExtension(attestation, FirmwareOid) is not [var major, var minor, var patch])
                return Invalid("The attestation does not give a valid firmware version.");

            if (ReadSerial(ReadExtension(attestation, SerialOid)) is not { } serial)
                return Invalid("The attestation does not give a valid serial number.");

            if (ReadExtension(attestation, PolicyOid) is not [var pin, var touch])
                return Invalid("The attestation does not give valid PIN and touch policies.");

            YubiKeyFormFactor? formFactor = null;
            if (ReadExtension(attestation, FormFactorOid) is { } value)
            {
                if (value is not [var form])
                    return Invalid("The attestation does not give a valid form factor.");

                formFactor = Known((YubiKeyFormFactor)(form & ~FipsMark));
            }

            return Result<YubiKeyAttestation>.Ok(new YubiKeyAttestation(
                serial,
                new Version(major, minor, patch),
                slot,
                Known((PivPinPolicy)pin),
                Known((PivTouchPolicy)touch),
                formFactor));
        }

        // New models can bring new values, which do not make an attestation less genuine
        private static T Known<T>(T value) where T : struct, Enum => Enum.IsDefined(value) ? value : default;

        private static byte[] ReadExtension(X509Certificate certificate, string oid) =>
            certificate.GetExtensionValue(new DerObjectIdentifier(oid))?.GetOctets();

        private static uint? ReadSerial(byte[] value)
        {
            if (value is null)
                return null;

            try
            {
                var reader = new AsnReader(value, AsnEncodingRules.DER);
                bool fits = reader.TryReadUInt32(out uint serial);

                return fits && !reader.HasData ? serial : null;
            }
            catch (AsnContentException)
            {
                return null;
            }
        }

        private static Result<X509Certificate> Read(byte[] data, string name)
        {
            if (data is null || data.Length == 0)
                return Fail($"The {name} is empty.");

            if (data.Length > MaxLength)
                return Fail($"The {name} is larger than {MaxLength / 1024} KB.");

            try
            {
                var text = UntrustedDer.ReadText(data);
                if (UntrustedDer.ContainsPrivateKey(text))
                    return Fail($"The {name} file contains a private key. Notary does not need it, and it should not be shared.");

                if (UntrustedDer.TryReadPem(text, out var label, out var der) && label != "CERTIFICATE")
                    return Fail($"The {name} file does not contain a certificate.");

                return Result<X509Certificate>.Ok(ReadDer(der ?? data));
            }
            catch (Exception)
            {
                return Fail($"The {name} is not a valid certificate.");
            }

            static Result<X509Certificate> Fail(string error) => Result<X509Certificate>.Fail(ResultStatus.Invalid, error);
        }

        private static X509Certificate ReadDer(byte[] der)
        {
            UntrustedDer.EnsureShallow(der);
            var structure = X509CertificateStructure.GetInstance(Asn1Object.FromByteArray(der));

            // BouncyCastle parses these two when it creates the certificate, and an RSA key when it is first used
            var extensions = structure.TbsCertificate.Extensions;
            foreach (var oid in new[] { X509Extensions.BasicConstraints, X509Extensions.KeyUsage })
            {
                if (extensions?.GetExtension(oid) is { } extension)
                    UntrustedDer.EnsureShallow(extension.Value.GetOctets());
            }

            var key = structure.SubjectPublicKeyInfo;
            if (key.AlgorithmID.Algorithm.Equals(PkcsObjectIdentifiers.RsaEncryption))
                UntrustedDer.EnsureShallow(key.PublicKeyData.GetOctets());

            return new X509Certificate(structure);
        }

        private static Result<YubiKeyAttestation> Invalid(string error) => Result<YubiKeyAttestation>.Fail(ResultStatus.Invalid, error);
    }
}
