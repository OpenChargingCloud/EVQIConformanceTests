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

using Newtonsoft.Json.Linq;

using NUnit.Framework;

using org.GraphDefined.Vanaheimr.Illias;
using org.GraphDefined.Vanaheimr.Hermod;
using org.GraphDefined.Vanaheimr.Hermod.DNS;
using org.GraphDefined.Vanaheimr.Hermod.SSH;

using cloud.charging.open.protocols.WWCP.Node;
using cloud.charging.open.protocols.WWCP.Node.Certificates;
using cloud.charging.open.protocols.WWCP.Node.Configuration;
using cloud.charging.open.protocols.WWCP.Node.Logging;
using cloud.charging.open.protocols.WWCP.Node.TestKit;
using cloud.charging.open.protocols.OCPP.Node;

using cloud.charging.open.EVQI.Conformance.Bench;

using HTTPURL = org.GraphDefined.Vanaheimr.Hermod.HTTP.URL;

#endregion

namespace cloud.charging.open.EVQI.Conformance.Transport.Tests
{

    /// <summary>
    /// What all adapters need: a directory of its own per product, and no time servers and no name
    /// servers, so that nothing leaves this machine.
    /// </summary>
    internal static class Products
    {

        /// <summary>The two parties of OCPI. One of them is the product, and the other the bench.</summary>
        public static readonly OCPIParty CPO   = new ("DE", "GEF", true);
        public static readonly OCPIParty EMSP  = new ("DE", "GDF", false);

        public static JProperty OCPIOf(OCPIParty Party)
            => new ("ocpi", new JObject(
                   new JProperty("countryCode",  Party.CountryCode),
                   new JProperty("partyId",      Party.PartyId),
                   new JProperty("name",         "A product under test"),
                   new JProperty("versions",     new JArray(OCPI.Version))
               ));

        /// <summary>
        /// The bench as a partner without HTTP: known by name, and with no token and no URL.
        /// </summary>
        public static JObject PartnerByName(OCPIParty Party)
            => new (
                   new JProperty("version",      OCPI.Version),
                   new JProperty("countryCode",  Party.CountryCode),
                   new JProperty("partyId",      Party.PartyId),
                   new JProperty("role",         Party.IsCPO ? "CPO" : "EMSP"),
                   new JProperty("name",         "The test bench")
               );

        public static String TemporaryDirectory(String Purpose)
        {

            var directory = Path.Combine(Path.GetTempPath(), $"evqi-{Purpose}-{Guid.NewGuid().ToString("N")[..12]}");

            Directory.CreateDirectory(directory);

            return directory;

        }

