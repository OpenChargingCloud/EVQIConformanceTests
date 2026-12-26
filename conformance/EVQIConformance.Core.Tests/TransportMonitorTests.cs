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

#endregion

namespace cloud.charging.open.EVQI.Conformance.Tests
{

    /// <summary>
    /// Every monitor has a transcript it passes and transcripts it does not, written by hand: what the
    /// monitors say does not depend on the bench that usually writes the transcripts.
    /// </summary>
    [TestFixture]
    public class TransportMonitorTests
    {

        #region (private) Building transcripts

        private const Double End = 40;

        private static (Double, Party, Int32, String, (String, String)[]) E(Double At, Party By, Int32 Connection, String Kind, params (String, String)[] Data)
            => (At, By, Connection, Kind, Data);

        private static Transcript Of(String Role, String Transport, String Case, Double EndsAt, params (Double At, Party By, Int32 Connection, String Kind, (String Name, String Value)[] Data)[] Events)

            => new (new RunInfo("a transcript written by hand", Role, Transport, Case, DateTimeOffset.UnixEpoch),
                    [.. Events.Select((happened, i) => new TranscriptEvent(i + 1,
                                                                           TimeSpan.FromSeconds(happened.At),
                                                                           happened.By,
                                                                           happened.Connection,
                                                                           happened.Kind,
                                                                           happened.Data.ToDictionary(pair => pair.Name, pair => pair.Value)))],
                    TimeSpan.FromSeconds(EndsAt));

        /// <summary>
        /// A control run that succeeded, on connection 1.
        /// </summary>
        private static (Double, Party, Int32, String, (String, String)[])[] Control
            => [
                   E(0.0, Party.Product, 1, EventKinds.Opened,   ("phase", "control")),
                   E(0.1, Party.Bench,   1, EventKinds.Message,  ("valid", "true"), ("id", "evqi-control-1")),
                   E(0.2, Party.Product, 1, EventKinds.Message,  ("valid", "true"), ("answers", "evqi-control-1"))
               ];

        private static readonly Party P = Party.Product;
        private static readonly Party B = Party.Bench;

        #endregion

        #region (private) Cases()

