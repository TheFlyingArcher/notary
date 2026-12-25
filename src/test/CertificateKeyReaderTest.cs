using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Notary.Security;

namespace Notary.Test;

public class CertificateKeyReaderTest
{
    [TestCase("1.2.840.10045.3.1.7", EllipticCurve.P256)]
    [TestCase("1.3.132.0.34", EllipticCurve.P384)]
    [TestCase("1.3.132.0.35", EllipticCurve.P521)]
    public void EcCertificate_ReportsItsCurve(string curveOid, EllipticCurve expected)
    {
        using var key = ECDsa.Create(ECCurve.CreateFromValue(curveOid));

        var spec = CertificateKeyReader.Read(Pem(new("CN=ec", key, HashAlgorithmName.SHA256)));

        Assert.That(spec.IsSuccess, Is.True, spec.Error);
        Assert.That(spec.Value, Is.EqualTo(new KeySpec(Algorithm.EllipticCurve, expected, null)));
    }

    [TestCase(2048)]
    [TestCase(3072)]
    public void RsaCertificate_ReportsItsSize(int bits)
    {
        using var key = RSA.Create(bits);

        var spec = CertificateKeyReader.Read(Pem(new("CN=rsa", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)));

        Assert.That(spec.IsSuccess, Is.True, spec.Error);
        Assert.That(spec.Value, Is.EqualTo(new KeySpec(Algorithm.RSA, null, bits)));
    }

    [Test]
    public void UnsupportedCurve_IsInvalid()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.brainpoolP256r1);

        Assert.That(CertificateKeyReader.Read(Pem(new("CN=bp", key, HashAlgorithmName.SHA256))).Status, Is.EqualTo(ResultStatus.Invalid));
    }

    [Test]
    public void ExplicitCurveParameters_AreInvalid()
    {
        // As written by early versions of Notary
        var curve = Org.BouncyCastle.Asn1.Sec.SecNamedCurves.GetByName("secp256r1");
        var generator = new ECKeyPairGenerator();
        generator.Init(new ECKeyGenerationParameters(new ECDomainParameters(curve.Curve, curve.G, curve.N, curve.H), new SecureRandom()));
        var pair = generator.GenerateKeyPair();
        var name = new Org.BouncyCastle.Asn1.X509.X509Name("CN=explicit");
        var builder = new Org.BouncyCastle.X509.X509V3CertificateGenerator();
        builder.SetSerialNumber(BigInteger.One);
        builder.SetIssuerDN(name);
        builder.SetSubjectDN(name);
        builder.SetNotBefore(DateTime.UtcNow.AddDays(-1));
        builder.SetNotAfter(DateTime.UtcNow.AddDays(1));
        builder.SetPublicKey(pair.Public);
        var certificate = builder.Generate(new Org.BouncyCastle.Crypto.Operators.Asn1SignatureFactory("SHA256WITHECDSA", pair.Private));

        var spec = CertificateKeyReader.Read(PemEncoding.WriteString("CERTIFICATE", certificate.GetEncoded()));

        Assert.That(spec.Status, Is.EqualTo(ResultStatus.Invalid));
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("not a certificate")]
    [TestCase("-----BEGIN CERTIFICATE-----\nAAAA\n-----END CERTIFICATE-----")]
    public void UnreadableInput_IsInvalid(string? pem)
    {
        Assert.That(CertificateKeyReader.Read(pem).Status, Is.EqualTo(ResultStatus.Invalid));
    }

    private static string Pem(System.Security.Cryptography.X509Certificates.CertificateRequest request)
    {
        using var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return certificate.ExportCertificatePem();
    }
}
