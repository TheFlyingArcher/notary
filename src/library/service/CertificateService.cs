using System;
using System.Collections.Generic;
using System.Text;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;

using log4net;

#region Bouncy Castle Usings
using Org.BouncyCastle.Asn1;
using Org.BouncyCastle.Asn1.X509;
using Org.BouncyCastle.Cms;
using Org.BouncyCastle.Crypto;
using Org.BouncyCastle.Crypto.Digests;
using Org.BouncyCastle.Crypto.Operators;
using Org.BouncyCastle.Math;
using Org.BouncyCastle.Pkcs;
using Org.BouncyCastle.Security;
using Org.BouncyCastle.Utilities.Collections;
using Org.BouncyCastle.Utilities.Encoders;
using Org.BouncyCastle.X509;
#endregion

using Notary.Configuration;
using Notary.Contract;
using Notary.Interface.Repository;
using Notary.Interface.Service;
using Notary.Security;
using Notary.Logging;
using Notary.Profiles;
using Notary.Validity;

namespace Notary.Service
{
    public class CertificateService : CryptographicEntityService<Certificate>, ICertificateService
    {
        public CertificateService(
            NotaryConfiguration config,
            IAsymmetricKeyService keyService,
            ICertificateRepository repository,
            ICertificateAuthorityRepository certificateAuthorityRepository,
            IRevocationRepository revocationRepository,
            ICrlBaseUrlProvider crlBaseUrlProvider,
            IYubiKeyAttestationVerifier attestationVerifier,
            ILog log) : base(repository, log)
        {
            Configuration = config;
            KeyService = keyService;
            CertificateAuthorityRepository = certificateAuthorityRepository;
            RevocationRepository = revocationRepository;
            CrlBaseUrlProvider = crlBaseUrlProvider;
            AttestationVerifier = attestationVerifier;
        }

        [NotaryAuthorize(NotaryOperation.CertificateList)]
        public override Task<List<Certificate>> GetAllAsync() => base.GetAllAsync();

        [NotaryAuthorize(NotaryOperation.CertificateGet)]
        public override Task<Certificate> GetAsync(string slug) => base.GetAsync(slug);

        [NotaryAuthorize(NotaryOperation.CertificateRevoke)]
        public override Task DeleteAsync(string slug, string updatedBySlug) => base.DeleteAsync(slug, updatedBySlug);

        [NotaryAuthorize(NotaryOperation.CertificateCreate)]
        public override Task SaveAsync(Certificate entity, string updatedBySlug) => base.SaveAsync(entity, updatedBySlug);

        private static CertificateKeyUsage[] DecodeKeyUsages(IEnumerable<int> flags)
        {
            int combined = (flags ?? []).Aggregate(0, (all, flag) => all | flag);
            return [.. Enum.GetValues<CertificateKeyUsage>().Where(u => (combined & (int)u) != 0)];
        }