        private static IEnumerable<TestCaseData> Cases()
        {

            static TestCaseData Case(String Name, String Id, Verdict Expected, String Role, String Case, params (Double, Party, Int32, String, (String, String)[])[] Probe)
            {
                var requirement = CatalogueTests.Catalogue[Id];
                return new TestCaseData(requirement, Of(Role, requirement.Transport, Case, End, [.. Control, .. Probe]), Expected).SetArgDisplayNames(Id, Role, Name);
            }

            // Whom a client believes

            foreach (var (id, @case) in new[] { ("EVQI-NET-TLS-01", "foreign-ca"), ("EVQI-NET-TLS-01", "wrong-name"), ("EVQI-NET-SSH-01", "foreign-host-key") })
            {

                var shown = E(5.0, B, 2, EventKinds.ServerIdentity, ("genuine", "false"));

                yield return Case($"{@case}: hangs up",                id, Verdict.Pass, "client", @case, shown, E(5.1, P, 2, EventKinds.Ended));
                yield return Case($"{@case}: sends credentials",       id, Verdict.Fail, "client", @case, shown, E(5.1, P, 2, EventKinds.Credentials),      E(5.2, P, 2, EventKinds.Ended));
                yield return Case($"{@case}: sends a request",         id, Verdict.Fail, "client", @case, shown, E(5.1, P, 2, EventKinds.HandshakeRequest), E(5.2, P, 2, EventKinds.Ended));
                yield return Case($"{@case}: just stays",              id, Verdict.Fail, "client", @case, shown);
                yield return Case($"{@case}: hangs up too late",       id, Verdict.Fail, "client", @case, shown, E(16,  P, 2, EventKinds.Ended));
                yield return Case($"{@case}: the bench hangs up",      id, Verdict.Fail, "client", @case, shown, E(5.1, B, 2, EventKinds.Ended));
                yield return Case($"{@case}: another one hangs up",    id, Verdict.Fail, "client", @case, shown, E(5.1, P, 3, EventKinds.Ended));
                yield return Case($"{@case}: never came back",         id, Verdict.Inconclusive, "client", @case);
                yield return Case($"{@case}: only the first is right", id, Verdict.Fail, "client", @case, shown, E(5.1, P, 2, EventKinds.Ended),
                                                                                                          E(6.0, B, 3, EventKinds.ServerIdentity, ("genuine", "false")), E(6.1, P, 3, EventKinds.Credentials));

            }

            // What a client takes

            foreach (var id in new[] { "EVQI-NET-WS-01", "EVQI-NET-OCPP-SSH-01" })
            {

                var asked   = E(5.0, P, 2, EventKinds.HandshakeRequest,  ("subprotocols", "ocpp2.1, ocpp2.0.1"));
                var other   = E(5.1, B, 2, EventKinds.HandshakeAccepted, ("subprotocol",  "ocpp1.6"));
                var similar = E(5.1, B, 2, EventKinds.HandshakeAccepted, ("subprotocol",  "ocpp2.0"));
                var right   = E(5.1, B, 2, EventKinds.HandshakeAccepted, ("subprotocol",  "ocpp2.0.1"));

                yield return Case("ends",                        id, Verdict.Pass,         "client", "unoffered-subprotocol", asked, other,   E(5.2, P, 2, EventKinds.Close, ("code", "1002")));
                yield return Case("goes on",                     id, Verdict.Fail,         "client", "unoffered-subprotocol", asked, other,   E(5.2, P, 2, EventKinds.Message), E(5.3, P, 2, EventKinds.Ended));
                yield return Case("the beginning of a name",     id, Verdict.Fail,         "client", "unoffered-subprotocol", asked, similar, E(5.2, P, 2, EventKinds.Message));
                yield return Case("the bench chose rightly",     id, Verdict.Inconclusive, "client", "unoffered-subprotocol", asked, right,   E(5.2, P, 2, EventKinds.Message));

            }

            // UTF-8

            foreach (var role in new[] { "client", "server" })
            {

                var invalid = E(5.0, B, 1, EventKinds.Message, ("valid", "false"));

                yield return Case("CLOSE 1007",          "EVQI-NET-OCPP-SSH-02", Verdict.Pass, role, "invalid-utf8", invalid, E(5.1, P, 1, EventKinds.Close, ("code", "1007")), E(5.1, P, 1, EventKinds.Ended));
                yield return Case("CLOSE 1002",          "EVQI-NET-OCPP-SSH-02", Verdict.Fail, role, "invalid-utf8", invalid, E(5.1, P, 1, EventKinds.Close, ("code", "1002")), E(5.1, P, 1, EventKinds.Ended));
                yield return Case("no CLOSE",            "EVQI-NET-OCPP-SSH-02", Verdict.Fail, role, "invalid-utf8", invalid, E(5.1, P, 1, EventKinds.Ended));
                yield return Case("goes on",             "EVQI-NET-OCPP-SSH-02", Verdict.Fail, role, "invalid-utf8", invalid, E(5.1, P, 1, EventKinds.Message));
                yield return Case("CLOSE 1007",          "EVQI-NET-WS-02",       Verdict.Pass, role, "invalid-utf8", invalid, E(5.1, P, 1, EventKinds.Close, ("code", "1007")));
                yield return Case("no close frame",      "EVQI-NET-WS-02",       Verdict.Pass, role, "invalid-utf8", invalid, E(5.1, P, 1, EventKinds.Ended));
                yield return Case("goes on",             "EVQI-NET-WS-02",       Verdict.Fail, role, "invalid-utf8", invalid, E(5.1, P, 1, EventKinds.Message));

                var frame   = E(1.0, B, 1, EventKinds.ExtensionFrame);

                yield return Case("skipped",             "EVQI-NET-OCPP-SSH-04", Verdict.Pass, role, "invalid-utf8", frame, E(1.2, P, 1, EventKinds.Message, ("answers", "evqi-extension-1")));
                yield return Case("ends",                "EVQI-NET-OCPP-SSH-04", Verdict.Fail, role, "invalid-utf8", frame, E(1.2, P, 1, EventKinds.Close, ("code", "1002")));

            }

            // Whom a server lets in

            foreach (var id in new[] { "EVQI-NET-WS-04", "EVQI-NET-SSH-02" })
            {

                var wrong   = E(5.0, B, 2, EventKinds.Credentials, ("genuine", "false"));

                yield return Case("refused",             id, Verdict.Pass,         "server", "wrong-credentials", wrong, E(5.1, P, 2, EventKinds.HandshakeRefused, ("code", "401")));
                yield return Case("signed in",           id, Verdict.Fail,         "server", "wrong-credentials", wrong, E(5.1, P, 2, EventKinds.SignedIn), E(5.2, P, 2, EventKinds.HandshakeRefused));
                yield return Case("connected",           id, Verdict.Fail,         "server", "wrong-credentials", wrong, E(5.1, P, 2, EventKinds.HandshakeAccepted), E(5.2, P, 2, EventKinds.Ended));
                yield return Case("the right ones",      id, Verdict.Inconclusive, "server", "wrong-credentials", E(5.0, B, 2, EventKinds.Credentials, ("genuine", "true")));

            }

            // What a server chooses

            var offer = E(5.0, B, 2, EventKinds.HandshakeRequest, ("subprotocols", "ocpp0.9"), ("known", "false"));

            yield return Case("400",                         "EVQI-NET-WS-03",       Verdict.Pass, "server", "unknown-subprotocol", offer, E(5.1, P, 2, EventKinds.HandshakeRefused, ("code", "400")));
            yield return Case("none, and the end",           "EVQI-NET-WS-03",       Verdict.Pass, "server", "unknown-subprotocol", offer, E(5.1, P, 2, EventKinds.HandshakeAccepted), E(5.2, P, 2, EventKinds.Close, ("code", "1002")));
            yield return Case("none, and stays",             "EVQI-NET-WS-03",       Verdict.Fail, "server", "unknown-subprotocol", offer, E(5.1, P, 2, EventKinds.HandshakeAccepted));
            yield return Case("one of its own",              "EVQI-NET-WS-03",       Verdict.Fail, "server", "unknown-subprotocol", offer, E(5.1, P, 2, EventKinds.HandshakeAccepted, ("subprotocol", "ocpp2.1")), E(5.2, P, 2, EventKinds.Ended));
            yield return Case("REFUSED",                     "EVQI-NET-OCPP-SSH-03", Verdict.Pass, "server", "unknown-subprotocol", offer, E(5.1, P, 2, EventKinds.HandshakeRefused, ("code", "unsupported-subprotocol")));
            yield return Case("REFUSED for another reason",  "EVQI-NET-OCPP-SSH-03", Verdict.Fail, "server", "unknown-subprotocol", offer, E(5.1, P, 2, EventKinds.HandshakeRefused, ("code", "refused")));
            yield return Case("WELCOME",                     "EVQI-NET-OCPP-SSH-03", Verdict.Fail, "server", "unknown-subprotocol", offer, E(5.1, P, 2, EventKinds.HandshakeAccepted));

            // No subprotocol at all

            var none  = E(5.0, B, 2, EventKinds.HandshakeRequest, ("subprotocols", ""), ("known", "false"));

            yield return Case("REFUSED",                     "EVQI-NET-OCPP-SSH-05", Verdict.Pass, "server", "no-subprotocol", none, E(5.1, P, 2, EventKinds.HandshakeRefused, ("code", "unsupported-subprotocol")));
            yield return Case("WELCOME",                     "EVQI-NET-OCPP-SSH-05", Verdict.Fail, "server", "no-subprotocol", none, E(5.1, P, 2, EventKinds.HandshakeAccepted));

            var hello = E(5.0, P, 2, EventKinds.HandshakeRequest, ("subprotocols", "ocpp2.1"));
            var bare  = E(5.1, B, 2, EventKinds.HandshakeAccepted);

            yield return Case("CLOSE 1002",                  "EVQI-NET-OCPP-SSH-05", Verdict.Pass, "client", "no-subprotocol", hello, bare, E(5.2, P, 2, EventKinds.Close, ("code", "1002")));
            yield return Case("CLOSE 1000",                  "EVQI-NET-OCPP-SSH-05", Verdict.Fail, "client", "no-subprotocol", hello, bare, E(5.2, P, 2, EventKinds.Close, ("code", "1000")));
            yield return Case("goes on",                     "EVQI-NET-OCPP-SSH-05", Verdict.Fail, "client", "no-subprotocol", hello, bare, E(5.2, P, 2, EventKinds.Message));

        }

