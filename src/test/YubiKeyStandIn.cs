using log4net;
using Moq;
using Notary.Contract;
using Notary.Service;
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.Sec;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Generators;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.X509;

namespace Notary.Test;

/// <summary>
/// Generated certificates with the names and shape of Yubico's, because tests cannot make one that Yubico signed
/// </summary>
internal static class YubiKeyStandIn
{
    public const string OlderRoot = "CN=Yubico PIV Root CA Serial 263751";
    public const string NewerRoot = "CN=Yubico Attestation Root 1";
    public const string DeviceName = "CN=Yubico PIV Attestation";
    public const string YubicoArc = "1.3.6.1.4.1.41482.3.";

    public static readonly DateTimeOffset Now = new(2026, 6, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly AsymmetricCipherKeyPair AttestedKey = EcKey();
    public static readonly AsymmetricCipherKeyPair DeviceRsaKey = RsaKey();

    public static readonly Issued OlderRootCa = Ca(OlderRoot, null);
    public static readonly Issued NewerRootCa = Ca(NewerRoot, null);
    public static readonly Issued IntermediateCa = Ca("CN=Yubico Attestation Intermediate A 1", NewerRootCa);
    public static readonly Issued PivCa = Ca("CN=Yubico PIV Attestation A 1", IntermediateCa);
    public static readonly Issued FidoCa = Ca("CN=Yubico FIDO Attestation A 1", IntermediateCa);

    public static readonly Issued OlderDevice = Ca(DeviceName, OlderRootCa, DeviceRsaKey);
    public static readonly Issued NewerDevice = Ca(DeviceName, PivCa);

    public sealed record Issued(X509Certificate Certificate, AsymmetricCipherKeyPair Key);

    public static YubiKeyAttestationVerifier CreateVerifier()
    {
        var time = new Mock<TimeProvider>();
        time.Setup(t => t.GetUtcNow()).Returns(Now);

        return new YubiKeyAttestationVerifier(
            () => YubicoTrust.Create(OlderRootCa.Certificate, NewerRootCa.Certificate, [FidoCa.Certificate, PivCa.Certificate, IntermediateCa.Certificate]),
            time.Object,
            Mock.Of<ILog>());
    }

    public static X509Certificate Attest(
        Issued device,
        string slot = "9a",
        AsymmetricKeyParameter? key = null,
        (string, bool, byte[])[]? details = null,
        DateTime? from = null,
        DateTime? to = null,
        string signature = "SHA256") =>
        Issue($"CN=YubiKey PIV Attestation {slot}", device, key ?? AttestedKey.Public, details ?? Details(), from, to, signature);

    /// <summary>
    /// The extensions of an attestation, with some replaced or, when null, left out
    /// </summary>
    public static (string, bool, byte[])[] Details(params (string Oid, byte[]? Value)[] changes)
    {
        var values = new Dictionary<string, byte[]?>
        {
            ["3"] = [5, 7, 4],
            ["7"] = new DerInteger(12345678).GetDerEncoded(),
            ["8"] = [3, 3],
            ["9"] = [3]
        };
        foreach (var (oid, value) in changes)
            values[oid] = value;

        return [.. values.Where(v => v.Value is not null).Select(v => (YubicoArc + v.Key, false, v.Value!))];
    }

    public static Issued Ca(
        string name,
        Issued? issuer,
        AsymmetricCipherKeyPair? key = null,
        DateTime? from = null,
        DateTime? to = null,
        string signature = "SHA256")
    {
        key ??= EcKey();
        var certificate = Issue(name, issuer ?? new Issued(null!, key), key.Public,
            [(X509Extensions.BasicConstraints.Id, true, new BasicConstraints(true).GetDerEncoded())], from, to, signature);

        return new Issued(certificate, key);
    }

    public static X509Certificate Issue(
        string name,
        Issued issuer,
        AsymmetricKeyParameter key,
        (string Oid, bool Critical, byte[] Value)[] extensions,
        DateTime? from = null,
        DateTime? to = null,
        string signature = "SHA256") =>
        new(X509CertificateStructure.GetInstance(Asn1Object.FromByteArray(Encode(name, issuer, key, extensions, from, to, signature))));

    // Built from ASN.1, because the usual generator refuses extensions that are not valid
    public static byte[] Encode(
        string name,
        Issued issuer,
        AsymmetricKeyParameter key,
        (string Oid, bool Critical, byte[] Value)[] extensions,
        DateTime? from = null,
        DateTime? to = null,
        string signature = "SHA256")
    {
        if (!signature.Contains("WITH"))
            signature += issuer.Key.Private is ECPrivateKeyParameters ? "WITHECDSA" : "WITHRSA";
        var signer = new Asn1SignatureFactory(signature, issuer.Key.Private);
        var algorithm = (AlgorithmIdentifier)signer.AlgorithmDetails;

        var generator = new V3TbsCertificateGenerator();
        generator.SetSerialNumber(new DerInteger(new BigInteger(64, new SecureRandom())));
        generator.SetSignature(algorithm);
        generator.SetIssuer(issuer.Certificate?.SubjectDN ?? new X509Name(name));
        generator.SetSubject(new X509Name(name));
        generator.SetStartDate(new Time(from ?? new DateTime(2016, 3, 14, 0, 0, 0, DateTimeKind.Utc)));
        generator.SetEndDate(new Time(to ?? new DateTime(9999, 12, 31, 23, 59, 59, DateTimeKind.Utc)));
        generator.SetSubjectPublicKeyInfo(SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(key));
        if (extensions.Length > 0)
        {
            generator.SetExtensions(new X509Extensions(
                extensions.Select(e => new DerObjectIdentifier(e.Oid)).ToList(),
                extensions.ToDictionary(e => new DerObjectIdentifier(e.Oid), e => new X509Extension(e.Critical, new DerOctetString(e.Value)))));
        }

        var body = generator.GenerateTbsCertificate();
        var calculator = signer.CreateCalculator();
        calculator.Stream.Write(body.GetDerEncoded());
        calculator.Stream.Dispose();

        return new DerSequence(body, algorithm, new DerBitString(((IBlockResult)calculator.GetResult()).Collect())).GetDerEncoded();
    }

    public static byte[] PublicKey(AsymmetricKeyParameter key) => SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(key).GetDerEncoded();

    public static AsymmetricCipherKeyPair EcKey()
    {
        var generator = new ECKeyPairGenerator();
        generator.Init(new ECKeyGenerationParameters(SecObjectIdentifiers.SecP256r1, new SecureRandom()));

        return generator.GenerateKeyPair();
    }

    public static AsymmetricCipherKeyPair RsaKey()
    {
        var generator = new RsaKeyPairGenerator();
        generator.Init(new KeyGenerationParameters(new SecureRandom(), 2048));

        return generator.GenerateKeyPair();
    }
}
