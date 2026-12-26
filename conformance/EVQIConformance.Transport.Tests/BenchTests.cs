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

[assembly: LevelOfParallelism(16)]

namespace cloud.charging.open.EVQI.Conformance.Transport.Tests
{

    /// <summary>
    /// Judging a run the way anybody else would: from the file.
    /// </summary>
    internal static class Judging
    {

        public static readonly Catalogue Catalogue = Catalogue.Load(Path.Combine(AppContext.BaseDirectory, "catalogue", "EVQI-NET.yaml"));

        /// <summary>
        /// Write the transcript to a file, read it back, and judge it by every requirement it is about.
        /// </summary>
        public static IReadOnlyDictionary<String, Judgement> Judged(Transcript Transcript, String Name)
        {

            var directory = Path.Combine(TestContext.CurrentContext.WorkDirectory, "transcripts");
            var file      = Path.Combine(directory, $"{Name}-{Transcript.Run.Role}-{Transcript.Run.Transport}-{Transcript.Run.Case}.jsonl");

            Directory.CreateDirectory(directory);
            File.WriteAllText(file, Transcript.ToText());

            var read      = Transcript.Parse(File.ReadAllText(file));

            var verdicts  = Catalogue.Requirements.
                                Select(requirement => (requirement.Id, Judgement: TransportMonitors.Judge(requirement, read))).
                                Where (verdict     => verdict.Judgement.Verdict != Verdict.NotApplicable).
                                ToDictionary(verdict => verdict.Id, verdict => verdict.Judgement);

            foreach (var (id, judgement) in verdicts)
                TestContext.Out.WriteLine($"{id}  {judgement}");

            return verdicts;

        }

        /// <summary>
        /// Every role, transport and case there is.
        /// </summary>
        public static IEnumerable<TestCaseData> CasesOf(String Role)
            => from transport in new[] { "wss", "ssh" }
               from @case     in TransportRuns.CasesOf(Role, transport)
               select new TestCaseData(transport, @case);

    }


    /// <summary>
    /// The bench is tested with products it knows inside out: one that does everything right, and ones
    /// that do exactly one thing wrong. A bench that finds nothing wrong with the latter would find
    /// nothing wrong with anybody.
    /// </summary>
    [TestFixture]
    [Parallelizable(ParallelScope.Children)]
    public class BenchTests
    {

        #region Data

        private const String User      = "cs001";
        private const String Password  = "the-password-of-the-bench";

        /// <summary>
        /// The requirement each case is about.
        /// </summary>
        private static String About(String Role, String Transport, String Case)
            => Judging.Catalogue.Requirements.Single(requirement => requirement.Transport == Transport &&
                                                                    requirement.Roles.Contains(Role) &&
                                                                    requirement.Cases.Contains(Case)).Id;

        private static IEnumerable<TestCaseData> Clients
            => Judging.CasesOf("client");

        private static IEnumerable<TestCaseData> Servers
            => Judging.CasesOf("server");

        #endregion

        #region (private) RunOfAClient(Transport, Case, Right)

        private static async Task<IReadOnlyDictionary<String, Judgement>> RunOfAClient(String Transport, String Case, Boolean Right, OnInvalidUTF8 InvalidUTF8)
        {

            var recorder = new Recorder(Right ? "a client that is right" : "a client that is wrong", "client", Transport, Case);

            using       var pki      = new BenchPKI();
            using       var stopping = new CancellationTokenSource();

            await using ABenchServer bench = Transport == "wss"
                                                 ? new WebSocketBenchServer(recorder, pki)
                                                 : new SSHBenchServer(recorder);

            // What the product writes down is its own business.
            var own     = new Recorder("", "", "", "");

            ABenchClient product = bench is WebSocketBenchServer wss
                                       ? new WebSocketBenchClient(own, wss.URL, pki.CA, User, Password)
                                             { BelievesEverybody = !Right, TakesAnySubprotocol = !Right, InvalidUTF8 = InvalidUTF8 }
                                       : new SSHBenchClient(own, bench.Port, ((SSHBenchServer) bench).Fingerprint, User, org.GraphDefined.Vanaheimr.Hermod.SSH.SshHostKey.GenerateEd25519())
                                             { BelievesEverybody = !Right, TakesAnySubprotocol = !Right, InvalidUTF8 = InvalidUTF8 };

            var coming = Task.CompletedTask;

            var transcript = await TransportRuns.OfAClient(bench, recorder, Case, () => {

                                 coming = Task.Run(async () => {
                                              while (!stopping.IsCancellationRequested)
                                              {

                                                  if (await product.Connect(new ClientBehaviour("control", true, [ "ocpp2.1", "ocpp2.0.1" ], true)) is BenchSession session)
                                                      await Task.WhenAny(session.Over, Task.Delay(Timeout.Infinite, stopping.Token));

                                                  await Task.WhenAny(Task.Delay(200, stopping.Token));

                                              }
                                          });

                                 return Task.CompletedTask;

                             });

            await stopping.CancelAsync();
            await bench.DisposeAsync();
            await coming;

            return Judging.Judged(transcript, Right ? "right" : $"wrong-{InvalidUTF8}");

        }