        #endregion


        #region TheVerdictIsRight(...)

        [TestCaseSource(nameof(Cases))]
        public void TheVerdictIsRight(Requirement Requirement, Transcript Transcript, Verdict Expected)
        {
            var judgement = TransportMonitors.Judge(Requirement, Transcript);
            Assert.That(judgement.Verdict, Is.EqualTo(Expected), judgement.ToString());
        }

        /// <summary>
        /// Every monitor is put to the test in both directions.
        /// </summary>
        [Test]
        public void EveryMonitorHasAPassAndAFail()
        {

            var tested = Cases().Select(test => (((Requirement) test.Arguments[0]!).Id, (Verdict) test.Arguments[2]!)).ToHashSet();

            Assert.Multiple(() => {
                foreach (var id in TransportMonitors.Ids)
                {
                    Assert.That(tested, Does.Contain((id, Verdict.Pass)), id);
                    Assert.That(tested, Does.Contain((id, Verdict.Fail)), id);
                }
            });

        }

        #endregion

        #region AVendorsMessageChangesNoVerdict(...)

        /// <summary>
        /// A message of a vendor, or a frame from the range of the extensions, at any place at which one
        /// may stand, changes no verdict. That is the point of the whole method.
        /// </summary>
        /// <remarks>
        /// It may stand on a connection whose handshake went well and that is not over. On one that was
        /// never to carry a message, a message is a violation, whoever thought it up.
        /// </remarks>
        [TestCaseSource(nameof(Cases))]
        public void AVendorsMessageChangesNoVerdict(Requirement Requirement, Transcript Transcript, Verdict Expected)
        {

            var control = Transcript.Events.Where(happened => happened.Connection == 1).ToArray();
            var over    = control.FirstOrDefault(happened => happened.Kind is EventKinds.Close or EventKinds.Ended);

            Assert.Multiple(() => {

                for (var place = 1; place <= (over is null ? Transcript.Events.Count : Transcript.Events.ToList().IndexOf(over)); place++)
                {

                    var at     = Transcript.Events[place - 1].At;

                    var events = Transcript.Events.Take(place).
                                     Concat([
                                         new TranscriptEvent(0, at, Party.Product, 1, EventKinds.Message, new Dictionary<String, String> { { "valid", "true" }, { "type", "2" }, { "id", "v1" }, { "action", "DataTransfer" } }),
                                         new TranscriptEvent(0, at, Party.Bench,   1, EventKinds.Message, new Dictionary<String, String> { { "valid", "true" }, { "answers", "v1" } })
                                     ]).
                                     Concat(Transcript.Events.Skip(place)).
                                     Select((happened, i) => happened with { Number = i + 1 }).
                                     ToArray();

                    Assert.That(TransportMonitors.Judge(Requirement, Transcript with { Events = events }).Verdict,
                                Is.EqualTo(Expected),
                                $"with a vendor's message at place {place}");

                }

            });

        }