        public static void Remove(String Directory)
        {
            try
            {
                System.IO.Directory.Delete(Directory, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            { }
        }

        public static JProperty NoTimeServers
            => new ("nts", new JObject(new JProperty("groups", new JObject(new JProperty("legal", new JObject(new JProperty("enabled", false)))))));

        #region The configuration of a product that is dialled

        public const String Password = "a-password-long-enough-for-both";

        /// <summary>
        /// A certificate of the CA of the bench for a product that is dialled. It has to be there before
        /// the product starts: that is when it decides to speak TLS.
        /// </summary>
        public static void CertificateFor(String Directory, BenchPKI PKI, String NodeName, String Listener)
        {

            var store = new CertificateStore(Path.Combine(Directory, CertificatesConfiguration.DefaultDirectory),
                                             new EventLog(),
                                             NodeName:      NodeName,
                                             Listeners:     [ Listener ],
                                             RequestKinds:  [ CertificateKind.TLSServerIdentity ]);

            store.Reload();

            Assert.That(store.TryCreateRequest(CertificateKind.TLSServerIdentity, "CN=127.0.0.1", null, new CertificateRequestAsks(ReachableAs: [ "127.0.0.1" ]),
                                               [ Listener ], null, out var request, out var error, out _),
                        Is.True, error);

            Assert.That(store.TryAnswerRequest(PKI.Sign(request!.CSR) + Environment.NewLine + PKI.CA.ExportCertificatePem(), out _, out _, out _, out error, out _),
                        Is.True, error);

        }

        /// <summary>
        /// Listen at wss:// on the given port, and at ssh:// on one of its own.
        /// </summary>
        public static JProperty[] Listening(IPPort Port, params JProperty[] More)
            => [
                   new JProperty("webSocketServer",  new JObject(
                       new JProperty("enabled",               true),
                       new JProperty("address",               "127.0.0.1"),
                       new JProperty("port",                  Port.ToUInt16()),
                       new JProperty("clientAuthentication",  new JArray("httpAuthOverTLS")),
                       new JProperty("reachableAs",           new JArray("127.0.0.1")),
                       new JProperty("ssh",                   new JObject(new JProperty("enabled", true))),
                       More
                   )),
                   new JProperty("ssh",              new JObject(
                       new JProperty("enabled",  true),
                       new JProperty("port",     TestPorts.Free().ToUInt16())
                   ))
               ];

        #endregion

        #region OCPI: a connection to the bench, or one the bench makes

        /// <summary>
        /// Let a product dial the bench over OCPI, as its operator would tell it. Neither the CSMS nor the
        /// EMSP can be told which party the other end is: they refuse a connection that says so.
        /// </summary>
        /// <param name="Login">The name the product comes under.</param>
        /// <param name="Bench">Who the bench is.</param>
        public static async Task Dial(WWCPNode Node, ABenchServer Server, BenchPKI PKI, String Login, OCPIParty Bench)
        {

            String?  authentication  = null;
            String?  error;

            if (Server is WebSocketBenchServer)
            {

                // It believes the CA of the bench, and nobody else.
                Assert.That(Node.Certificates.Import(System.Text.Encoding.ASCII.GetBytes(PKI.CA.ExportCertificatePem()),
                                                     CertificateKind.TLSRoot, null, "The CA of the test bench", [ Node.ConnectionsCertificateUsage ], out _, out error),
                            Is.True, error);

                Assert.That(Node.Connections.TryAddPasswordAuthentication(User_Id.Parse(Login), Password, I18NString.Create("The test bench"), out authentication, out error),
                            Is.True, error);

            }
            else
                await Node.SshKey.MakeIfNeeded();

            Assert.That(Node.Connections.TryAddConnection(I18NString.Create("The test bench"),
                                                          HTTPURL.Parse(Server is WebSocketBenchServer ? $"wss://127.0.0.1:{Server.Port}/{Login}" : $"ssh://{Login}@127.0.0.1:{Server.Port}"),
                                                          Bench.IsCPO ? "CPO" : "EMSP", true, authentication, null, out _, out error,
                                                          SshHostKey: (Server as SSHBenchServer)?.Fingerprint, Encoding: "json", OCPIVersion: OCPI.Version),
                        Is.True, error);

        }

        /// <summary>
        /// Tell a product of the connection the bench will make.
        /// </summary>
        public static void Expect(WWCPNode Node, String Transport, Uri URL, Int32 SSHPort, OCPIParty Bench)
            => Assert.That(Node.Connections.TryAddConnection(I18NString.Create("The test bench"),
                                                             HTTPURL.Parse(Transport == "wss" ? $"{URL.ToString().TrimEnd('/')}/{NameOf(Bench)}" : $"ssh://{NameOf(Bench)}@127.0.0.1:{SSHPort}"),
                                                             Bench.IsCPO ? "CPO" : "EMSP", true, null, null, out _, out var error,
                                                             Inbound: true, OCPIVersion: OCPI.Version),
                           Is.True, error);

        /// <summary>The login of a party: "DE-GEF".</summary>
        public static String NameOf(OCPIParty Party)
            => $"{Party.CountryCode}-{Party.PartyId}";

        #endregion

        // Addresses of the documentation: a query that escapes by mistake arrives nowhere.
        public static DNSClient NoNameServers()
            => new ([ new DNSServerConfig(IPv4Address.Parse("192.0.2.53"), IPPort.DNS) ]);

    }


    /// <summary>
    /// The charging station of Open Charging Cloud, as a product under test: the class its program
    /// runs, told what an operator would tell it.
    /// </summary>
    internal sealed class StationUnderTest : IAsyncDisposable
    {

        public const String              Login      = "cs001";
        public const String              Name       = "ChargingStation (Open Charging Cloud)";

        private readonly String          directory  = Products.TemporaryDirectory("station");
        private readonly DNSClient       resolver   = Products.NoNameServers();
        private          ChargingStation.ChargingStation  station;

        public StationUnderTest()
        {
            File.WriteAllText(ConfigFile, new JObject(Products.NoTimeServers).ToString());
            station = New();
        }

        private String ConfigFile
            => Path.Combine(directory, "configuration.json");

        private ChargingStation.ChargingStation New()

            => new (
                   DNSClient:       resolver,
                   HTTPPort:        TestPorts.Free(),
                   NoKiosk:         true,
                   AccountsPath:    Path.Combine(directory, "accounts"),
                   ConfigFile:      new WWCPConfigFile(ConfigFile),
                   LogToConsole:    false,
                   BridgeDebugLog:  false
               );

        private async Task Start()
        {

            var attempt = 0;

            station = await TestPorts.StartedOnFreshPorts(() => attempt++ == 0 ? station : New());

            // What a station says after it was switched on. This one waits to be asked for it.
            _ = station.SendBootNotifications();

        }

        /// <summary>
        /// Connect to the bench at wss://, believing its CA and nobody else, with a password.
        /// </summary>
        public async Task ConnectTo(WebSocketBenchServer Bench, BenchPKI PKI)
        {

            Assert.That(station.Certificates.Import(System.Text.Encoding.ASCII.GetBytes(PKI.CA.ExportCertificatePem()),
                                                    CertificateKind.TLSRoot, null, "The CA of the test bench", null, out _, out var error),
                        Is.True, error);

            Assert.That(station.Connections.TryAddPasswordAuthentication(User_Id.Parse(Login), "a-password-long-enough-for-ocpp", I18NString.Create("The test bench"), out var authentication, out error),
                        Is.True, error);

            Assert.That(station.Connections.TryAddConnection(I18NString.Create("The test bench"), HTTPURL.Parse(Bench.URL.ToString()), "CSMS", true, authentication, null, out _, out error),
                        Is.True, error);

            await Start();

        }

        /// <summary>
        /// Connect to the bench at ssh://, believing its host key and no other, with the station's own key.
        /// </summary>
        public async Task ConnectTo(SSHBenchServer Bench)
        {

            await station.SshKey.MakeIfNeeded();

            Assert.That(station.Connections.TryAddConnection(I18NString.Create("The test bench"), HTTPURL.Parse($"ssh://{Login}@127.0.0.1:{Bench.Port}"), "CSMS", true, null, null, out _, out var error,
                                                             SshHostKey: Bench.Fingerprint),
                        Is.True, error);

            await Start();

        }

        /// <summary>
        /// What the station said, for a test that failed.
        /// </summary>
        public String Log
            => String.Join(Environment.NewLine, station.Log.Recent(60).Select(entry => $"    {entry.Timestamp:HH:mm:ss.fff} [{entry.LevelName}] {entry.Message}"));

        public async ValueTask DisposeAsync()
        {
            await station.DisposeAsync();
            resolver.Dispose();
            Products.Remove(directory);
        }

    }


    /// <summary>
    /// The CSMS of Open Charging Cloud, as a product under test: at wss:// with a certificate of the
    /// CA of the bench, and at ssh://, both for one station, or for one EMSP over OCPI. Over OCPI it also
    /// dials.
    /// </summary>
    internal sealed class CSMSUnderTest : IAsyncDisposable
    {

        public const String             Login      = "cs001";
        public const String             Name       = "CSMS (Open Charging Cloud)";

        private readonly String         directory;
        private readonly DNSClient      resolver;
        private readonly CSMS.CSMS      csms;

        /// <summary>The key the station or the EMSP it knows signs in with.</summary>
        public ISshHostKey              ClientKey  { get; } = SshHostKey.GenerateEd25519();

        /// <summary>Where a station connects to over TLS.</summary>
        public Uri                      URL        { get; private set; } = default!;

        /// <summary>The port of its SSH server.</summary>
        public Int32                    SSHPort
            => csms.SSHPort!.Value.ToUInt16();

        /// <summary>The fingerprint of its host key.</summary>
        public String                   HostKey
            => csms.SSHHostKey!.Split(' ')[1];

        private CSMSUnderTest(CSMS.CSMS CSMS, String Directory, DNSClient Resolver)
        {
            csms       = CSMS;
            directory  = Directory;
            resolver   = Resolver;
        }

        #region (static) Start(PKI)

        public static async Task<CSMSUnderTest> Start(BenchPKI PKI)
        {

            var directory = Products.TemporaryDirectory("csms");
            var resolver  = Products.NoNameServers();

            Products.CertificateFor(directory, PKI, "CSMS", OCPPServingNode.StationListener);

            var port      = IPPort.Zero;

            var csms      = await TestPorts.StartedOnFreshPorts(() => {

                                port = TestPorts.Free();

                                var configFile = Path.Combine(directory, "configuration.json");

                                File.WriteAllText(configFile, new JObject(
                                    Products.NoTimeServers,
                                    Products.OCPIOf(Products.CPO),
                                    Products.Listening(port, new JProperty("subprotocols", new JArray("ocpp2.1", "ocpp2.0.1")))
                                ).ToString());

                                return new CSMS.CSMS(
                                           DNSClient:       resolver,
                                           HTTPPort:        TestPorts.Free(),
                                           AccountsPath:    Path.Combine(directory, "accounts"),
                                           ConfigFile:      new WWCPConfigFile(configFile),
                                           LogToConsole:    false,
                                           BridgeDebugLog:  false
                                       );

                            });

            var product   = new CSMSUnderTest(csms, directory, resolver) { URL = new Uri($"wss://127.0.0.1:{port}") };

            return product;

        }

        /// <summary>
        /// The bench comes as a charging station.
        /// </summary>
        public void ExpectAStation()
            => LetIn(Login, ClientKey);

        /// <summary>
        /// Let the bench in under the given name: with the password over TLS, and with its key over SSH.
        /// </summary>
        private void LetIn(String Name, ISshHostKey Key)
        {

            Assert.That(csms.WebSocketLogins.TrySetPasswordAuthentication(User_Id.Parse(Name), Products.Password, null, I18NString.Create("The test bench"), out var error),
                        Is.True, error);

            Assert.That(csms.TryAddStationSSHKey(User_Id.Parse(Name), SshPublicKey.FromHostKey(Key).ToAuthorizedKeyLine(), "The test bench", null, null, "tests", out _, out error, out _),
                        Is.True, error);

        }

        #endregion

        #region ExpectAnEMSP(Transport) / Dial(Bench, PKI)

        /// <summary>
        /// The bench comes as an EMSP.
        /// </summary>
        public async Task ExpectAnEMSP(String Transport)
        {

            Products.Expect(csms, Transport, URL, SSHPort, Products.EMSP);

            LetIn(Products.NameOf(Products.EMSP), ClientKey);

            await IsAPartner();

        }

        /// <summary>
        /// Dial the bench, which is an EMSP.
        /// </summary>
        public async Task Dial(ABenchServer Bench, BenchPKI PKI)
        {
            await IsAPartner();
            await Products.Dial(csms, Bench, PKI, Products.NameOf(Products.CPO), Products.EMSP);
        }

        /// <summary>
        /// The bench is a partner of this CPO, but not the only one, and the CPO has a location to tell of.
        /// </summary>
        private async Task IsAPartner()
        {

            foreach (var party in new[] { Products.EMSP, Products.EMSP with { PartyId = OCPI.SomebodyElse } })
            {
                var partner = await csms.AddRemotePartyAsync(Products.PartnerByName(party));
                Assert.That(partner.Success, Is.True, partner.Message);
            }

            var location = await csms.AddLocationAsync(new JObject(
                                     new JProperty("version",     OCPI.Version),
                                     new JProperty("id",          "LOC1"),
                                     new JProperty("name",        "A location of the product"),
                                     new JProperty("address",     "Biberweg 18"),
                                     new JProperty("city",        "Jena"),
                                     new JProperty("postalCode",  "07749"),
                                     new JProperty("country",     "DEU"),
                                     new JProperty("latitude",    50.927054),
                                     new JProperty("longitude",   11.589237),
                                     new JProperty("timeZone",    "Europe/Berlin")
                                 ));

            Assert.That(location.Success, Is.True, location.Message);

        }

        #endregion

        public String Log
            => String.Join(Environment.NewLine, csms.Log.Recent(60).Select(entry => $"    {entry.Timestamp:HH:mm:ss.fff} [{entry.LevelName}] {entry.Message}"));

        public async ValueTask DisposeAsync()
        {
            await csms.DisposeAsync();
            resolver.Dispose();
            Products.Remove(directory);
        }

    }


    /// <summary>
    /// The EMSP of Open Charging Cloud, as a product under test: at wss:// and at ssh:// for one CPO, and
    /// as one that dials a CPO, over OCPI 2.3.0 as JSON.
    /// </summary>
    internal sealed class EMSPUnderTest : IAsyncDisposable
    {

        public const String         Name       = "EMSP (Open Charging Cloud)";

        private readonly String     directory;
        private readonly DNSClient  resolver;
        private readonly EMSP.EMSP  emsp;

        /// <summary>The key the CPO it knows signs in with.</summary>
        public ISshHostKey          ClientKey  { get; } = SshHostKey.GenerateEd25519();

        /// <summary>Where a CPO connects to over TLS.</summary>
        public Uri                  URL        { get; private set; } = default!;

        /// <summary>The port of its SSH server.</summary>
        public Int32                SSHPort
            => emsp.SSHPort!.Value.ToUInt16();

        /// <summary>The fingerprint of its host key.</summary>
        public String               HostKey
            => emsp.SSHHostKey!.Split(' ')[1];

        private EMSPUnderTest(EMSP.EMSP EMSP, String Directory, DNSClient Resolver)
        {
            emsp       = EMSP;
            directory  = Directory;
            resolver   = Resolver;
        }

        #region (static) Start(PKI)

        public static async Task<EMSPUnderTest> Start(BenchPKI PKI)
        {

            var directory = Products.TemporaryDirectory("emsp");
            var resolver  = Products.NoNameServers();

            Products.CertificateFor(directory, PKI, "EMSP", EMSP.EMSP.WebSocketListener);

            var port      = IPPort.Zero;

            var emsp      = await TestPorts.StartedOnFreshPorts(() => {

                                port = TestPorts.Free();

                                var configFile = Path.Combine(directory, "configuration.json");

                                File.WriteAllText(configFile, new JObject(
                                    Products.NoTimeServers,
                                    Products.OCPIOf(Products.EMSP),
                                    Products.Listening(port)
                                ).ToString());

                                return new EMSP.EMSP(
                                           DNSClient:       resolver,
                                           HTTPPort:        TestPorts.Free(),
                                           AccountsPath:    Path.Combine(directory, "accounts"),
                                           ConfigFile:      new WWCPConfigFile(configFile),
                                           LogToConsole:    false,
                                           BridgeDebugLog:  false
                                       );

                            });

            return new EMSPUnderTest(emsp, directory, resolver) { URL = new Uri($"wss://127.0.0.1:{port}") };

        }

        #endregion

        #region ExpectACPO(Transport) / Dial(Bench, PKI)

        /// <summary>
        /// The bench comes as a CPO.
        /// </summary>
        public async Task ExpectACPO(String Transport)
        {

            var name = User_Id.Parse(Products.NameOf(Products.CPO));

            Products.Expect(emsp, Transport, URL, SSHPort, Products.CPO);

            Assert.That(emsp.OCPIServer.Logins.TrySetPasswordAuthentication(name, Products.Password, null, I18NString.Create("The test bench"), out var error),
                        Is.True, error);

            Assert.That(emsp.OCPIServer.TryAddSSHKey(name, SshPublicKey.FromHostKey(ClientKey).ToAuthorizedKeyLine(), "The test bench", null, null, "tests", out _, out error, out _),
                        Is.True, error);

            await IsAPartner();

        }

        /// <summary>
        /// Dial the bench, which is a CPO.
        /// </summary>
        public async Task Dial(ABenchServer Bench, BenchPKI PKI)
        {
            await IsAPartner();
            await Products.Dial(emsp, Bench, PKI, Products.NameOf(Products.EMSP), Products.CPO);
        }

        /// <summary>
        /// The bench is a partner of this EMSP, but not the only one, and the EMSP has a token to tell of.
        /// </summary>
        private async Task IsAPartner()
        {

            foreach (var party in new[] { Products.CPO, Products.CPO with { PartyId = OCPI.SomebodyElse } })
            {
                var partner = await emsp.AddRemotePartyAsync(Products.PartnerByName(party));
                Assert.That(partner.Success, Is.True, partner.Message);
            }

            var token   = await emsp.AddTokenAsync(new JObject(
                                    new JProperty("version",  OCPI.Version),
                                    new JProperty("uid",      "TOKEN1")
                                ));

            Assert.That(token.  Success, Is.True, token.  Message);

        }

        #endregion

        public String Log
            => String.Join(Environment.NewLine, emsp.Log.Recent(60).Select(entry => $"    {entry.Timestamp:HH:mm:ss.fff} [{entry.LevelName}] {entry.Message}"));

        public async ValueTask DisposeAsync()
        {
            await emsp.DisposeAsync();
            resolver.Dispose();
            Products.Remove(directory);
        }

    }

}
