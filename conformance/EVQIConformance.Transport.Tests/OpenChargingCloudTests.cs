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
    /// The first two products under test: the charging station and the CSMS of Open Charging Cloud.
    /// They get no special treatment: what they do not meet stands in FINDINGS, and is listed below.
    /// </summary>
    [TestFixture]
    [Parallelizable(ParallelScope.Children)]
    [FixtureLifeCycle(LifeCycle.InstancePerTestCase)]
    public class OpenChargingCloudTests
    {

        private static IEnumerable<TestCaseData> Clients
            => Judging.CasesOf("client");

        private static IEnumerable<TestCaseData> Servers
            => Judging.CasesOf("server");

        /// <summary>
        /// What these products are known not to meet, each of it in FINDINGS. It is expected to fail, so
        /// that whoever mends it learns here that the finding can go.
        /// </summary>
        private static readonly HashSet<(String Role, String Id)> known = [
            ("client", "EVQI-NET-OCPP-SSH-05"),   // F-01
            ("server", "EVQI-NET-OCPP-SSH-05")    // F-02
        ];

        #region (private static) Check(Verdicts, Log)

        private static void Check(String Role, IReadOnlyDictionary<String, Judgement> Verdicts, String Log)
        {
            Assert.Multiple(() => {

                Assert.That(Verdicts, Is.Not.Empty);

                foreach (var (id, judgement) in Verdicts)
                    Assert.That(judgement.Verdict, Is.EqualTo(known.Contains((Role, id)) ? Verdict.Fail : Verdict.Pass), $"{id}  {judgement}{Environment.NewLine}The log of the product:{Environment.NewLine}{Log}");

            });
        }

        #endregion

        #region TheStation(Transport, Case)

        [TestCaseSource(nameof(Clients))]
        public async Task TheStation(String Transport, String Case)
        {

            var recorder = new Recorder(StationUnderTest.Name, "client", Transport, Case);

            using       var pki     = new BenchPKI();
            await using var station = new StationUnderTest();

            await using ABenchServer bench = Transport == "wss"
                                                 ? new WebSocketBenchServer(recorder, pki)
                                                 : new SSHBenchServer(recorder);

            var transcript = await TransportRuns.OfAClient(bench, recorder, Case,
                                                           () => bench is WebSocketBenchServer wss
                                                                     ? station.ConnectTo(wss, pki)
                                                                     : station.ConnectTo((SSHBenchServer) bench));

            Check("client", Judging.Judged(transcript, "occ"), station.Log);

        }

        #endregion

        #region TheCSMS(Transport, Case)

        [TestCaseSource(nameof(Servers))]
        public async Task TheCSMS(String Transport, String Case)
        {

            var recorder = new Recorder(CSMSUnderTest.Name, "server", Transport, Case);

            using       var pki   = new BenchPKI();
            await using var csms  = await CSMSUnderTest.Start(pki);

            ABenchClient    bench = Transport == "wss"
                                        ? new WebSocketBenchClient(recorder, csms.URL, pki.CA, CSMSUnderTest.Login, CSMSUnderTest.Password)
                                        : new SSHBenchClient(recorder, csms.SSHPort, csms.HostKey, CSMSUnderTest.Login, csms.StationKey);

            var transcript = await TransportRuns.OfAServer(bench, recorder, Case);

            Check("server", Judging.Judged(transcript, "occ"), csms.Log);

        }

        #endregion

    }

}