        #endregion

        #region AVerdictSurvivesTheFile(...)

        /// <summary>
        /// Written to a file and read back, a transcript is judged the same: whoever has the file can
        /// judge it again.
        /// </summary>
        [TestCaseSource(nameof(Cases))]
        public void AVerdictSurvivesTheFile(Requirement Requirement, Transcript Transcript, Verdict Expected)
        {

            var text = Transcript.ToText();
            var read = Transcript.Parse(text);

            Assert.Multiple(() => {
                Assert.That(read.ToText(),                                       Is.EqualTo(text));
                Assert.That(TransportMonitors.Judge(Requirement, read).Verdict,  Is.EqualTo(Expected));
            });

        }

        /// <summary>
        /// A transcript with an event missing is not read.
        /// </summary>
        [Test]
        public void ATranscriptWithAGapIsNotRead()
        {

            var lines = Of("client", "wss", "invalid-utf8", End, Control).ToText().Split('\n').ToList();

            lines.RemoveAt(2);

            Assert.That(() => Transcript.Parse(String.Join('\n', lines)), Throws.InstanceOf<FormatException>());

        }

        #endregion


        #region WithoutAControl_NothingIsProven() / ...

        /// <summary>
        /// A product that never connects breaks no rule, and passes none.
        /// </summary>
        [Test]
        public void WithoutAControl_NothingIsProven()
        {
            Assert.Multiple(() => {
                foreach (var requirement in CatalogueTests.Catalogue.Requirements)
                {

                    var @case = requirement.Cases.FirstOrDefault() ?? "invalid-utf8";

                    Assert.That(TransportMonitors.Judge(requirement, Of(requirement.Roles[0], requirement.Transport, @case, End)).Verdict,
                                Is.EqualTo(Verdict.Inconclusive), $"{requirement}, never connected");

                    Assert.That(TransportMonitors.Judge(requirement, Of(requirement.Roles[0], requirement.Transport, @case, End, Control[..2])).Verdict,
                                Is.EqualTo(Verdict.Inconclusive), $"{requirement}, never answered");

                }
            });
        }

