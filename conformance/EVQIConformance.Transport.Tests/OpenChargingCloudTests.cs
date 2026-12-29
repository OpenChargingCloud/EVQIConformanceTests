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

using NUnit.Framework;

using cloud.charging.open.EVQI.Conformance.Bench;

#endregion

namespace cloud.charging.open.EVQI.Conformance.Transport.Tests
{

    /// <summary>
    /// The first products under test: the charging station, the CSMS and the EMSP of Open Charging Cloud.
    /// They get no special treatment: what they do not meet stands in FINDINGS, and is listed below.
    /// </summary>
    [TestFixture]
    [Parallelizable(ParallelScope.Children)]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public class OpenChargingCloudTests
    {

        private static IEnumerable<TestCaseData> Stations
            => Judging.CasesOf("client", "ocpp");

        private static IEnumerable<TestCaseData> CSMSs
            => Judging.CasesOf("server", "ocpp", "ocpi");

        private static IEnumerable<TestCaseData> OCPIServers
            => Judging.CasesOf("server", "ocpi");

        private static IEnumerable<TestCaseData> OCPIClients
            => Judging.CasesOf("client", "ocpi");

        /// <summary>
        /// What these products are known not to meet, each of it in FINDINGS. It is expected to fail, so
        /// that whoever mends it learns here that the finding can go. Where a finding hides whether
        /// something else is met, that is Inconclusive.
        /// </summary>
        private static readonly Known[] known = [

            // F-03: an action that names its version is not known.
            new (CSMSUnderTest.Name, "server", "EVQI-NET-OCPI-07"),
            new (EMSPUnderTest.Name, "server", "EVQI-NET-OCPI-07"),

            // F-04: an object from the future is taken.
            new (CSMSUnderTest.Name, "server", "EVQI-NET-OCPI-10"),
            new (EMSPUnderTest.Name, "server", "EVQI-NET-OCPI-10"),
            new (EMSPUnderTest.Name, "client", "EVQI-NET-OCPI-10"),

            // F-05: OCPI without a subprotocol, over SSH on both sides, and over a WebSocket as a client.
            new (CSMSUnderTest.Name, "server", "EVQI-NET-OCPI-01", "ssh", "no-subprotocol"),
            new (EMSPUnderTest.Name, "server", "EVQI-NET-OCPI-01", "ssh", "no-subprotocol"),
            new (CSMSUnderTest.Name, "client", "EVQI-NET-OCPI-02", null,  "no-subprotocol"),
            new (EMSPUnderTest.Name, "client", "EVQI-NET-OCPI-02", null,  "no-subprotocol"),

            // F-06: over a WebSocket, another subprotocol ends the connection without a CLOSE.
            new (CSMSUnderTest.Name, "client", "EVQI-NET-OCPI-02", "wss", "unoffered-subprotocol"),
            new (EMSPUnderTest.Name, "client", "EVQI-NET-OCPI-02", "wss", "unoffered-subprotocol"),

            // F-07: who dials does not know who is at the other end, and answers hardly anything. So most
            // of the rest cannot be judged there.
            new (CSMSUnderTest.Name, "client", "EVQI-NET-OCPI-12"),
            new (EMSPUnderTest.Name, "client", "EVQI-NET-OCPI-12"),
            .. new[] { "03", "04", "06", "07", "08", "09", "10", "11" }.Select(number => new Known(CSMSUnderTest.Name, "client", $"EVQI-NET-OCPI-{number}", Verdict: Verdict.Inconclusive)),
            .. new[] { "03", "04", "06", "07", "08",             "11" }.Select(number => new Known(EMSPUnderTest.Name, "client", $"EVQI-NET-OCPI-{number}", Verdict: Verdict.Inconclusive)),

            // F-08: an EMSP that dials takes from one CPO what belongs to another.
            new (EMSPUnderTest.Name, "client", "EVQI-NET-OCPI-09")

        ];

        /// <summary>
        /// A known finding: where, and what the verdict is as long as it is there.
        /// </summary>
        private sealed record Known(String Product, String Role, String Id, String? Transport = null, String? Case = null, Verdict Verdict = Verdict.Fail)
        {

            public Boolean IsAbout(String Product, RunInfo Run, String Id)
                => this.Product == Product && Role == Run.Role && this.Id == Id &&
                   (Transport is null || Transport == Run.Transport) &&
                   (Case      is null || Case      == Run.Case);

        }

        #region (private static) Check(Product, Verdicts, Log, Run)

        private static void Check(String Product, IReadOnlyDictionary<String, Judgement> Verdicts, String Log, RunInfo Run)
        {
            Assert.Multiple(() => {

                Assert.That(Verdicts, Is.Not.Empty);

                foreach (var (id, judgement) in Verdicts)
                    Assert.That(judgement.Verdict,
                                Is.EqualTo(known.SingleOrDefault(finding => finding.IsAbout(Product, Run, id))?.Verdict ?? Verdict.Pass),
                                $"{id}  {judgement}{Environment.NewLine}The log of the product:{Environment.NewLine}{Log}");

            });
        }

        #endregion

        #region TheStation(Protocol, Transport, Case)

        [TestCaseSource(nameof(Stations))]
        public async Task TheStation(String Protocol, String Transport, String Case)
        {

            var recorder = new Recorder(StationUnderTest.Name, "client", Transport, Case, Protocol);

            using       var pki     = new BenchPKI();
            await using var station = new StationUnderTest();

            await using ABenchServer bench = Transport == "wss"
                                                 ? new WebSocketBenchServer(recorder, pki)
                                                 : new SSHBenchServer(recorder);

            var transcript = await TransportRuns.OfAClient(bench, recorder, Case,
                                                           () => bench is WebSocketBenchServer wss
                                                                     ? station.ConnectTo(wss, pki)
                                                                     : station.ConnectTo((SSHBenchServer) bench));

            Check(StationUnderTest.Name, Judging.Judged(transcript, "station"), station.Log, transcript.Run);

        }

        #endregion

        #region TheCSMS(Protocol, Transport, Case) / TheCSMSThatDials(...)

        /// <summary>
        /// The bench dials: as a charging station over OCPP, and as an EMSP over OCPI.
        /// </summary>
        [TestCaseSource(nameof(CSMSs))]
        public async Task TheCSMS(String Protocol, String Transport, String Case)
        {

            var recorder = new Recorder(CSMSUnderTest.Name, "server", Transport, Case, Protocol);

            using       var pki   = new BenchPKI();
            await using var csms  = await CSMSUnderTest.Start(pki);

            if (Protocol == "ocpi")
                await csms.ExpectAnEMSP(Transport);
            else
                csms.ExpectAStation();

            BenchProtocol   asks  = Protocol == "ocpi" ? new OCPI(Products.EMSP, Products.CPO) : new OCPP();

            var transcript = await TransportRuns.OfAServer(Client(recorder, asks, pki, csms.URL, csms.SSHPort, csms.HostKey, csms.ClientKey,
                                                                  Protocol == "ocpi" ? Products.NameOf(Products.EMSP) : CSMSUnderTest.Login),
                                                           recorder, Case);

            Check(CSMSUnderTest.Name, Judging.Judged(transcript, "csms"), csms.Log, transcript.Run);

        }

        /// <summary>
        /// The CSMS dials over OCPI, and the bench is the EMSP.
        /// </summary>
        [TestCaseSource(nameof(OCPIClients))]
        public async Task TheCSMSThatDials(String Protocol, String Transport, String Case)
        {

            var recorder = new Recorder(CSMSUnderTest.Name, "client", Transport, Case, Protocol);

            using       var pki   = new BenchPKI();
            await using var csms  = await CSMSUnderTest.Start(pki);
            await using var bench = Server(recorder, new OCPI(Products.EMSP, Products.CPO), pki);

            var transcript = await TransportRuns.OfAClient(bench, recorder, Case, () => csms.Dial(bench, pki));

            Check(CSMSUnderTest.Name, Judging.Judged(transcript, "csms"), csms.Log, transcript.Run);

        }

        #endregion

        #region TheEMSP(Protocol, Transport, Case) / TheEMSPThatDials(...)

        /// <summary>
        /// The bench dials, and is the CPO.
        /// </summary>
        [TestCaseSource(nameof(OCPIServers))]
        public async Task TheEMSP(String Protocol, String Transport, String Case)
        {

            var recorder = new Recorder(EMSPUnderTest.Name, "server", Transport, Case, Protocol);

            using       var pki   = new BenchPKI();
            await using var emsp  = await EMSPUnderTest.Start(pki);

            await emsp.ExpectACPO(Transport);

            var transcript = await TransportRuns.OfAServer(Client(recorder, new OCPI(Products.CPO, Products.EMSP), pki, emsp.URL, emsp.SSHPort, emsp.HostKey, emsp.ClientKey,
                                                                  Products.NameOf(Products.CPO)),
                                                           recorder, Case);

            Check(EMSPUnderTest.Name, Judging.Judged(transcript, "emsp"), emsp.Log, transcript.Run);

        }

        /// <summary>
        /// The EMSP dials, and the bench is the CPO.
        /// </summary>
        [TestCaseSource(nameof(OCPIClients))]
        public async Task TheEMSPThatDials(String Protocol, String Transport, String Case)
        {

            var recorder = new Recorder(EMSPUnderTest.Name, "client", Transport, Case, Protocol);

            using       var pki   = new BenchPKI();
            await using var emsp  = await EMSPUnderTest.Start(pki);
            await using var bench = Server(recorder, new OCPI(Products.CPO, Products.EMSP), pki);

            var transcript = await TransportRuns.OfAClient(bench, recorder, Case, () => emsp.Dial(bench, pki));

            Check(EMSPUnderTest.Name, Judging.Judged(transcript, "emsp"), emsp.Log, transcript.Run);

        }

        #endregion

        #region (private static) Server(...) / Client(...)

        private static ABenchServer Server(Recorder Recorder, BenchProtocol Protocol, BenchPKI PKI)
            => Recorder.Transport == "wss"
                   ? new WebSocketBenchServer(Recorder, PKI) { Protocol = Protocol }
                   : new SSHBenchServer(Recorder)            { Protocol = Protocol };

        private static ABenchClient Client(Recorder Recorder, BenchProtocol Protocol, BenchPKI PKI, Uri URL, Int32 SSHPort, String HostKey, org.GraphDefined.Vanaheimr.Hermod.SSH.ISshHostKey Key, String Login)
            => Recorder.Transport == "wss"
                   ? new WebSocketBenchClient(Recorder, URL, PKI.CA, Login, Products.Password) { Protocol = Protocol }
                   : new SSHBenchClient(Recorder, SSHPort, HostKey, Login, Key)                { Protocol = Protocol };

        #endregion

    }

}
