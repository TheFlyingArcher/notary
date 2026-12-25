using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Notary.Contract;
using Notary.Security;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Nist;
using Org.BouncyCastle.Asn1.Pkcs;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Asn1.X9;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.X509;

namespace Notary.Service
{
    /// <summary>
    /// Reads a PKCS #10 certificate signing request and checks that its key may be certified. The input is untrusted:
    /// it is never logged, and a request that cannot be read is an Invalid result, not an exception.
    /// </summary>
    internal static class CsrParser
    {
        /// <summary>
        /// The largest request accepted, in bytes
        /// </summary>
        public const int MaxLength = 64 * 1024;

        private const int MinRsaBits = 2048;
        private const int MaxRsaBits = 16384;
        private const int MinRsaExponent = 65537;

        private const string NotReadable = "This is not a valid certificate signing request.";

        private static readonly HashSet<string> _signatureAlgorithms =
        [
            PkcsObjectIdentifiers.Sha256WithRsaEncryption.Id,
            PkcsObjectIdentifiers.Sha384WithRsaEncryption.Id,
            PkcsObjectIdentifiers.Sha512WithRsaEncryption.Id,
            X9ObjectIdentifiers.ECDsaWithSha256.Id,
            X9ObjectIdentifiers.ECDsaWithSha384.Id,
            X9ObjectIdentifiers.ECDsaWithSha512.Id
        ];

        private static readonly HashSet<string> _pssDigests =
        [
            NistObjectIdentifiers.IdSha256.Id,
            NistObjectIdentifiers.IdSha384.Id,
            NistObjectIdentifiers.IdSha512.Id
        ];

        /// <summary>
        /// Parse a request and verify that whoever made it holds the private key
        /// </summary>
        /// <param name="data">The request, PEM or DER</param>
        /// <returns>The request's contents, or an Invalid result saying why it was refused</returns>
        public static Result<CsrDetails> Parse(byte[] data)
        {
            if (data is null || data.Length == 0)
                return Invalid("The certificate signing request is empty.");

            if (data.Length > MaxLength)
                return Invalid($"The certificate signing request is larger than {MaxLength / 1024} KB.");

            try
            {
                var der = ReadDer(data);
                return der.IsSuccess ? ParseDer(der.Value) : Invalid(der.Error);
            }
            catch (Exception)
            {
                // BouncyCastle reports malformed input with many exception types, NullReferenceException among them.
                // The cause describes the input, which is not ours to log or repeat
                return Invalid(NotReadable);
            }
        }

        private static Result<byte[]> ReadDer(byte[] data)
        {
            var text = UntrustedDer.ReadText(data);
            if (UntrustedDer.ContainsPrivateKey(text))
            {
                return Result<byte[]>.Fail(
                    ResultStatus.Invalid,
                    "This file contains a private key. Notary does not need it, and it should not be shared. Provide only the certificate signing request.");
            }

            if (!UntrustedDer.TryReadPem(text, out var label, out var der))
                return Result<byte[]>.Ok(data);

            if (label is not ("CERTIFICATE REQUEST" or "NEW CERTIFICATE REQUEST"))
                return Result<byte[]>.Fail(ResultStatus.Invalid, "This file is not a certificate signing request.");

            return Result<byte[]>.Ok(der);
        }

        private static Result<CsrDetails> ParseDer(byte[] der)
        {
            UntrustedDer.EnsureShallow(der);
            var csr = new Pkcs10CertificationRequest(der);
            var info = csr.GetCertificationRequestInfo();

            var key = ReadKey(csr, info.SubjectPublicKeyInfo);
            if (!key.IsSuccess)
                return Invalid(key.Error);

            var spec = KeySpecs.FromKey(key.Value);
            if (!spec.IsSuccess)
                return Invalid(spec.Error);

            if (!IsAcceptedSignature(csr.SignatureAlgorithm))
                return Invalid("The certificate signing request must be signed with SHA-256, SHA-384 or SHA-512.");

            // An ECDSA signature is itself DER, which verification parses
            if (key.Value is ECPublicKeyParameters)
                UntrustedDer.EnsureShallow(csr.GetSignatureOctets());

            if (!csr.Verify(key.Value))
                return Invalid("The signature on the certificate signing request does not match its public key. The file may have been changed or damaged.");

            var extensions = csr.GetRequestedExtensions();
            if (RequestsCa(extensions))
                return Invalid("This request is for a certificate authority. Notary issues only end-entity certificates from a certificate signing request.");

            List<string> ignored = [];
            var subject = ReadSubject(info.Subject, ignored);
            var names = ReadAlternativeNames(extensions, ignored);
            AddIgnoredExtensions(extensions, ignored);

            var publicKey = SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(key.Value).GetDerEncoded();

            return Result<CsrDetails>.Ok(new CsrDetails(
                subject,
                names,
                spec.Value,
                publicKey,
                Convert.ToHexStringLower(SHA256.HashData(publicKey)),
                ignored));
        }

