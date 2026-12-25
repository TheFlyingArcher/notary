using System.ComponentModel.DataAnnotations;
using System.Runtime.Serialization;
using Notary.Contract;
using Notary.Profiles;
using Notary.Security;
using Notary.Validity;

namespace Notary.Web.ViewModels
{
    public class CreateCertificateViewModel
    {
        private bool _usagesApplied;

        public CreateCertificateViewModel()
        {
            Name = string.Empty;
            AdditionalSubjectExpanded = false;
            Curve = EllipticCurve.P256;
            KeyAlgorithm = Algorithm.RSA;
            KeySize = 2048;
            SelectedCertificateKeyUsage = new List<int>();
            SelectedExKeyUsages = new HashSet<string>();
            Subject = new DistinguishedName();
            SubjectAlternativeNames = new List<SubjectAlternativeName>();

            CertificateKeyUsages = new Dictionary<int, string>
            {
                {1,"Encipher Only"},
                {2,"CRL Sign"},
                {4,"Certificate Key Sign"},
                {8,"Key Agreement"},
                {16,"Data Encipherment"},
                {32,"Key Encipherment"},
                {64,"Non Repudiation"},
                {128,"Digital Signature"},
                {32768,"Decipher Only"}
            };

            ExtendedKeyUsages = new Dictionary<string, string>
            {
                {"1.3.6.1.5.5.7.3.1","Server Authentication" },
                {"1.3.6.1.5.5.7.3.2","Client Authentication" },
                {"1.3.6.1.5.5.7.3.3","Code Signing" },
                {"1.3.6.1.5.5.7.3.4","E-mail Protection" },
                {"1.3.6.1.5.5.7.3.5","IPSEC End System" },
                {"1.3.6.1.5.5.7.3.6","IPSEC Tunnel" },
                {"1.3.6.1.5.5.7.3.7","IPSEC User" },
                {"1.3.6.1.5.5.7.3.8","Time Stamping" },
                {"1.3.6.1.5.5.7.3.9","OCSP Signing" },
                {"1.3.6.1.4.1.311.20.2.2","SMART Card Login"},
                {"1.3.6.1.1.1.1.22","MAC Address"}
            };



            ResetUsages();


        }

        /// <summary>
        /// Return the usages to the defaults offered for a self-signed certificate: a typical TLS/SSL certificate
        /// with no key usage chosen yet
        /// </summary>
        public void ResetUsages()
        {
            SelectedExKeyUsages = new List<string>()
            {
                "1.3.6.1.5.5.7.3.1",
                "1.3.6.1.5.5.7.3.2"
            };
            SelectedCertificateKeyUsage = new List<int>();
        }

        /// <summary>
        /// The profile of the issuing CA
        /// </summary>
        public CaProfile? IssuerProfile => SelectedCa == null ? null : CaProfileCatalog.Resolve(SelectedCa);

        /// <summary>
        /// The issuing CA's key, which the certificate's key must be at least as strong as
        /// </summary>
        public KeySpec? IssuerKey => SelectedCa == null
            ? null
            : new KeySpec(SelectedCa.KeyAlgorithm, SelectedCa.KeyCurve, SelectedCa.KeyLength);

        /// <summary>
        /// The issuing CA's name and purpose
        /// </summary>
        public string IssuerLabel => SelectedCa == null
            ? string.Empty
            : $"{SelectedCa.Name} ({(SelectedCa.Purpose.HasValue ? CaProfileCatalog.Get(SelectedCa.Purpose).DisplayName : "Legacy")})";

        /// <summary>
        /// Whether the issuing CA's purpose fixes the usages of what it issues, so they are applied instead of chosen
        /// </summary>
        public bool UsagesLocked => IssuerProfile?.LocksLeafUsages == true;

        /// <summary>
        /// Get or set whether to offer signing certificates and CRLs, which is refused when issuing from a CSR
        /// </summary>
        public bool OffersCaKeyUsages { get; set; } = true;