        [NotaryAuthorize(NotaryOperation.CertificateCreate)]
        public async Task<Result<Certificate>> IssueCertificateAsync(CertificateRequest request)
        {
            try
            {
                var subjectCheck = request.Subject.Check();
                if (!subjectCheck.IsSuccess)
                    return Result<Certificate>.Fail(subjectCheck.Status, subjectCheck.Error);

                if (request.PathLengthConstraint is < 0)
                    return Result<Certificate>.Fail(ResultStatus.Invalid, "The path length constraint cannot be negative.");

                if (request.PathLengthConstraint.HasValue && !request.IsCaCertificate)
                    return Result<Certificate>.Fail(ResultStatus.Invalid, "A path length constraint applies only to CA certificates.");

                var requestedKeyUsages = DecodeKeyUsages(request.CertificateKeyUsageFlags);
                var keyUsageCheck = CaProfileCatalog.CheckKeyUsagesForAlgorithm(request.KeyAlgorithm, requestedKeyUsages);
                if (!keyUsageCheck.IsSuccess)
                    return Result<Certificate>.Fail(keyUsageCheck.Status, keyUsageCheck.Error);

                var namesCheck = CheckAlternativeNames(request.SubjectAlternativeNames);
                if (!namesCheck.IsSuccess)
                    return Result<Certificate>.Fail(namesCheck.Status, namesCheck.Error);

                IssuerContext issuer = null;

                if (!string.IsNullOrEmpty(request.ParentCertificateSlug))
                {
                    var parentCert = await GetAsync(request.ParentCertificateSlug);
                    if (parentCert == null)
                        throw new InvalidOperationException("Given certificate was not found");

                    var statusCheck = await CheckIssuerStatusAsync(parentCert);
                    if (!statusCheck.IsSuccess)
                        return Result<Certificate>.Fail(statusCheck.Status, statusCheck.Error);

                    var validity = ValidityPolicy.CheckWithinIssuer(request.NotBefore, request.NotAfter, parentCert.NotBefore, parentCert.NotAfter);
                    if (!validity.IsSuccess)
                        return Result<Certificate>.Fail(validity.Status, validity.Error);

                    // A leaf must follow the purpose of the CA that issues it. A certificate with no CA record
                    // behind it has no purpose and is unrestricted, as before.
                    if (!request.IsCaCertificate)
                    {
                        var issuingCa = await CertificateAuthorityRepository.GetByCertificateSlugAsync(parentCert.Slug);
                        if (issuingCa != null)
                        {
                            var leafCheck = CaProfileCatalog.CheckLeaf(
                                CaProfileCatalog.Resolve(issuingCa),
                                request.KeyAlgorithm,
                                requestedKeyUsages,
                                request.ExtendedKeyUsages);
                            if (!leafCheck.IsSuccess)
                                return Result<Certificate>.Fail(leafCheck.Status, leafCheck.Error);
                        }
                    }

                    // Checked before a key is generated or anything saved
                    var issuerResult = await GetIssuerAsync(parentCert, new KeySpec(request.KeyAlgorithm, request.Curve, request.KeySize));
                    if (!issuerResult.IsSuccess)
                        return Result<Certificate>.Fail(issuerResult.Status, issuerResult.Error);

                    issuer = issuerResult.Value;
                }

                var newKey = new AsymmetricKey
                {
                    Active = true,
                    Created = DateTime.UtcNow,
                    CreatedBySlug = request.RequestedBySlug,
                    KeyAlgorithm = request.KeyAlgorithm,
                    KeyCurve = request.Curve,
                    KeyLength = request.KeySize,
                    Name = request.Name,
                    NotAfter = request.NotAfter,
                    NotBefore = request.NotBefore
                };

                var certificateKeyPair = await GenerateKeyPair(newKey);
                var certificate = await BuildCertificateAsync(request, certificateKeyPair.Public, issuer, certificateKeyPair, newKey.Slug);

                await SaveAsync(certificate, request.RequestedBySlug);

                return Result<Certificate>.Ok(certificate);
            }
            catch (Exception ex)
            {
                throw ex.IfNotLoggedThenLog(Logger);
            }
        }

        [NotaryAuthorize(NotaryOperation.CertificateCreate)]
        public Result<CsrDetails> ReadCsr(byte[] csr) => CsrParser.Parse(csr);

        [NotaryAuthorize(NotaryOperation.CertificateCreate)]
        public Result<YubiKeyAttestation> CheckAttestation(byte[] csr, YubiKeyAttestationFiles attestation)
        {
            ArgumentNullException.ThrowIfNull(attestation);

            var details = CsrParser.Parse(csr);

            return details.IsSuccess
                ? AttestationVerifier.Verify(attestation.Attestation, attestation.Device, details.Value.PublicKey)
                : Result<YubiKeyAttestation>.Fail(details.Status, details.Error);
        }

