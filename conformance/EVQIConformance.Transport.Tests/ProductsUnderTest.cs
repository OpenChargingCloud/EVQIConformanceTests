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
    /// What both adapters need: a directory of its own per product, and no time servers and no name
    /// servers, so that nothing leaves this machine.
    /// </summary>
    internal static class Products
    {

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
    /// CA of the bench, and at ssh://, both for one station.
    /// </summary>
    internal sealed class CSMSUnderTest : IAsyncDisposable
    {

        public const String             Login      = "cs001";
        public const String             Password   = "a-password-long-enough-for-ocpp";
        public const String             Name       = "CSMS (Open Charging Cloud)";

        private readonly String         directory;
        private readonly DNSClient      resolver;
        private readonly CSMS.CSMS      csms;

        /// <summary>The key the station it knows signs in with.</summary>
        public ISshHostKey              StationKey { get; } = SshHostKey.GenerateEd25519();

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

            // The certificate has to be there before it starts: that is when it decides to speak TLS.
            var store     = new CertificateStore(Path.Combine(directory, CertificatesConfiguration.DefaultDirectory),
                                                 new EventLog(),
                                                 NodeName:      "CSMS",
                                                 Listeners:     [ OCPPServingNode.StationListener ],
                                                 RequestKinds:  [ CertificateKind.TLSServerIdentity ]);

            store.Reload();

            Assert.That(store.TryCreateRequest(CertificateKind.TLSServerIdentity, "CN=127.0.0.1", null, new CertificateRequestAsks(ReachableAs: [ "127.0.0.1" ]),
                                               [ OCPPServingNode.StationListener ], null, out var request, out var error, out _),
                        Is.True, error);

            Assert.That(store.TryAnswerRequest(PKI.Sign(request!.CSR) + Environment.NewLine + PKI.CA.ExportCertificatePem(), out _, out _, out _, out error, out _),
                        Is.True, error);

            var port      = IPPort.Zero;

            var csms      = await TestPorts.StartedOnFreshPorts(() => {

                                port = TestPorts.Free();

                                var configFile = Path.Combine(directory, "configuration.json");

                                File.WriteAllText(configFile, new JObject(
                                    Products.NoTimeServers,
                                    new JProperty("webSocketServer",  new JObject(
                                        new JProperty("enabled",               true),
                                        new JProperty("address",               "127.0.0.1"),
                                        new JProperty("port",                  port.ToUInt16()),
                                        new JProperty("clientAuthentication",  new JArray("httpAuthOverTLS")),
                                        new JProperty("reachableAs",           new JArray("127.0.0.1")),
                                        new JProperty("subprotocols",          new JArray("ocpp2.1", "ocpp2.0.1")),
                                        new JProperty("ssh",                   new JObject(new JProperty("enabled", true)))
                                    )),
                                    new JProperty("ssh",              new JObject(
                                        new JProperty("enabled",  true),
                                        new JProperty("port",     TestPorts.Free().ToUInt16())
                                    ))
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

            Assert.That(csms.WebSocketLogins.TrySetPasswordAuthentication(User_Id.Parse(Login), Password, null, I18NString.Create("The test bench"), out error),
                        Is.True, error);

            Assert.That(csms.TryAddStationSSHKey(User_Id.Parse(Login), SshPublicKey.FromHostKey(product.StationKey).ToAuthorizedKeyLine(), "The test bench", null, null, "tests", out _, out error, out _),
                        Is.True, error);

            return product;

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

}