        /// <summary>
        /// The key usages the certificate's key can carry; an EC key cannot encipher (RFC 5480)
        /// </summary>
        public IEnumerable<KeyValuePair<int, string>> AvailableKeyUsages => CertificateKeyUsages.Where(u =>
            (OffersCaKeyUsages || (CertificateKeyUsage)u.Key is not (CertificateKeyUsage.KeyCertSign or CertificateKeyUsage.CrlSign))
            && CaProfileCatalog.CheckKeyUsagesForAlgorithm(KeyAlgorithm, [(CertificateKeyUsage)u.Key]).IsSuccess);

        /// <summary>
        /// Apply the issuing CA's usages, or put the editable defaults back when leaving a locked CA
        /// </summary>
        public void RefreshUsages()
        {
            var profile = IssuerProfile;

            if (profile is { LocksLeafUsages: true })
            {
                SelectedExKeyUsages = [.. profile.LeafExtendedKeyUsages];
                SelectedCertificateKeyUsage = [.. profile.GetLeafKeyUsages(KeyAlgorithm).Select(u => (int)u)];
                _usagesApplied = true;
            }
            else if (_usagesApplied)
            {
                ResetUsages();
                _usagesApplied = false;
            }
        }

        /// <summary>
        /// Drop chosen key usages the key cannot carry
        /// </summary>
        public void DropUnavailableKeyUsages()
        {
            SelectedCertificateKeyUsage = [.. SelectedCertificateKeyUsage.Where(u => AvailableKeyUsages.Any(a => a.Key == u))];
        }

        /// <summary>
        /// The validity periods offered. A self-signed certificate has no issuer to cap it; an issuing CA caps the
        /// certificate at the CA's expiry
        /// </summary>
        public IReadOnlyList<ValidityOption> ValidityOptions =>
            ValidityPolicy.Evaluate(CertificateRole.Leaf, DateTime.UtcNow, SelectedCa?.NotAfter);

        /// <summary>
        /// Keep the chosen period if it is still allowed, otherwise fall back to the recommended or longest allowed one
        /// </summary>
        public void RefreshValidity()
        {
            var allowed = ValidityOptions.Where(o => o.IsAllowed).ToList();

            if (SelectedPeriod != null && allowed.Any(o => o.Period == SelectedPeriod))
                return;

            SelectedPeriod = (allowed.FirstOrDefault(o => o.IsRecommended) ?? allowed.LastOrDefault())?.Period;
        }

        public void Reset()
        {
            SelectedCa = null;
            Subject.Country = null;
            Subject.Locale = null;
            Subject.Organization = null;
            Subject.OrganizationalUnit = null;
            Subject.StateProvince = null;

            KeyAlgorithm = Algorithm.RSA;
            KeySize = 2048;
            Curve = EllipticCurve.P256;
        }

        public bool AdditionalSubjectExpanded { get; set; }

        public Dictionary<int, string> CertificateKeyUsages { get; }

        public EllipticCurve Curve { get; set; }

        /// <summary>
        /// Get or set the selected validity period.
        /// </summary>
        [Required]
        public ValidityPeriod? SelectedPeriod { get; set; }

        public Dictionary<string, string> ExtendedKeyUsages { get; }

        [Required]
        public Algorithm KeyAlgorithm { get; set; }

        public bool KeyAlgorithmExpanded { get; set; }

        [Range(2048, 8192, ErrorMessage = "Must have a key size between 2048 and 8192 bits")]
        public int KeySize { get; set; }

        public bool KeyUsageExpanded { get; set; }

        public IReadOnlyCollection<int> SelectedCertificateKeyUsage { get; set; } = new List<int>();

        public IReadOnlyCollection<string> SelectedExKeyUsages { get; set; } = new List<string>();

        /// <summary>
        /// Get or set the display name of the certificate
        /// </summary>
        [Required, RegularExpression("[a-zA-Z0-9\\s]+", ErrorMessage = "Only alphanumerics plus spaces allowed")]
        public string Name { get; set; }

        public CertificateAuthority? SelectedCa
        {
            get; set;
        }

        public DistinguishedName Subject { get; }

        /// <summary>
        /// Get a list of SAN for the certificate
        /// </summary>
        public List<SubjectAlternativeName> SubjectAlternativeNames
        {
            get;
        }
    }
}
