using MudBlazor;
using Notary.Contract;

namespace Notary.Web.ViewModels
{
    public class CertificateViewModel
    {
        public CertificateViewModel()
        {
            CaKind = string.Empty;
            Issuer = new DistinguishedName();
            Issuers = new List<TreeItemData<CertificateIssuerTreeItem>>();
            KeyUsages = new List<string>();
            Name = string.Empty;
            RevocationReason = string.Empty;
            SerialNumber = string.Empty;
            SignatureAlgorithm = string.Empty;
            Subject = new DistinguishedName();
            SubjectAlternativeNames = new List<SubjectAlternativeName>();
            Thumbprint = string.Empty;
        }

        /// <summary>
        /// Get or set the verified proof that the private key is on a YubiKey; null when there is none
        /// </summary>
        public CertificateAttestation? Attestation { get; set; }

        /// <summary>
        /// Get or set the kind of CA, such as Root or TLS/SSL (CAs only)
        /// </summary>
        public string CaKind { get; set; }

        /// <summary>
        /// Get or set the CRL number of the CRL currently published for this CA
        /// </summary>
        public long? CrlNumber { get; set; }

        /// <summary>
        /// Get or set the date the published CRL must be replaced by (CAs only)
        /// </summary>
        public DateTime? CrlNextUpdate { get; set; }

        /// <summary>
        /// Get or set why no CRL could be shown for this CA, if that is the case
        /// </summary>
        public string CrlUnavailableReason { get; set; }

        /// <summary>
        /// Get or set the URL the CRL for certificates issued by this CA is published at
        /// </summary>
        public string CrlUrl { get; set; }

        public EllipticCurve? EllipticCurve { get; set; }

        public bool Expired { get; set; }

        /// <summary>
        /// Get the certificates issued by this CA (CAs only)
        /// </summary>
        public List<IssuedCertificateRow> IssuedCertificates { get; } = new();

        /// <summary>
        /// Get or set whether this certificate is a certificate authority
        /// </summary>
        public bool IsCaCertificate { get; set; }

        /// <summary>
        /// Get or set whether this certificate authority is a root (CAs only)
        /// </summary>
        public bool IsRootCa { get; set; }

        /// <summary>
        /// Get or set whether the certificate is only temporarily revoked and can be reinstated
        /// </summary>
        public bool IsOnHold { get; set; }

        public bool Expiring { get; set; }

        public DistinguishedName Issuer
        {
            get; set;
        }

        public List<TreeItemData<CertificateIssuerTreeItem>> Issuers { get; }

        /// <summary>
        /// Get or set whether Notary is meant to hold the private key; false when it is held elsewhere, e.g. on a smart
        /// card. True until the certificate is loaded, so the page does not briefly say otherwise
        /// </summary>
        public bool HasStoredKey { get; set; } = true;

        /// <summary>
        /// Get or set whether the private key should be in Notary's storage but was not found
        /// </summary>
        public bool IsStoredKeyMissing { get; set; }

        /// <summary>
        /// Get or set the key algorithm, or null if it could not be read
        /// </summary>
        public Algorithm? KeyAlgorithm { get; set; }

        public List<string> KeyUsages
        {
            get; set;
        }

        public string Name { get; set; }

        public DateTime NotAfter
        {
            get; set;
        }

        public DateTime NotBefore
        {
            get; set;
        }

        /// <summary>
        /// Get or set the date the certificate was issued
        /// </summary>
        public DateTime? RevocationDate
        {
            get; set;
        }

        public string RevocationReason { get; set; }

        public int? RsaKeyLength { get; set; }

        public string SerialNumber
        {
            get; set;
        }

        public string SignatureAlgorithm { get; set; }

        public DistinguishedName Subject { get; set; }

        public List<SubjectAlternativeName> SubjectAlternativeNames
        {
            get; set;
        }

        public string Thumbprint
        {
            get; set;
        }
    }
}