        private static Result<AsymmetricKeyParameter> ReadKey(Pkcs10CertificationRequest csr, SubjectPublicKeyInfo info)
        {
            var algorithm = info.AlgorithmID.Algorithm;
            bool isRsa = algorithm.Equals(PkcsObjectIdentifiers.RsaEncryption);

            // An RSA key marked for PSS only has its own identifier and is refused, since certifying it as an ordinary
            // RSA key would drop that restriction
            if (!isRsa && !algorithm.Equals(X9ObjectIdentifiers.IdECPublicKey))
                return Result<AsymmetricKeyParameter>.Fail(ResultStatus.Invalid, "The key type is not supported. Use an RSA key or a P-256, P-384 or P-521 key.");

            // An RSA key is DER inside the bit string
            if (isRsa)
                UntrustedDer.EnsureShallow(info.PublicKeyData.GetOctets());

            var key = csr.GetPublicKey();
            if (key is RsaKeyParameters rsa)
            {
                if (rsa.Modulus.BitLength is < MinRsaBits or > MaxRsaBits)
                    return Result<AsymmetricKeyParameter>.Fail(ResultStatus.Invalid, $"RSA keys must be between {MinRsaBits} and {MaxRsaBits} bits; this one has {rsa.Modulus.BitLength}.");

                if (rsa.Exponent.CompareTo(Org.BouncyCastle.Math.BigInteger.ValueOf(MinRsaExponent)) < 0 || !rsa.Exponent.TestBit(0))
                    return Result<AsymmetricKeyParameter>.Fail(ResultStatus.Invalid, $"The RSA key's public exponent must be an odd number of at least {MinRsaExponent}.");
            }

            return Result<AsymmetricKeyParameter>.Ok(key);
        }

        private static bool IsAcceptedSignature(AlgorithmIdentifier algorithm)
        {
            if (!algorithm.Algorithm.Equals(PkcsObjectIdentifiers.IdRsassaPss))
                return _signatureAlgorithms.Contains(algorithm.Algorithm.Id);

            // Without parameters PSS means SHA-1
            return algorithm.Parameters is not null
                && _pssDigests.Contains(RsassaPssParameters.GetInstance(algorithm.Parameters).HashAlgorithm.Algorithm.Id);
        }

        private static bool RequestsCa(X509Extensions extensions)
        {
            var extension = extensions?.GetExtension(X509Extensions.BasicConstraints);

            return extension is not null && BasicConstraints.GetInstance(ReadValue(extension)).IsCA();
        }

        private static DistinguishedName ReadSubject(X509Name name, List<string> ignored)
        {
            var subject = new DistinguishedName();

            // Read from the ASN.1, because X509Name returns some values escaped
            foreach (Asn1Encodable rdn in Asn1Sequence.GetInstance(name.ToAsn1Object()))
            {
                foreach (Asn1Encodable item in Asn1Set.GetInstance(rdn.ToAsn1Object()))
                {
                    var attribute = Asn1Sequence.GetInstance(item.ToAsn1Object());
                    var oid = DerObjectIdentifier.GetInstance(attribute[0]).Id;
                    var value = ReadText(attribute[1].ToAsn1Object());

                    if (value is { Length: 0 })
                        continue;

                    if (!IsPrintable(value))
                        ignored.Add($"Subject {AttributeName(oid)}: contains characters that cannot be used");
                    else if (!TrySetAttribute(subject, oid, value))
                        ignored.Add($"Subject {AttributeName(oid)}: {value}");
                }
            }

            return subject;
        }

        // False when Notary has no field for the attribute, or the field already holds an earlier value
        private static bool TrySetAttribute(DistinguishedName subject, string oid, string value)
        {
            switch (oid)
            {
                case "2.5.4.3" when subject.CommonName is null:
                    subject.CommonName = value;
                    return true;
                case "2.5.4.6" when subject.Country is null:
                    subject.Country = value;
                    return true;
                case "2.5.4.7" when subject.Locale is null:
                    subject.Locale = value;
                    return true;
                case "2.5.4.8" when subject.StateProvince is null:
                    subject.StateProvince = value;
                    return true;
                case "2.5.4.10" when subject.Organization is null:
                    subject.Organization = value;
                    return true;
                case "2.5.4.11" when subject.OrganizationalUnit is null:
                    subject.OrganizationalUnit = value;
                    return true;
                default:
                    return false;
            }
        }