        [NotaryAuthorize(NotaryOperation.CertificateCreate)]
        public async Task<Result<Certificate>> IssueFromCsrAsync(CsrIssueRequest request, CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            try
            {
                // Read again here, whatever was shown to the user
                var csr = CsrParser.Parse(request.Csr);
                if (!csr.IsSuccess)
                    return Result<Certificate>.Fail(csr.Status, csr.Error);

                CertificateAttestation attestation = null;
                if (request.Attestation is not null)
                {
                    // Checked here even if the user was shown a result, because nothing proves that it was for these files
                    var yubiKey = AttestationVerifier.Verify(request.Attestation.Attestation, request.Attestation.Device, csr.Value.PublicKey);
                    if (!yubiKey.IsSuccess)
                        return Result<Certificate>.Fail(yubiKey.Status, yubiKey.Error);

                    attestation = new CertificateAttestation(yubiKey.Value, DateTime.UtcNow);
                }

                if (string.IsNullOrWhiteSpace(request.Name))
                    return Result<Certificate>.Fail(ResultStatus.Invalid, "The certificate needs a name.");

                if (request.Subject is null)
                    return Result<Certificate>.Fail(ResultStatus.Invalid, "The certificate needs a subject.");

                var subjectCheck = request.Subject.Check();
                if (!subjectCheck.IsSuccess)
                    return Result<Certificate>.Fail(subjectCheck.Status, subjectCheck.Error);

                var namesCheck = CheckAlternativeNames(request.SubjectAlternativeNames);
                if (!namesCheck.IsSuccess)
                    return Result<Certificate>.Fail(namesCheck.Status, namesCheck.Error);

                var ca = string.IsNullOrEmpty(request.CaSlug) ? null : await CertificateAuthorityRepository.GetAsync(request.CaSlug);
                var caCertificate = ca == null ? null : await GetAsync(ca.CertificateSlug);
                if (caCertificate == null)
                    return Result<Certificate>.Fail(ResultStatus.NotFound, "The issuing certificate authority was not found.");

                var profile = CaProfileCatalog.Resolve(ca);
                if (!ca.IsIssuer || !profile.IssuesLeafCertificates)
                    return Result<Certificate>.Fail(ResultStatus.Invalid, $"The CA '{ca.Name}' does not issue end-entity certificates.");

                var statusCheck = await CheckIssuerStatusAsync(caCertificate);
                if (!statusCheck.IsSuccess)
                    return Result<Certificate>.Fail(statusCheck.Status, statusCheck.Error);

                var notBefore = DateTime.UtcNow;
                var validity = ValidityPolicy.CheckWithinIssuer(notBefore, request.NotAfter, caCertificate.NotBefore, caCertificate.NotAfter);
                if (!validity.IsSuccess)
                    return Result<Certificate>.Fail(validity.Status, validity.Error);

                var usages = ResolveCsrUsages(profile, csr.Value.Key.Algorithm, request);
                if (!usages.IsSuccess)
                    return Result<Certificate>.Fail(usages.Status, usages.Error);

                var issuer = await GetIssuerAsync(caCertificate, csr.Value.Key);
                if (!issuer.IsSuccess)
                    return Result<Certificate>.Fail(issuer.Status, issuer.Error);

                var publicKey = PublicKeyFactory.CreateKey(csr.Value.PublicKey);
                var keyCheck = await CheckKeyMayBeCertifiedAsync(publicKey, cancellationToken);
                if (!keyCheck.IsSuccess)
                    return Result<Certificate>.Fail(keyCheck.Status, keyCheck.Error);

                var certificate = await BuildCertificateAsync(
                    new CertificateRequest
                    {
                        CertificateKeyUsageFlags = [.. usages.Value.KeyUsages.Select(u => (int)u)],
                        ExtendedKeyUsages = usages.Value.ExtendedKeyUsages,
                        IsCaCertificate = false,
                        Name = request.Name,
                        NotAfter = request.NotAfter,
                        NotBefore = notBefore,
                        ParentCertificateSlug = caCertificate.Slug,
                        RequestedBySlug = request.RequestedBySlug,
                        Subject = request.Subject,
                        SubjectAlternativeNames = [.. request.SubjectAlternativeNames ?? []]
                    },
                    publicKey,
                    issuer.Value,
                    null,
                    null);

                // The whole point of a CSR: never save a certificate for any other key
                var issuedKey = SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(GetX509FromPem(certificate.Data).GetPublicKey());
                if (!issuedKey.GetDerEncoded().AsSpan().SequenceEqual(csr.Value.PublicKey))
                    throw new InvalidOperationException("The issued certificate does not hold the public key of the certificate signing request.");

                certificate.Attestation = attestation;

                cancellationToken.ThrowIfCancellationRequested();
                await SaveAsync(certificate, request.RequestedBySlug);

                return Result<Certificate>.Ok(certificate);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw ex.IfNotLoggedThenLog(Logger);
            }
        }

        [NotaryAuthorize(NotaryOperation.CertificateGet)]
        public async Task<Result> CheckIssuerAsync(string certificateSlug)
        {
            var certificate = await GetAsync(certificateSlug);

            return certificate == null
                ? Result.Fail(ResultStatus.NotFound, "The issuing certificate authority's certificate was not found.")
                : await CheckIssuerStatusAsync(certificate);
        }

        private static Result CheckAlternativeNames(IEnumerable<SubjectAlternativeName> names)
        {
            foreach (var name in names ?? [])
            {
                var nameCheck = AlternativeNames.Check(name);
                if (!nameCheck.IsSuccess)
                    return nameCheck;
            }

            return Result.Ok();
        }

        private sealed record LeafUsages(IReadOnlyList<CertificateKeyUsage> KeyUsages, IReadOnlyList<string> ExtendedKeyUsages);

