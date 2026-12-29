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

using System.Text.Json.Nodes;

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
            var file      = Path.Combine(directory, $"{Name}-{Transcript.Run.Protocol}-{Transcript.Run.Role}-{Transcript.Run.Transport}-{Transcript.Run.Case}.jsonl");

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
        /// Every protocol, transport and case there is for a role.
        /// </summary>
        public static IEnumerable<TestCaseData> CasesOf(String Role, params String[] Protocols)
            => from protocol  in Protocols
               from transport in new[] { "wss", "ssh" }
               from @case     in TransportRuns.CasesOf(Role, transport, protocol)
               select new TestCaseData(protocol, transport, @case);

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
        /// The two parties of OCPI. As with the products, the one that dials is the EMSP.
        /// </summary>
        private static readonly OCPIParty cpo   = new ("DE", "GEF", true);
        private static readonly OCPIParty emsp  = new ("DE", "GDF", false);

        /// <summary>
        /// The requirements a case is about: one of the transport, one of the protocol, or both.
        /// </summary>
        private static String[] About(String Role, String Protocol, String Transport, String Case)
            => [.. Judging.Catalogue.Requirements.Where (requirement => requirement.IsAbout(Role, Transport, Protocol) &&
                                                                        requirement.Cases.Contains(Case)).
                                                  Select(requirement => requirement.Id)];

        private static IEnumerable<TestCaseData> Clients
            => Judging.CasesOf("client", "ocpp", "ocpi");

        private static IEnumerable<TestCaseData> Servers
            => Judging.CasesOf("server", "ocpp", "ocpi");

        #endregion

        #region (private class) WrongOCPI

        /// <summary>
        /// A party of OCPI that turns its answer to every probe around, and is right otherwise: it
        /// refuses what it has to answer, does what it has to refuse, and answers what is no question.
        /// </summary>
        private sealed class WrongOCPI(OCPIParty Me, OCPIParty Bench) : OCPI(Me, Bench)
        {

            public override JsonArray? AnswerTo(JsonNode? Message)
            {

                var answer = base.AnswerTo(Message);
                var id     = (Message as JsonArray)?.ElementAtOrDefault(1) is JsonValue value && value.TryGetValue<String>(out var text) ? text : null;

                if (answer is null)
                    return new JsonArray(4, id, "FormationViolation", "This is no request!", new JsonObject());

                if (id?.StartsWith(ProbeId, StringComparison.Ordinal) != true)
                    return answer;

                return answer[0]!.GetValue<Int32>() == 3
                           ? new JsonArray(4, id, "NotImplemented", "", new JsonObject())
                           : new JsonArray(3, id, new JsonObject());

            }

        }

        /// <summary>
        /// A party of OCPI that says how many objects it sends, and not how many there are.
        /// </summary>
        private sealed class OCPIWithoutATotal(OCPIParty Me, OCPIParty Bench) : OCPI(Me, Bench)
        {

            public override JsonArray? AnswerTo(JsonNode? Message)
            {

                var answer = base.AnswerTo(Message);

                if (answer?.Count == 3)
                    (answer[2] as JsonObject)?.Remove("total_count");

                return answer;

            }

        }

        #endregion

        #region (private) RunOfAClient(Protocol, Transport, Case, Right, InvalidUTF8, Speaks)

        private static async Task<IReadOnlyDictionary<String, Judgement>> RunOfAClient(String          Protocol,
                                                                                       String          Transport,
                                                                                       String          Case,
                                                                                       Boolean         Right,
                                                                                       OnInvalidUTF8   InvalidUTF8,
                                                                                       BenchProtocol?  Speaks   = null)
        {

            var recorder = new Recorder(Right ? "a client that is right" : "a client that is wrong", "client", Transport, Case, Protocol);

            BenchProtocol asked   = Protocol == "ocpi" ? new OCPI(cpo, emsp).Has("LOC1") : new OCPP();
            var           speaks  = Speaks ?? (Protocol == "ocpp" ? new OCPP()
                                                                  : (Right ? new OCPI(emsp, cpo) : new WrongOCPI(emsp, cpo)).Has("TOKEN1"));

            using       var pki      = new BenchPKI();
            using       var stopping = new CancellationTokenSource();

            await using ABenchServer bench = Transport == "wss"
                                                 ? new WebSocketBenchServer(recorder, pki) { Protocol = asked }
                                                 : new SSHBenchServer(recorder)            { Protocol = asked };

            // What the product writes down is its own business.
            var own     = new Recorder("", "", "", "");

            ABenchClient product = bench is WebSocketBenchServer wss
                                       ? new WebSocketBenchClient(own, wss.URL, pki.CA, User, Password)
                                             { Protocol = speaks, BelievesEverybody = !Right, TakesAnySubprotocol = !Right, InvalidUTF8 = InvalidUTF8 }
                                       : new SSHBenchClient(own, bench.Port, ((SSHBenchServer) bench).Fingerprint, User, org.GraphDefined.Vanaheimr.Hermod.SSH.SshHostKey.GenerateEd25519())
                                             { Protocol = speaks, BelievesEverybody = !Right, TakesAnySubprotocol = !Right, InvalidUTF8 = InvalidUTF8 };

            String[] offers = Protocol == "ocpi" ? [ "ocpi2.3.0" ] : [ "ocpp2.1", "ocpp2.0.1" ];

            var coming = Task.CompletedTask;

            var transcript = await TransportRuns.OfAClient(bench, recorder, Case, () => {

                                 coming = Task.Run(async () => {
                                              while (!stopping.IsCancellationRequested)
                                              {

                                                  if (await product.Connect(new ClientBehaviour("control", true, offers, true)) is BenchSession session)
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

        #region (private) RunOfAServer(Protocol, Transport, Case, Right, InvalidUTF8, Speaks)

        private static async Task<IReadOnlyDictionary<String, Judgement>> RunOfAServer(String          Protocol,
                                                                                       String          Transport,
                                                                                       String          Case,
                                                                                       Boolean         Right,
                                                                                       OnInvalidUTF8   InvalidUTF8,
                                                                                       BenchProtocol?  Speaks   = null)
        {

            var recorder = new Recorder(Right ? "a server that is right" : "a server that is wrong", "server", Transport, Case, Protocol);

            BenchProtocol asks    = Protocol == "ocpi" ? new OCPI(emsp, cpo).Has("TOKEN1") : new OCPP();
            var           speaks  = Speaks ?? (Protocol == "ocpp" ? new OCPP()
                                                                  : (Right ? new OCPI(cpo, emsp) : new WrongOCPI(cpo, emsp)).Has("LOC1"));

            using       var pki  = new BenchPKI();

            var key  = org.GraphDefined.Vanaheimr.Hermod.SSH.SshHostKey.GenerateEd25519();
            var own  = new Recorder("", "", "", "");

            await using ABenchServer product = Transport == "wss"
                                                   ? new WebSocketBenchServer(own, pki) { Protocol = speaks }
                                                   : new SSHBenchServer(own)            { Protocol = speaks };

            product.InvalidUTF8  = InvalidUTF8;

            if (Right)
                product.LetsIn   = (user, secret) => user == User && secret == (Transport == "wss" ? Password : org.GraphDefined.Vanaheimr.Hermod.SSH.SshFingerprint.Sha256(key.PublicKeyBlob));

            ABenchClient bench   = product is WebSocketBenchServer wss
                                       ? new WebSocketBenchClient(recorder, wss.URL, pki.CA, User, Password)                                            { Protocol = asks }
                                       : new SSHBenchClient(recorder, product.Port, ((SSHBenchServer) product).Fingerprint, User, key)                { Protocol = asks };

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
        public async Task AClientThatIsRight_Passes(String Protocol, String Transport, String Case)
            => AssertThatAllPass(await RunOfAClient(Protocol, Transport, Case, true, OnInvalidUTF8.CloseWith1007),
                                 About("client", Protocol, Transport, Case));

        [TestCaseSource(nameof(Servers))]
        public async Task AServerThatIsRight_Passes(String Protocol, String Transport, String Case)
            => AssertThatAllPass(await RunOfAServer(Protocol, Transport, Case, true, OnInvalidUTF8.CloseWith1007),
                                 About("server", Protocol, Transport, Case));

        private static void AssertThatAllPass(IReadOnlyDictionary<String, Judgement> Verdicts, String[] About)
        {
            Assert.That(About,         Is.Not.Empty);
            Assert.That(Verdicts.Keys, Is.SupersetOf(About));
            Assert.That(Verdicts.Values.Select(judgement => judgement.Verdict), Is.All.EqualTo(Verdict.Pass));
        }

        #endregion

        #region AProductThatIsWrong_IsFound(...)

        [TestCaseSource(nameof(Clients))]
        public async Task AClientThatIsWrong_IsFound(String Protocol, String Transport, String Case)
            => AssertThatTheseFail(await RunOfAClient(Protocol, Transport, Case, false, OnInvalidUTF8.Ignore),
                                   About("client", Protocol, Transport, Case));

        [TestCaseSource(nameof(Servers))]
        public async Task AServerThatIsWrong_IsFound(String Protocol, String Transport, String Case)
            => AssertThatTheseFail(await RunOfAServer(Protocol, Transport, Case, false, OnInvalidUTF8.Ignore),
                                   About("server", Protocol, Transport, Case));

        private static void AssertThatTheseFail(IReadOnlyDictionary<String, Judgement> Verdicts, String[] About)
        {
            Assert.That(About,                                      Is.Not.Empty);
            Assert.That(About.Select(id => Verdicts[id].Verdict),   Is.All.EqualTo(Verdict.Fail));
        }

        /// <summary>
        /// Over SSH the code matters, too.
        /// </summary>
        [Test]
        public async Task TheWrongCloseCodeOverSSH_IsFound()
        {
            Assert.That((await RunOfAClient("ocpp", "ssh", "invalid-utf8", true, OnInvalidUTF8.CloseWith1002))["EVQI-NET-OCPP-SSH-02"].Verdict, Is.EqualTo(Verdict.Fail));
            Assert.That((await RunOfAServer("ocpp", "ssh", "invalid-utf8", true, OnInvalidUTF8.CloseWith1002))["EVQI-NET-OCPP-SSH-02"].Verdict, Is.EqualTo(Verdict.Fail));
        }

        /// <summary>
        /// A list that does not say how many there are is found in every run, whatever it is about.
        /// </summary>
        [TestCase("wss")]
        [TestCase("ssh")]
        public async Task AListWithoutATotal_IsFound(String Transport)
        {
            Assert.That((await RunOfAClient("ocpi", Transport, "invalid-utf8", true, OnInvalidUTF8.CloseWith1007, new OCPIWithoutATotal(emsp, cpo)))["EVQI-NET-OCPI-12"].Verdict, Is.EqualTo(Verdict.Fail));
            Assert.That((await RunOfAServer("ocpi", Transport, "invalid-utf8", true, OnInvalidUTF8.CloseWith1007, new OCPIWithoutATotal(cpo, emsp)))["EVQI-NET-OCPI-12"].Verdict, Is.EqualTo(Verdict.Fail));
        }

        #endregion

    }

}
