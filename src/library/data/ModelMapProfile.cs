using System;
using System.Text;

using AutoMapper;
using Notary.Contract;
using Notary.Data.Model;

namespace Notary.Data;

/// <summary>
/// A profile to map database models to over-the-wire contracts
/// </summary>
public class ModelMapProfile : Profile
{
    /// <summary>
    /// Instantiate a new model mapping profile
    /// </summary>
    public ModelMapProfile()
    {
        // Sub types
        CreateMap<Address, AddressModel>().ReverseMap();
        CreateMap<DistinguishedName, DistinguishedNameModel>().ReverseMap();
        CreateMap<SubjectAlternativeName, SanModel>().ReverseMap();

        // Written out because the records have no setters. Most certificates have no attestation
        CreateMap<CertificateAttestation, CertificateAttestationModel>()
            .ConvertUsing((a, _) => a == null ? null : new CertificateAttestationModel
            {
                Serial = a.YubiKey.Serial,
                Firmware = a.YubiKey.Firmware.ToString(),
                Slot = a.YubiKey.Slot,
                PinPolicy = a.YubiKey.PinPolicy,
                TouchPolicy = a.YubiKey.TouchPolicy,
                FormFactor = a.YubiKey.FormFactor,
                VerifiedAt = a.VerifiedAt
            });
        CreateMap<CertificateAttestationModel, CertificateAttestation>()
            .ConvertUsing((m, _) => m == null ? null : new CertificateAttestation(
                new YubiKeyAttestation(m.Serial, Version.Parse(m.Firmware), m.Slot, m.PinPolicy, m.TouchPolicy, m.FormFactor),
                m.VerifiedAt));

        // Core models
        CreateMap<AsymmetricKey, AsymmetricKeyModel>()
            .ForMember(c => c.EncryptedPrivateKey, m => m.MapFrom(n => Encoding.Default.GetString(n.EncryptedPrivateKey)))
            .ReverseMap()
            .ForMember(m => m.EncryptedPrivateKey, c => c.MapFrom(d => Encoding.Default.GetBytes(d.EncryptedPrivateKey)));
        CreateMap<Certificate, CertificateModel>().ReverseMap();
        // AutoMapper turns null collections into empty ones; keep the Custom usages null when unset so
        // legacy CAs stay distinguishable and no empty arrays are written to the database
        CreateMap<CertificateAuthority, CertificateAuthorityModel>()
            .AfterMap((c, m) =>
            {
                if (c.CustomKeyUsages is null)
                    m.CustomKeyUsages = null;
                if (c.CustomExtendedKeyUsages is null)
                    m.CustomExtendedKeyUsages = null;
            })
            .ReverseMap()
            .AfterMap((m, c) =>
            {
                if (m.CustomKeyUsages is null)
                    c.CustomKeyUsages = null;
                if (m.CustomExtendedKeyUsages is null)
                    c.CustomExtendedKeyUsages = null;
            });
        CreateMap<Revocation, RevocationModel>().ReverseMap();
        CreateMap<CrlRecord, CrlRecordModel>().ReverseMap();
    }
}