        /// <summary>
        /// Decide the usages of a certificate issued from a CSR: a CA with a purpose sets them, any other CA leaves them
        /// to the caller within its limits
        /// </summary>
        private static Result<LeafUsages> ResolveCsrUsages(CaProfile profile, Algorithm keyAlgorithm, CsrIssueRequest request)
        {
            CertificateKeyUsage[] keyUsages = [.. (request.KeyUsages ?? []).Distinct()];
            string[] extendedKeyUsages = [.. (request.ExtendedKeyUsages ?? []).Distinct()];

            if (profile.LocksLeafUsages)
            {
                return keyUsages.Length > 0 || extendedKeyUsages.Length > 0
                    ? Result<LeafUsages>.Fail(ResultStatus.Invalid, $"The {profile.DisplayName} CA sets the usages of its certificates, so they cannot be chosen.")
                    : Result<LeafUsages>.Ok(new LeafUsages(profile.GetLeafKeyUsages(keyAlgorithm), profile.LeafExtendedKeyUsages));
            }

            // An empty Key Usage extension is invalid (RFC 5280)
            if (keyUsages.Length == 0)
                return Result<LeafUsages>.Fail(ResultStatus.Invalid, "Choose at least one key usage.");

            if (keyUsages.Any(u => u is CertificateKeyUsage.KeyCertSign or CertificateKeyUsage.CrlSign))
                return Result<LeafUsages>.Fail(ResultStatus.Invalid, "Only a certificate authority may sign certificates or CRLs.");

            var leafCheck = CaProfileCatalog.CheckLeaf(profile, keyAlgorithm, keyUsages, extendedKeyUsages);

            return leafCheck.IsSuccess
                ? Result<LeafUsages>.Ok(new LeafUsages(keyUsages, extendedKeyUsages))
                : Result<LeafUsages>.Fail(leafCheck.Status, leafCheck.Error);
        }

        /// <summary>
        /// Check that a CA certificate, and every CA certificate above it, is in force. The whole chain is checked
        /// because putting a CA on hold does not mark what it issued.
        /// </summary>
        private async Task<Result> CheckIssuerStatusAsync(Certificate issuer)
        {
            var now = DateTime.UtcNow;
            var visited = new HashSet<string>();

            for (var current = issuer; ;)
            {
                if (!visited.Add(current.Slug))
                    return Result.Fail(ResultStatus.Invalid, $"The chain of the issuing CA '{issuer.Name}' loops back on itself.");

                if (!current.IsCaCertificate)
                    return Result.Fail(ResultStatus.Invalid, $"'{current.Name}' is not a certificate authority, so it cannot issue certificates.");

                if (current.RevocationDate.HasValue)
                    return Result.Fail(ResultStatus.Invalid, $"The CA '{current.Name}' is revoked or on hold, so nothing can be issued under it.");

                if (current.NotAfter <= now)
                    return Result.Fail(ResultStatus.Invalid, $"The CA '{current.Name}' has expired, so nothing can be issued under it.");

                if (current.NotBefore > now)
                    return Result.Fail(ResultStatus.Invalid, $"The CA '{current.Name}' is not valid until {current.NotBefore:yyyy-MM-dd}, so nothing can be issued under it yet.");

                if (string.IsNullOrEmpty(current.IssuingSlug))
                    return Result.Ok();

                var parent = await GetAsync(current.IssuingSlug);
                if (parent == null)
                    return Result.Fail(ResultStatus.NotFound, $"The CA that issued '{current.Name}' was not found, so its status cannot be checked.");

                current = parent;
            }
        }

        /// <summary>
        /// What signing with a CA needs
        /// </summary>
        private sealed record IssuerContext(Certificate Certificate, X509Name Name, AsymmetricCipherKeyPair KeyPair, string CrlEndpoint);

        /// <summary>
        /// Load a CA's signing key, refusing a subject key weaker than it
        /// </summary>
        private async Task<Result<IssuerContext>> GetIssuerAsync(Certificate certificate, KeySpec subjectKey)
        {
            var keyPair = await KeyService.GetKeyPairAsync(certificate.KeySlug);
            if (keyPair == null)
                return Result<IssuerContext>.Fail(ResultStatus.NotFound, "The issuing certificate's key was not found.");

            // Nothing may be weaker than the CA that issues it
            var issuerSpec = KeySpecs.FromKey(keyPair.Public);
            if (!issuerSpec.IsSuccess)
                return Result<IssuerContext>.Fail(issuerSpec.Status, issuerSpec.Error);

            var strengthCheck = KeyStrength.CheckNotWeaker(issuerSpec.Value, subjectKey);
            if (!strengthCheck.IsSuccess)
                return Result<IssuerContext>.Fail(strengthCheck.Status, strengthCheck.Error);

            // Chains match on the name in the issuer's certificate, so copy it rather than rebuild it from the record
            var name = GetX509FromPem(certificate.Data).SubjectDN;

            return Result<IssuerContext>.Ok(new IssuerContext(certificate, name, keyPair, BuildCrlEndpoint(certificate.Slug)));
        }