        private static string AttributeName(string oid) => oid switch
        {
            "2.5.4.3" => "common name",
            "2.5.4.5" => "serial number",
            "2.5.4.6" => "country",
            "2.5.4.7" => "locality",
            "2.5.4.8" => "state",
            "2.5.4.10" => "organization",
            "2.5.4.11" => "organizational unit",
            "1.2.840.113549.1.9.1" => "e-mail address",
            _ => $"attribute {oid}"
        };

        private static List<SubjectAlternativeName> ReadAlternativeNames(X509Extensions extensions, List<string> ignored)
        {
            List<SubjectAlternativeName> names = [];
            var extension = extensions?.GetExtension(X509Extensions.SubjectAlternativeName);
            if (extension is null)
                return names;

            foreach (var name in GeneralNames.GetInstance(ReadValue(extension)).GetNames())
            {
                switch (name.TagNo)
                {
                    case GeneralName.DnsName:
                        AddName(SanKind.Dns, "a DNS name", ReadText(name.Name.ToAsn1Object()));
                        break;
                    case GeneralName.Rfc822Name:
                        AddName(SanKind.Email, "an e-mail address", ReadText(name.Name.ToAsn1Object()));
                        break;
                    case GeneralName.UniformResourceIdentifier:
                        AddName(SanKind.Uri, "a URI", ReadText(name.Name.ToAsn1Object()));
                        break;
                    case GeneralName.IPAddress:
                        var address = Asn1OctetString.GetInstance(name.Name).GetOctets();
                        AddName(SanKind.IpAddress, "an IP address", address.Length is 4 or 16 ? new IPAddress(address).ToString() : null);
                        break;
                    case GeneralName.OtherName:
                        ReadOtherName(Asn1Sequence.GetInstance(name.Name));
                        break;
                    default:
                        ignored.Add($"Alternative name of an unsupported type ({name.TagNo})");
                        break;
                }
            }

            return names;

            void ReadOtherName(Asn1Sequence otherName)
            {
                var oid = DerObjectIdentifier.GetInstance(otherName[0]).Id;
                if (oid != UserPrincipalName.Oid)
                {
                    ignored.Add($"Alternative name of an unsupported type ({oid})");
                    return;
                }

                var upn = ReadText(Asn1TaggedObject.GetInstance(otherName[1]).GetExplicitBaseObject().ToAsn1Object());
                AddName(SanKind.UserPrincipal, "a user principal name", UserPrincipalName.Check(upn).IsSuccess ? upn : null);
            }

            void AddName(SanKind kind, string label, string value)
            {
                if (!string.IsNullOrWhiteSpace(value) && IsPrintable(value))
                    names.Add(new SubjectAlternativeName { Kind = kind, Name = value });
                else
                    ignored.Add($"Alternative name: {label} that is not valid");
            }
        }

        private static void AddIgnoredExtensions(X509Extensions extensions, List<string> ignored)
        {
            foreach (var oid in extensions?.GetExtensionOids() ?? [])
            {
                if (oid.Equals(X509Extensions.SubjectAlternativeName))
                    continue;

                ignored.Add(oid.Id switch
                {
                    "2.5.29.14" => "Requested subject key identifier (calculated by Notary)",
                    "2.5.29.15" => "Requested key usages (set by the issuing CA)",
                    "2.5.29.19" => "Requested basic constraints (set by Notary)",
                    "2.5.29.37" => "Requested extended key usages (set by the issuing CA)",
                    _ => $"Requested extension {oid.Id}"
                });
            }
        }

        // Null for a value that is not text
        private static string ReadText(Asn1Object value) => value switch
        {
            DerUtf8String or DerPrintableString or DerIA5String or DerBmpString or DerT61String => ((IAsn1String)value).GetString(),
            _ => null
        };

        // Control and invisible formatting characters can disguise a name
        private static bool IsPrintable(string value) => value is not null && value.EnumerateRunes().All(r =>
            Rune.GetUnicodeCategory(r) is not (UnicodeCategory.Control or UnicodeCategory.Format
                or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator));

        private static Asn1Object ReadValue(X509Extension extension)
        {
            UntrustedDer.EnsureShallow(extension.Value.GetOctets());

            return extension.GetParsedValue().ToAsn1Object();
        }

        private static Result<CsrDetails> Invalid(string error) => Result<CsrDetails>.Fail(ResultStatus.Invalid, error);
    }
}