        #endregion

        #region (private) RunOfAServer(Transport, Case, Right)

        private static async Task<IReadOnlyDictionary<String, Judgement>> RunOfAServer(String Transport, String Case, Boolean Right, OnInvalidUTF8 InvalidUTF8)
        {

            var recorder = new Recorder(Right ? "a server that is right" : "a server that is wrong", "server", Transport, Case);

            using       var pki  = new BenchPKI();

            var key  = org.GraphDefined.Vanaheimr.Hermod.SSH.SshHostKey.GenerateEd25519();
            var own  = new Recorder("", "", "", "");

            await using ABenchServer product = Transport == "wss"
                                                   ? new WebSocketBenchServer(own, pki)
                                                   : new SSHBenchServer(own);

            product.InvalidUTF8  = InvalidUTF8;

            if (Right)
                product.LetsIn   = (user, secret) => user == User && secret == (Transport == "wss" ? Password : org.GraphDefined.Vanaheimr.Hermod.SSH.SshFingerprint.Sha256(key.PublicKeyBlob));

            ABenchClient bench   = product is WebSocketBenchServer wss
                                       ? new WebSocketBenchClient(recorder, wss.URL, pki.CA, User, Password)
                                       : new SSHBenchClient(recorder, product.Port, ((SSHBenchServer) product).Fingerprint, User, key);

            // A wrong one is right on the first connection, the control, or there would be nothing to judge.
            if (!Right)
                product.BehaviourOn = connection => new ServerBehaviour(Subprotocol: (connection, Case) switch {
                                                                            (> 1, "unknown-subprotocol")  => SubprotocolChoice.NotOffered,
                                                                            (> 1, "no-subprotocol")       => SubprotocolChoice.None,
                                                                            _                             => SubprotocolChoice.FirstKnown
                                                                        });

            product.Start();

            return Judging.Judged(await TransportRuns.OfAServer(bench, recorder, Case), Right ? "right" : $"wrong-{InvalidUTF8}");

        }

        #endregion


        #region AProductThatIsRight_Passes(...)

        [TestCaseSource(nameof(Clients))]
        public async Task AClientThatIsRight_Passes(String Transport, String Case)
        {
            var verdicts = await RunOfAClient(Transport, Case, true, OnInvalidUTF8.CloseWith1007);
            Assert.That(verdicts.Keys,                                         Does.Contain(About("client", Transport, Case)));
            Assert.That(verdicts.Values.Select(judgement => judgement.Verdict), Is.All.EqualTo(Verdict.Pass));
        }

        [TestCaseSource(nameof(Servers))]
        public async Task AServerThatIsRight_Passes(String Transport, String Case)
        {
            var verdicts = await RunOfAServer(Transport, Case, true, OnInvalidUTF8.CloseWith1007);
            Assert.That(verdicts.Keys,                                         Does.Contain(About("server", Transport, Case)));
            Assert.That(verdicts.Values.Select(judgement => judgement.Verdict), Is.All.EqualTo(Verdict.Pass));
        }

        #endregion

        #region AProductThatIsWrong_IsFound(...)

        [TestCaseSource(nameof(Clients))]
        public async Task AClientThatIsWrong_IsFound(String Transport, String Case)
        {
            var verdicts = await RunOfAClient(Transport, Case, false, OnInvalidUTF8.Ignore);
            Assert.That(verdicts[About("client", Transport, Case)].Verdict, Is.EqualTo(Verdict.Fail));
        }

        [TestCaseSource(nameof(Servers))]
        public async Task AServerThatIsWrong_IsFound(String Transport, String Case)
        {
            var verdicts = await RunOfAServer(Transport, Case, false, OnInvalidUTF8.Ignore);
            Assert.That(verdicts[About("server", Transport, Case)].Verdict, Is.EqualTo(Verdict.Fail));
        }

        /// <summary>
        /// Over SSH the code matters, too.
        /// </summary>
        [Test]
        public async Task TheWrongCloseCodeOverSSH_IsFound()
        {
            Assert.That((await RunOfAClient("ssh", "invalid-utf8", true, OnInvalidUTF8.CloseWith1002))["EVQI-NET-OCPP-SSH-02"].Verdict, Is.EqualTo(Verdict.Fail));
            Assert.That((await RunOfAServer("ssh", "invalid-utf8", true, OnInvalidUTF8.CloseWith1002))["EVQI-NET-OCPP-SSH-02"].Verdict, Is.EqualTo(Verdict.Fail));
        }

        #endregion

    }

}