        /// <summary>
        /// Check that a key from outside Notary is neither a CA's key nor one that was reported compromised. Any other
        /// key that already has a certificate may have another, as when one is renewed.
        /// </summary>
        private async Task<Result> CheckKeyMayBeCertifiedAsync(AsymmetricKeyParameter publicKey, CancellationToken cancellationToken)
        {
            foreach (var certificate in await GetAllAsync())
            {
                cancellationToken.ThrowIfCancellationRequested();

                AsymmetricKeyParameter existingKey;
                try
                {
                    existingKey = GetX509FromPem(certificate.Data).GetPublicKey();
                }
                catch (Exception ex)
                {
                    Logger.Warn($"The key of certificate {certificate.Slug} could not be read to compare it with a certificate signing request", ex);
                    if (certificate.IsCaCertificate)
                        return Result.Fail(ResultStatus.Failed, $"The certificate of the CA '{certificate.Name}' could not be read, so the request's key cannot be checked against it.");

                    continue;
                }

                if (!PublicKeys.AreSame(existingKey, publicKey))
                    continue;

                if (certificate.IsCaCertificate)
                    return Result.Fail(ResultStatus.Invalid, "The key in this request belongs to one of Notary's certificate authorities, so it cannot be used for another certificate.");

                if (!certificate.RevocationDate.HasValue)
                    continue;

                var revocation = await RevocationRepository.GetActiveByCertificateAsync(certificate.Slug);
                if (revocation is { Reason: RevocationReason.KeyCompromized })
                    return Result.Fail(ResultStatus.Invalid, $"The key in this request was reported compromised when the certificate '{certificate.Name}' was revoked. Generate a new key.");
            }

            return Result.Ok();
        }

        /// <summary>
        /// Sign a certificate and describe it for storage; it is not saved
        /// </summary>
        /// <param name="request">The contents of the certificate, already checked</param>
        /// <param name="publicKey">The key to certify</param>
        /// <param name="issuer">The issuing CA, or null for a self-signed certificate</param>
        /// <param name="selfSigningKeyPair">The key that signs a self-signed certificate; not used when there is an issuer</param>
        /// <param name="keySlug">The slug of the stored private key, or null when it is held outside Notary</param>
        private async Task<Certificate> BuildCertificateAsync(
            CertificateRequest request,
            AsymmetricKeyParameter publicKey,
            IssuerContext issuer,
            AsymmetricCipherKeyPair selfSigningKeyPair,
            string keySlug)
        {
            var random = GetSecureRandom();
            var subject = ToX509Name(request.Subject);
            var generatedCertificate = GenerateCertificate(
                request.SubjectAlternativeNames,
                subject,
                publicKey,
                GenerateSerialNumber(random),
                issuer?.Name ?? subject,
                request.NotAfter,
                issuer?.KeyPair ?? selfSigningKeyPair,
                request.IsCaCertificate,
                request.PathLengthConstraint,
                issuer?.CrlEndpoint,
                request.CertificateKeyUsageFlags.Aggregate(0, (all, flag) => all | flag),
                [.. request.ExtendedKeyUsages.Select(oid => new DerObjectIdentifier(oid))]);

            return new Certificate
            {
                Active = true,
                Created = DateTime.UtcNow,
                CreatedBySlug = request.RequestedBySlug,
                Data = await ConvertX509ToPemAsync(generatedCertificate),
                IsCaCertificate = request.IsCaCertificate,
                Issuer = issuer == null ? request.Subject : issuer.Certificate.Subject,
                IssuingSlug = request.ParentCertificateSlug,
                ExtendedKeyUsages = [.. request.ExtendedKeyUsages],
                KeySlug = keySlug,
                Name = request.Name,
                NotAfter = request.NotAfter,
                NotBefore = request.NotBefore,
                SerialNumber = generatedCertificate.SerialNumber.ToString(16),
                Subject = request.Subject,
                SignatureAlgorithm = generatedCertificate.SigAlgName,
                SubjectAlternativeNames = request.SubjectAlternativeNames,
                Thumbprint = GetThumbprint(generatedCertificate)
            };
        }

        [NotaryAuthorize(NotaryOperation.CertificateDownload)]
        public async Task<byte[]> RequestCertificateAsync(string slug, CertificateFormat format, string privateKeyPassword)
        {
            var certificate = await GetAsync(slug);
            if (certificate == null)
                return null;

            byte[] certificateBinary = null;

            X509Certificate cert = GetX509FromPem(certificate.Data);
            if (cert == null)
                return null;
            cert.CheckValidity();

            switch (format)
            {
                case CertificateFormat.Der:
                    certificateBinary = cert.GetEncoded();
                    break;
                case CertificateFormat.Pem:
                    certificateBinary = Encoding.Default.GetBytes(certificate.Data);
                    break;
                case CertificateFormat.Pkcs12:
                    // A CA's key signs everything beneath it, so it never leaves Notary. The stored flag and the
                    // certificate's own BasicConstraints are both checked so neither can be out of step
                    if (certificate.IsCaCertificate || cert.GetBasicConstraints() >= 0)
                    {
                        throw new InvalidOperationException(
                            $"The private key of certificate authority '{certificate.Slug}' cannot be exported. Download the certificate or its chain instead.");
                    }

                    certificateBinary = await ExportPkcs12Async(certificate, privateKeyPassword);
                    break;
                case CertificateFormat.Pkcs7:
                    certificateBinary = await ExportPkcs7Async(certificate);
                    break;
                case CertificateFormat.Pkcs7Pem:
                    certificateBinary = await ExportPkcs7PemAsync(certificate);
                    break;
                default:
                    throw new ArgumentException(nameof(format));
            }
            return certificateBinary;
        }

