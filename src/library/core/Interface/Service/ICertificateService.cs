using Notary.Contract;
using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Notary.Interface.Service
{
    /// <summary>
    /// Defines means to store and configure certificates
    /// </summary>
    public interface ICertificateService : IEntityService<Certificate>
    {
        /// <summary>
        /// Creates new certificate
        /// </summary>
        /// <param name="request">The certificate request</param>
        /// <returns>The issued certificate, or a failed result if the issuing CA is not in force or does not allow it</returns>
        Task<Result<Certificate>> IssueCertificateAsync(CertificateRequest request);

        /// <summary>
        /// Check that a CA certificate, and every CA certificate above it, is in force and so may issue. Issuing makes
        /// the same check; this lets a page say so before a form is filled in.
        /// </summary>
        /// <param name="certificateSlug">The slug of the CA's certificate</param>
        /// <returns>Success, or a failed result saying which CA is not in force and why</returns>
        Task<Result> CheckIssuerAsync(string certificateSlug);

        /// <summary>
        /// Read a certificate signing request (CSR) and verify its signature, without issuing anything
        /// </summary>
        /// <param name="csr">The CSR, PEM or DER</param>
        /// <returns>What the CSR asks for, or an Invalid result saying why it was refused</returns>
        Result<CsrDetails> ReadCsr(byte[] csr);

        /// <summary>
        /// Check that the key in a CSR was generated on a genuine YubiKey, without issuing anything
        /// </summary>
        /// <param name="csr">The CSR, PEM or DER</param>
        /// <param name="attestation">The YubiKey's certificates</param>
        /// <returns>The details of the YubiKey, or a failed result saying why the attestation was refused</returns>
        Result<YubiKeyAttestation> CheckAttestation(byte[] csr, YubiKeyAttestationFiles attestation);

        /// <summary>
        /// Issue an end-entity certificate for the public key in a certificate signing request (CSR). Notary never has
        /// the private key.
        /// </summary>
        /// <param name="request">The CSR and what to certify</param>
        /// <param name="cancellationToken">Cancels before the certificate is saved</param>
        /// <returns>The issued certificate, or a failed result saying why it was refused</returns>
        Task<Result<Certificate>> IssueFromCsrAsync(CsrIssueRequest request, CancellationToken cancellationToken = default);

        /// <summary>
        /// Request a certificate from the CA in various formats
        /// </summary>
        /// <param name="thumbprint">The thumbprint</param>
        /// <param name="format">The format to download</param>
        /// <returns>The certificate binary data</returns>
        Task<byte[]> RequestCertificateAsync(string slug, CertificateFormat format, string privateKeyPassword);

        /// <summary>
        /// Get all certificates belonging to the CA
        /// </summary>
        /// <param name="slug">The slug of the CA's certificate (the certificate's issuing slug)</param>
        /// <returns>List of certificates in the Certificate Authority</returns>
        Task<List<Certificate>> GetCertificatesByCaAsync(string slug);

        /// <summary>
        /// Get the self-signed, non-CA certificates
        /// </summary>
        /// <returns>List of certificates that have no issuing certificate</returns>
        Task<List<Certificate>> GetSelfSignedCertificatesAsync();
    }
}