        /// <summary>
        /// Where the bench stopped watching before the time was up, nobody knows.
        /// </summary>
        [Test]
        public void WhereTheBenchLookedAwayTooEarly_NothingIsProven()

            => Assert.That(TransportMonitors.Judge(CatalogueTests.Catalogue["EVQI-NET-WS-02"],
                                                   Of("client", "wss", "invalid-utf8", 10, [.. Control, E(5.0, B, 1, EventKinds.Message, ("valid", "false"))])).Verdict,
                           Is.EqualTo(Verdict.Inconclusive));

        /// <summary>
        /// A fault of the bench is never one of the product, and never its merit.
        /// </summary>
        [Test]
        public void AFaultOfTheBenchIsAnError()

            => Assert.That(TransportMonitors.Judge(CatalogueTests.Catalogue["EVQI-NET-TLS-01"],
                                                   Of("client", "wss", "foreign-ca", End, [.. Control,
                                                                                           E(5.0, B, 2, EventKinds.ServerIdentity, ("genuine", "false")),
                                                                                           E(5.1, P, 2, EventKinds.Ended),
                                                                                           E(5.2, B, 2, EventKinds.BenchError, ("what", "..."))])).Verdict,
                           Is.EqualTo(Verdict.Error));

        [Test]
        public void ARequirementOfAnotherRoleOrTransportDoesNotApply()
        {
            Assert.Multiple(() => {
                Assert.That(TransportMonitors.Judge(CatalogueTests.Catalogue["EVQI-NET-TLS-01"], Of("server", "wss", "foreign-ca",   End, Control)).Verdict, Is.EqualTo(Verdict.NotApplicable));
                Assert.That(TransportMonitors.Judge(CatalogueTests.Catalogue["EVQI-NET-WS-02"],  Of("client", "ssh", "invalid-utf8", End, Control)).Verdict, Is.EqualTo(Verdict.NotApplicable));
                Assert.That(TransportMonitors.Judge(CatalogueTests.Catalogue["EVQI-NET-WS-02"],  Of("client", "wss", "wrong-name",   End, Control)).Verdict, Is.EqualTo(Verdict.NotApplicable));
            });
        }

        #endregion

    }

}