        // The certificate and its issuers up to the root, parsed, certificate first
        private async Task<List<X509Certificate>> GetChainAsync(Certificate certificate)
        {
            var chain = await CertificateChainResolver.ResolveAsync(certificate, GetAsync);
            return [.. chain.Select(c => GetX509FromPem(c.Data) ?? throw new InvalidOperationException($"Certificate '{c.Slug}' could not be read."))];
        }

        private async Task<byte[]> ExportPkcs12Async(Certificate certificate, string password)
        {
            if (string.IsNullOrEmpty(password))
                throw new ArgumentException("A password is required to export a PKCS #12.", nameof(password));

            if (!certificate.HasStoredKey)
            {
                throw new InvalidOperationException(
                    $"The private key of certificate '{certificate.Slug}' is held outside Notary, so it cannot be exported. Download the certificate or its chain instead.");
            }

            var keyPair = await KeyService.GetKeyPairAsync(certificate.KeySlug)
                ?? throw new InvalidOperationException($"The private key of certificate '{certificate.Slug}' was not found.");
            var chain = await GetChainAsync(certificate);

            return Pkcs12ExportBuilder.Build(keyPair.Private, chain, certificate.Subject.ToString(), password);
        }

        // A certificates-only PKCS #7 (RFC 2315 / RFC 5652 SignedData with no content and no signers)
        private async Task<byte[]> ExportPkcs7Async(Certificate certificate)
        {
            var chain = await GetChainAsync(certificate);

            var generator = new CmsSignedDataGenerator();
            generator.AddCertificates(CollectionUtilities.CreateStore(chain));

            return generator.Generate(new CmsProcessableByteArray([]), false).GetEncoded("DER");
        }

        // The same certificates-only PKCS #7 as ExportPkcs7Async, armored as PEM (RFC 7468) so that
        // "openssl pkcs7 -in file" reads it without "-inform DER"
        private async Task<byte[]> ExportPkcs7PemAsync(Certificate certificate)
        {
            var der = await ExportPkcs7Async(certificate);

            return Encoding.ASCII.GetBytes(System.Security.Cryptography.PemEncoding.WriteString("PKCS7", der) + "\n");
        }

        [NotaryAuthorize(NotaryOperation.CertificateList)]
        public async Task<List<Certificate>> GetCertificatesByCaAsync(string slug)
        {
            var repository = (ICertificateRepository)Repository;

            return await repository.GetCertificatesByCaAsync(slug);
        }

        [NotaryAuthorize(NotaryOperation.CertificateList)]
        public async Task<List<Certificate>> GetSelfSignedCertificatesAsync()
        {
            var repository = (ICertificateRepository)Repository;

            return await repository.GetSelfSignedAsync();
        }

        /// <summary>
        /// Add the Authority Key Identifier. According to http://www.alvestrand.no/objectid/2.5.29.35.html, this
        /// identifies the public key to be used to verify the signature on this certificate.
        /// In a certificate chain, this corresponds to the "Subject Key Identifier" on the *issuer* certificate.
        /// The Bouncy Castle documentation, at http://www.bouncycastle.org/wiki/display/JA1/X.509+Public+Key+Certificate+and+Certification+Request+Generation,
        /// shows how to create this from the issuing certificate. Since we're creating a self-signed certificate, we have to do this slightly differently.
        /// </summary>
        /// <param name="certificateGenerator">The object used to generate certificate</param>
        /// <param name="issuerKeyPair">The issuer's key pair</param>
        private void AddAuthorityKeyIdentifier(X509V3CertificateGenerator certificateGenerator,
                                                      AsymmetricCipherKeyPair issuerKeyPair)
        {
            // RFC 5280 4.2.1.1: only the key identifier is needed. Naming the issuer certificate (issuer DN + serial)
            // must reference the issuer's *own* issuer, and a mismatch makes validators such as OpenSSL
            // fail to find the issuing CA, which in turn prevents any revocation check.
            var authorityKeyIdentifierExtension =
                new AuthorityKeyIdentifier(SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(issuerKeyPair.Public));
            certificateGenerator.AddExtension(
                X509Extensions.AuthorityKeyIdentifier.Id, false, authorityKeyIdentifierExtension);
        }

        /// <summary>
        /// Add the certificate key usage extension, e.g. Key Encipherment
        /// </summary>
        /// <param name="certificateGenerator"></param>
        /// <param name="usages"></param>
        private void AddCertificateKeyUsage(X509V3CertificateGenerator certificateGenerator, int keyUsageFlags)
        {
            certificateGenerator.AddExtension(X509Extensions.KeyUsage.Id, true, new KeyUsage(keyUsageFlags));
        }

