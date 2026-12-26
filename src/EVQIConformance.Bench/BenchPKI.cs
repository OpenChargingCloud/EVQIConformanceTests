/*
 * Copyright (c) 2026 GraphDefined GmbH <achim.friedland@graphdefined.com>
 * This file is part of the EVQI conformance tests
 * <https://github.com/OpenChargingCloud/EVQIConformanceTests>
 *
 * Licensed under the Affero GPL license, Version 3.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *     http://www.gnu.org/licenses/agpl.html
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

#region Usings

using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

#endregion

namespace cloud.charging.open.EVQI.Conformance.Bench
{

    /// <summary>
    /// The certificates of one run: a CA the product is told to trust, one it is not, and what a
    /// server can be shown with. All of it is made anew for every run and kept in memory.
    /// </summary>
    public sealed class BenchPKI : IDisposable
    {

        private readonly List<IDisposable>  disposables  = [];

        /// <summary>The CA the product is told to trust.</summary>
        public X509Certificate2  CA         { get; }

        /// <summary>A CA nobody told the product about.</summary>
        public X509Certificate2  ForeignCA  { get; }

        public BenchPKI()
        {
            // A name of its own per run: Windows caches chain building by the name of the issuer.
            CA         = NewCA($"EVQI test bench {Guid.NewGuid()}");
            ForeignCA  = NewCA($"EVQI foreign CA {Guid.NewGuid()}");
        }

        private X509Certificate2 NewCA(String Name)
        {

            var key      = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var request  = new CertificateRequest($"CN={Name}", key, HashAlgorithmName.SHA256);

            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(true, false, 0, true));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.KeyCertSign | X509KeyUsageFlags.CrlSign, true));
            request.CertificateExtensions.Add(new X509SubjectKeyIdentifierExtension(request.PublicKey, false));

            var ca       = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(365));

            disposables.Add(key);
            disposables.Add(ca);

            return ca;

        }

        /// <summary>
        /// A certificate for a TLS server.
        /// </summary>
        /// <param name="Issuer">Who signs it.</param>
        /// <param name="Address">The address it is for.</param>
        public X509Certificate2 ServerCertificate(X509Certificate2 Issuer, IPAddress Address)
        {

            using var key      = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            var       request  = new CertificateRequest($"CN={Address}", key, HashAlgorithmName.SHA256);
            var       names    = new SubjectAlternativeNameBuilder();

            names.AddIpAddress(Address);

            request.CertificateExtensions.Add(names.Build());
            request.CertificateExtensions.Add(new X509BasicConstraintsExtension(false, false, 0, true));
            request.CertificateExtensions.Add(new X509KeyUsageExtension(X509KeyUsageFlags.DigitalSignature, true));
            request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension([ new Oid("1.3.6.1.5.5.7.3.1") ], false));
            request.CertificateExtensions.Add(X509AuthorityKeyIdentifierExtension.CreateFromCertificate(Issuer, true, false));

            using var issued   = request.Create(Issuer, DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(30), RandomNumberGenerator.GetBytes(16));
            using var withKey  = issued.CopyWithPrivateKey(key);

            // By way of a PKCS#12: SChannel serves no key that was only ever in memory.
            var certificate    = X509CertificateLoader.LoadPkcs12(withKey.Export(X509ContentType.Pkcs12), null);

            disposables.Add(certificate);

            return certificate;

        }

        /// <summary>
        /// A certificate this CA signs for a request, e.g. of a CSMS under test, as PEM.
        /// </summary>
        public String Sign(String CSR)
        {

            using var certificate = CertificateRequest.LoadSigningRequestPem(CSR, HashAlgorithmName.SHA256, CertificateRequestLoadOptions.UnsafeLoadCertificateExtensions).
                                        Create(CA.SubjectName,
                                               X509SignatureGenerator.CreateForECDsa(CA.GetECDsaPrivateKey()!),
                                               DateTimeOffset.UtcNow.AddDays(-1),
                                               DateTimeOffset.UtcNow.AddDays(30),
                                               RandomNumberGenerator.GetBytes(16));

            return certificate.ExportCertificatePem();

        }

        /// <summary>
        /// Take these CAs out of the intermediate stores again, where Windows' TLS may have put them
        /// while a product served a chain with them.
        /// </summary>
        private void TakeOutOfTheStores()
        {

            if (!OperatingSystem.IsWindows())
                return;

            foreach (var location in new[] { StoreLocation.LocalMachine, StoreLocation.CurrentUser })
            {
                try
                {

                    using var store = new X509Store(StoreName.CertificateAuthority, location);

                    store.Open(OpenFlags.ReadWrite | OpenFlags.OpenExistingOnly);

                    foreach (var ca in new[] { CA, ForeignCA })
                        store.RemoveRange(store.Certificates.Find(X509FindType.FindByThumbprint, ca.Thumbprint, false));

                }
                catch (CryptographicException)
                { }
            }

        }

        public void Dispose()
        {

            TakeOutOfTheStores();

            foreach (var disposable in disposables)
                disposable.Dispose();

        }

    }

}
