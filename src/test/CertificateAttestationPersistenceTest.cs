using AutoMapper;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using Notary.Contract;
using Notary.Data;
using Notary.Data.Model;

namespace Notary.Test;

public class CertificateAttestationPersistenceTest
{
    private static readonly DateTime _verified = new(2026, 12, 23, 20, 0, 0, DateTimeKind.Utc);

    private IMapper _mapper;

    [SetUp]
    public void SetUp()
    {
        _mapper = new MapperConfiguration(c => c.AddProfile<ModelMapProfile>(), NullLoggerFactory.Instance).CreateMapper();
    }

    private static IEnumerable<YubiKeyAttestation> Attestations()
    {
        yield return new YubiKeyAttestation(uint.MaxValue, new Version(5, 7, 4), "9a", PivPinPolicy.Always, PivTouchPolicy.Cached, YubiKeyFormFactor.UsbCNano);
        yield return new YubiKeyAttestation(1, new Version(4, 3, 5), "95", PivPinPolicy.Unknown, PivTouchPolicy.Unknown, null);
    }

    [TestCaseSource(nameof(Attestations))]
    public void Attestation_SurvivesSavingAndLoading(YubiKeyAttestation yubiKey)
    {
        var certificate = NewCertificate();
        certificate.Attestation = new CertificateAttestation(yubiKey, _verified);

        var loaded = Load(Save(certificate));

        Assert.That(loaded.Attestation, Is.EqualTo(certificate.Attestation));
        Assert.That(loaded.Attestation.VerifiedAt.Kind, Is.EqualTo(DateTimeKind.Utc));
    }

    [Test]
    public void Policies_AreStoredByName()
    {
        var certificate = NewCertificate();
        certificate.Attestation = new CertificateAttestation(Attestations().First(), _verified);

        var stored = Save(certificate)["attestation"].AsBsonDocument;

        Assert.That((stored["pin"].AsString, stored["touch"].AsString, stored["form"].AsString), Is.EqualTo(("Always", "Cached", "UsbCNano")));
    }

    // Every certificate saved before attestation existed looks like this
    [Test]
    public void CertificateWithoutAttestation_StoresNothing_AndLoads()
    {
        var stored = Save(NewCertificate());

        Assert.That(stored.Contains("attestation"), Is.False);
        Assert.That(Load(stored).Attestation, Is.Null);
    }

    private BsonDocument Save(Certificate certificate) => _mapper.Map<CertificateModel>(certificate).ToBsonDocument();

    private Certificate Load(BsonDocument document) => _mapper.Map<Certificate>(BsonSerializer.Deserialize<CertificateModel>(document));

    private static Certificate NewCertificate() => new()
    {
        CertificateKeyUsage = [],
        Data = "data",
        ExtendedKeyUsages = [],
        Issuer = new DistinguishedName(),
        IssuingSlug = "ca",
        Name = "card",
        NotAfter = _verified.AddYears(1),
        NotBefore = _verified,
        SerialNumber = "01",
        SignatureAlgorithm = "SHA256WithECDSA",
        Subject = new DistinguishedName(),
        Thumbprint = "00"
    };
}