        /// <summary>
        /// Build the CRL distribution point URL for certificates issued by the given CA
        /// </summary>
        /// <param name="issuerSlug">The slug of the issuing CA certificate</param>
        /// <returns>The absolute URL or null if no valid CRL endpoint is configured</returns>
        private string BuildCrlEndpoint(string issuerSlug)
        {
            var baseUrl = CrlBaseUrlProvider.GetCrlBaseUrl()?.TrimEnd('/');
            if (string.IsNullOrWhiteSpace(baseUrl)
                || !Uri.TryCreate(baseUrl, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                Logger.Warn("No valid absolute http(s) CRL base URL could be determined; issued certificates will have no CRL distribution point.");
                return null;
            }

            return $"{baseUrl}/{Uri.EscapeDataString(issuerSlug)}";
        }

        private void AddCrlEndpoint(X509V3CertificateGenerator certificateGenerator, string crlEndpoint)
        {
            var asn1Names = new Asn1EncodableVector();
            var gn = new GeneralName(GeneralName.UniformResourceIdentifier, new DerIA5String(crlEndpoint));
            asn1Names.Add(gn);

            var gns = GeneralNames.GetInstance(new DerSequence(asn1Names));
            var dpn = new DistributionPointName(DistributionPointName.FullName, gns);
            var dp = new DistributionPoint(dpn, null, null);

            var crlDistPoint = CrlDistPoint.GetInstance(new DerSequence(dp));

            certificateGenerator.AddExtension(X509Extensions.CrlDistributionPoints, false, crlDistPoint);
        }

        /// <summary>
        /// Add the "Extended Key Usage" extension, specifying (for example) "server authentication".
        /// </summary>
        /// <param name="certificateGenerator"></param>
        /// <param name="usages"></param>
        private void AddExtendedKeyUsage(X509V3CertificateGenerator certificateGenerator, IEnumerable<DerObjectIdentifier> usages)
        {
            certificateGenerator.AddExtension(
                X509Extensions.ExtendedKeyUsage.Id, false, new ExtendedKeyUsage(usages));
        }

        /// <summary>
        /// Add the "Basic Constraints" extension.
        /// </summary>
        /// <param name="certificateGenerator"></param>
        /// <param name="isCertificateAuthority"></param>
        /// <param name="pathLengthConstraint">The maximum number of CAs that may follow this one in a chain; null for no limit</param>
        private void AddBasicConstraints(X509V3CertificateGenerator certificateGenerator,
                                                bool isCertificateAuthority,
                                                int? pathLengthConstraint)
        {
            var constraints = isCertificateAuthority && pathLengthConstraint.HasValue
                ? new BasicConstraints(pathLengthConstraint.Value)
                : new BasicConstraints(isCertificateAuthority);

            certificateGenerator.AddExtension(
                X509Extensions.BasicConstraints.Id, true, constraints);
        }

        /// <summary>
        /// Add the Subject Key Identifier.
        /// </summary>
        /// <param name="certificateGenerator"></param>
        /// <param name="subjectPublicKey"></param>
        private void AddSubjectKeyIdentifier(X509V3CertificateGenerator certificateGenerator,
                                                    AsymmetricKeyParameter subjectPublicKey)
        {
            var subjectKeyIdentifierExtension =
                new SubjectKeyIdentifier(
                    SubjectPublicKeyInfoFactory.CreateSubjectPublicKeyInfo(subjectPublicKey));
            certificateGenerator.AddExtension(
                X509Extensions.SubjectKeyIdentifier.Id, false, subjectKeyIdentifierExtension);
        }

        /// <summary>
        /// Add the "Subject Alternative Names" extension. Note that you have to repeat
        /// the value from the "Subject Name" property.
        /// </summary>
        /// <param name="certificateGenerator"></param>
        /// <param name="subjectAlternativeNames"></param>
        private void AddSubjectAlternativeNames(X509V3CertificateGenerator certificateGenerator,
                                                       IEnumerable<SubjectAlternativeName> subjectAlternativeNames)
        {
            var sanExtension = new DerSequence(subjectAlternativeNames.Select(n =>
            {
                int generalName = -1;
                switch (n.Kind)
                {
                    case SanKind.Dns:
                        generalName = GeneralName.DnsName;
                        break;
                    case SanKind.Email:
                        generalName = GeneralName.Rfc822Name;
                        break;
                    case SanKind.IpAddress:
                        generalName = GeneralName.IPAddress;
                        break;
                    case SanKind.UserPrincipal:
                        return CreateUserPrincipalName(n.Name);
                    case SanKind.Uri:
                        generalName = GeneralName.UniformResourceIdentifier;
                        break;
                    default:
                        break;
                }

                return new GeneralName(generalName, n.Name);
            }).ToArray<Asn1Encodable>());

            certificateGenerator.AddExtension(X509Extensions.SubjectAlternativeName, false, sanExtension);
        }

        // X.509 has no name type for a UPN, so it travels as an otherName: the UPN OID and an explicitly tagged UTF8String
        private static GeneralName CreateUserPrincipalName(string upn)
        {
            var otherName = new DerSequence(
                new DerObjectIdentifier(UserPrincipalName.Oid),
                new DerTaggedObject(true, 0, new DerUtf8String(upn)));

            return new GeneralName(GeneralName.OtherName, otherName);
        }

        /// <summary>
        /// Build the certificate name from its attributes. This avoids writing the name as text and parsing it back,
        /// which can alter values that contain punctuation.
        /// </summary>
        private static X509Name ToX509Name(DistinguishedName name)
        {
            var attributes = name.GetAttributes();

            return new X509Name(
                attributes.Select(a => new DerObjectIdentifier(a.Oid)).ToList(),
                attributes.Select(a => EscapeForX509Name(a.Value)).ToList());
        }

        // X509Name reads a leading # as hexadecimal and drops a leading backslash, so either needs a backslash before it
        private static string EscapeForX509Name(string value) => value[0] is '#' or '\\' ? "\\" + value : value;

        private X509Certificate GenerateCertificate(List<SubjectAlternativeName> sanList,
            X509Name subject, AsymmetricKeyParameter subjectPublicKey, BigInteger subjectSn, X509Name issuer, DateTime notAfter,
            AsymmetricCipherKeyPair issuerKeyPair, bool isCA, int? pathLengthConstraint, string crlEndpoint,
            int certificateKeyUsageFlags, IEnumerable<DerObjectIdentifier> usages)
        {
            var certGen = new X509V3CertificateGenerator();
            var notBefore = DateTime.UtcNow;
            // The issuer's key signs, so its type and strength choose the algorithm, not the subject's key
            var signatureFactory = new Asn1SignatureFactory(
                SignatureAlgorithms.ForIssuerKey(issuerKeyPair.Private), issuerKeyPair.Private);

            certGen.SetPublicKey(subjectPublicKey);
            certGen.SetSerialNumber(subjectSn);
            certGen.SetSubjectDN(subject);
            certGen.SetIssuerDN(issuer);
            certGen.SetNotBefore(notBefore);
            certGen.SetNotAfter(notAfter);

            AddAuthorityKeyIdentifier(certGen, issuerKeyPair);
            AddSubjectKeyIdentifier(certGen, subjectPublicKey);
            AddBasicConstraints(certGen, isCA, pathLengthConstraint);

            // RFC 5280 requires at least one bit when the extension is present; an empty one is rejected by OpenSSL 3.x
            if (certificateKeyUsageFlags != 0)
                AddCertificateKeyUsage(certGen, certificateKeyUsageFlags);

            if (!string.IsNullOrEmpty(crlEndpoint))
                AddCrlEndpoint(certGen, crlEndpoint);

            if (usages != null && usages.Any())
                AddExtendedKeyUsage(certGen, usages);

            if (sanList != null && sanList.Any())
                AddSubjectAlternativeNames(certGen, sanList);

            var bouncyCert = certGen.Generate(signatureFactory);

            return bouncyCert;
        }

        private async Task<AsymmetricCipherKeyPair> GenerateKeyPair(AsymmetricKey newKey)
        {
            await KeyService.SaveAsync(newKey, newKey.UpdatedBySlug);

            var keyPair = await KeyService.GetKeyPairAsync(newKey.Slug);
            if (keyPair == null)
                throw new ArgumentNullException(nameof(keyPair));
            return keyPair;
        }

        /// <summary>
        /// Get the certificate thumbprint/fingerprint
        /// </summary>
        /// <param name="certificate">The certificate for finding thumbprint</param>
        /// <returns>The SHA256 thumbprint of the certificate</returns>
        private string GetThumbprint(X509Certificate certificate)
        {
            byte[] certData = certificate.GetEncoded();

            var digest = new Sha256Digest();
            digest.BlockUpdate(certData, 0, certData.Length);
            byte[] digestedCert = new byte[digest.GetDigestSize()];
            digest.DoFinal(digestedCert, 0);
            byte[] hexBytes = Hex.Encode(digestedCert);

            return Encoding.ASCII.GetString(hexBytes);
        }

        protected NotaryConfiguration Configuration { get; }

        protected IAsymmetricKeyService KeyService { get; }

        protected ICertificateAuthorityRepository CertificateAuthorityRepository { get; }

        protected IRevocationRepository RevocationRepository { get; }

        protected ICrlBaseUrlProvider CrlBaseUrlProvider { get; }

        protected IYubiKeyAttestationVerifier AttestationVerifier { get; }
    }
}
