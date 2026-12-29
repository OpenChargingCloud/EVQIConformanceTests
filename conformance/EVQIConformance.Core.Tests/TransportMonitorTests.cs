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

            => Of("ocpp", Role, Transport, Case, EndsAt, Events);

        private static Transcript Of(String Protocol, String Role, String Transport, String Case, Double EndsAt, params (Double At, Party By, Int32 Connection, String Kind, (String Name, String Value)[] Data)[] Events)

            => new (new RunInfo("a transcript written by hand", Role, Transport, Case, DateTimeOffset.UnixEpoch, Protocol),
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

        /// <summary>
        /// A transport and a protocol a requirement is about, where it is about several.
        /// </summary>
        private static String TransportOf(Requirement Requirement)
            => Requirement.Transport == "any" ? "wss"  : Requirement.Transport;

        private static String ProtocolOf(Requirement Requirement)
            => Requirement.Protocol  == "any" ? "ocpp" : Requirement.Protocol;

        #endregion

        #region (private) Cases()

        private static IEnumerable<TestCaseData> Cases()
        {

            static TestCaseData Case(String Name, String Id, Verdict Expected, String Role, String Case, params (Double, Party, Int32, String, (String, String)[])[] Probe)
            {
                var requirement = CatalogueTests.Catalogue[Id];
                return new TestCaseData(requirement, Of(ProtocolOf(requirement), Role, TransportOf(requirement), Case, End, [.. Control, .. Probe]), Expected).SetArgDisplayNames(Id, Role, Name);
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

            foreach (var ocpi in OCPICases())
                yield return ocpi;

        }

        #endregion

        #region (private) OCPICases()

        private static IEnumerable<TestCaseData> OCPICases()
        {

            static TestCaseData Case(String Name, String Id, Verdict Expected, String Role, String Transport, String Case, params (Double, Party, Int32, String, (String, String)[])[] Probe)
                => new TestCaseData(CatalogueTests.Catalogue[Id], Of("ocpi", Role, Transport, Case, End, [.. Control, .. Probe]), Expected).SetArgDisplayNames(Id, Role, Transport, Name);

            #region The subprotocol

            foreach (var (@case, offered) in new[] { ("unknown-subprotocol", "ocpi0.9"), ("no-subprotocol", "") })
            {

                var offer = E(5.0, B, 2, EventKinds.HandshakeRequest, ("subprotocols", offered), ("known", "false"));

                yield return Case($"{@case}: 400",                      "EVQI-NET-OCPI-01", Verdict.Pass, "server", "wss", @case, offer, E(5.1, P, 2, EventKinds.HandshakeRefused,  ("code", "400")));
                yield return Case($"{@case}: 404",                      "EVQI-NET-OCPI-01", Verdict.Fail, "server", "wss", @case, offer, E(5.1, P, 2, EventKinds.HandshakeRefused,  ("code", "404")));
                yield return Case($"{@case}: 101, and the end",         "EVQI-NET-OCPI-01", Verdict.Fail, "server", "wss", @case, offer, E(5.1, P, 2, EventKinds.HandshakeAccepted, ("code", "101")), E(5.2, P, 2, EventKinds.Close, ("code", "1002")));
                yield return Case($"{@case}: REFUSED",                  "EVQI-NET-OCPI-01", Verdict.Pass, "server", "ssh", @case, offer, E(5.1, P, 2, EventKinds.HandshakeRefused,  ("code", "unsupported-subprotocol")));
                yield return Case($"{@case}: REFUSED without a reason", "EVQI-NET-OCPI-01", Verdict.Fail, "server", "ssh", @case, offer, E(5.1, P, 2, EventKinds.HandshakeRefused,  ("code", "refused")));

            }

            foreach (var transport in new[] { "wss", "ssh" })
            {

                var asked   = E(5.0, P, 2, EventKinds.HandshakeRequest,  ("subprotocols", "ocpi2.3.0"));
                var other   = E(5.1, B, 2, EventKinds.HandshakeAccepted, ("subprotocol",  "ocpi"));
                var none    = E(5.1, B, 2, EventKinds.HandshakeAccepted);
                var right   = E(5.1, B, 2, EventKinds.HandshakeAccepted, ("subprotocol",  "ocpi2.3.0"));
                var close   = E(5.2, P, 2, EventKinds.Close,             ("code",         "1002"));

                yield return Case("another one: CLOSE 1002",  "EVQI-NET-OCPI-02", Verdict.Pass,         "client", transport, "unoffered-subprotocol", asked, other, close);
                yield return Case("none: CLOSE 1002",         "EVQI-NET-OCPI-02", Verdict.Pass,         "client", transport, "no-subprotocol",        asked, none,  close);
                yield return Case("hangs up without a word",  "EVQI-NET-OCPI-02", Verdict.Fail,         "client", transport, "unoffered-subprotocol", asked, other, E(5.2, P, 2, EventKinds.Ended));
                yield return Case("goes on",                  "EVQI-NET-OCPI-02", Verdict.Fail,         "client", transport, "no-subprotocol",        asked, none,  E(5.2, P, 2, EventKinds.Message), E(5.3, P, 2, EventKinds.Close, ("code", "1002")));
                yield return Case("just stays",               "EVQI-NET-OCPI-02", Verdict.Fail,         "client", transport, "no-subprotocol",        asked, none);
                yield return Case("the bench chose rightly",  "EVQI-NET-OCPI-02", Verdict.Inconclusive, "client", transport, "unoffered-subprotocol", asked, right, E(5.2, P, 2, EventKinds.Message));

            }

            #endregion

            #region The messages

            static (Double, Party, Int32, String, (String, String)[]) Response(String To)
                => E(5.2, P, 1, EventKinds.Message, ("type", "3"), ("answers", To), ("text", $$"""[3,"{{To}}",{}]"""));

            static (Double, Party, Int32, String, (String, String)[]) Error(String To, String Code, String Details = "{}")
                => E(5.2, P, 1, EventKinds.Message, ("type", "4"), ("answers", To), ("text", $$"""[4,"{{To}}","{{Code}}","",{{Details}}]"""));

            var proven = E(4.0, P, 1, EventKinds.Message, ("type", "3"), ("answers", "evqi-control-proof"), ("text", "[3,\"evqi-control-proof\",{}]"));

            foreach (var role in new[] { "client", "server" })
            {

                // Errors, and requests that are to be answered as any other

                foreach (var (id, @case, error) in new[] {
                                                       ("EVQI-NET-OCPI-03", "unknown-action",     "NotImplemented"),
                                                       ("EVQI-NET-OCPI-03", "unknown-version",    "NotImplemented"),
                                                       ("EVQI-NET-OCPI-04", "malformed-request",  "FormationViolation"),
                                                       ("EVQI-NET-OCPI-06", "unknown-property",   ""),
                                                       ("EVQI-NET-OCPI-07", "named-version",      ""),
                                                       ("EVQI-NET-OCPI-08", "foreign-party",      "SecurityError"),
                                                       ("EVQI-NET-OCPI-09", "foreign-object",     "SecurityError"),
                                                       ("EVQI-NET-OCPI-10", "from-the-future",    "FormationViolation")
                                                   })
                {

                    var probe = E(5.0, B, 1, EventKinds.Message, ("probe", @case), ("id", "p1"));
                    var right = error == "" ? Response("p1")               : Error("p1", error);
                    var wrong = error == "" ? Error("p1", "NotImplemented") : Response("p1");

                    yield return Case($"{@case}: right",                         id, Verdict.Pass,         role, "wss", @case, proven, probe, right);
                    yield return Case($"{@case}: wrong",                         id, Verdict.Fail,         role, "ssh", @case, proven, probe, wrong);
                    yield return Case($"{@case}: another error",                 id, Verdict.Fail,         role, "wss", @case, proven, probe, Error("p1", "InternalError"));
                    yield return Case($"{@case}: no answer",                     id, Verdict.Fail,         role, "wss", @case, proven, probe);
                    yield return Case($"{@case}: another one is answered",       id, Verdict.Fail,         role, "wss", @case, proven, probe, error == "" ? Response("p2") : Error("p2", error));
                    yield return Case($"{@case}: right, and hangs up",           id, Verdict.Fail,         role, "wss", @case, proven, probe, right, E(5.3, P, 1, EventKinds.Ended));
                    yield return Case($"{@case}: one of two is right",           id, Verdict.Fail,         role, "wss", @case, proven, probe, right,
                                                                                                                     E(6.0, B, 1, EventKinds.Message, ("probe", @case), ("id", "p3")));
                    yield return Case($"{@case}: refuses the good one as well",  id, Verdict.Inconclusive, role, "wss", @case, E(4.0, P, 1, EventKinds.Message, ("type", "4"), ("answers", "evqi-control-proof")), probe, right);

                }

                var unknown = E(5.0, B, 1, EventKinds.Message, ("probe", "unknown-object"), ("id", "p1"));

                yield return Case("NotFound, 2003",         "EVQI-NET-OCPI-11", Verdict.Pass,         role, "wss", "unknown-object", proven, unknown, Error("p1", "NotFound", "{\"status_code\":2003}"));
                yield return Case("NotFound, 2004",         "EVQI-NET-OCPI-11", Verdict.Fail,         role, "wss", "unknown-object", proven, unknown, Error("p1", "NotFound", "{\"status_code\":2004}"));
                yield return Case("NotFound alone",         "EVQI-NET-OCPI-11", Verdict.Fail,         role, "wss", "unknown-object", proven, unknown, Error("p1", "NotFound"));
                yield return Case("an empty response",      "EVQI-NET-OCPI-11", Verdict.Fail,         role, "wss", "unknown-object", proven, unknown, Response("p1"));
                yield return Case("knows no location",      "EVQI-NET-OCPI-11", Verdict.Inconclusive, role, "wss", "unknown-object",         unknown, Error("p1", "NotFound", "{\"status_code\":2003}"));

                // What is no request

                var stray = E(5.0, B, 1, EventKinds.Message, ("probe", "stray-answer"), ("answers", "s1"));
                var noise = E(5.0, B, 1, EventKinds.Message, ("probe", "stray-answer"));

                yield return Case("ignored",                "EVQI-NET-OCPI-05", Verdict.Pass, role, "wss", "stray-answer", stray, noise, Response("evqi-after-1"));
                yield return Case("answered",               "EVQI-NET-OCPI-05", Verdict.Fail, role, "wss", "stray-answer", stray, Error("s1", "FormationViolation"), Response("evqi-after-1"));
                yield return Case("answered without an id", "EVQI-NET-OCPI-05", Verdict.Fail, role, "wss", "stray-answer", noise, E(5.1, P, 1, EventKinds.Message, ("type", "4"), ("text", "[4,null,\"FormationViolation\",\"\",{}]")), Response("evqi-after-1"));
                yield return Case("hangs up",               "EVQI-NET-OCPI-05", Verdict.Fail, role, "wss", "stray-answer", stray, E(5.1, P, 1, EventKinds.Close, ("code", "1002")));
                yield return Case("says nothing more",      "EVQI-NET-OCPI-05", Verdict.Fail, role, "wss", "stray-answer", stray);

                // Lists

                static (Double, Party, Int32, String, (String, String)[]) List(String Payload)
                    => E(5.2, P, 1, EventKinds.Message, ("type", "3"), ("answers", "l1"), ("text", $"[3,\"l1\",{Payload}]"));

                var list  = E(5.0, B, 1, EventKinds.Message, ("id", "l1"), ("action", "GetCDRs"), ("text", "[2,\"l1\",\"GetCDRs\",{\"limit\":1}]"));

                foreach (var (name, expected, payload) in new[] {
                                                              ("one of three",           Verdict.Pass, "{\"cdrs\":[{}],\"total_count\":3}"),
                                                              ("none",                   Verdict.Pass, "{\"cdrs\":[],\"total_count\":0}"),
                                                              ("something of a vendor",  Verdict.Pass, "{\"cdrs\":[],\"total_count\":0,\"nltnm_more\":true}"),
                                                              ("no total",               Verdict.Fail, "{\"cdrs\":[{}]}"),
                                                              ("a total as a text",      Verdict.Fail, "{\"cdrs\":[{}],\"total_count\":\"1\"}"),
                                                              ("a total too small",      Verdict.Fail, "{\"cdrs\":[{}],\"total_count\":0}"),
                                                              ("more than asked for",    Verdict.Fail, "{\"cdrs\":[{},{}],\"total_count\":2}"),
                                                              ("the data of HTTP",       Verdict.Fail, "{\"data\":[{}],\"total_count\":1}"),
                                                              ("no payload",             Verdict.Fail, "[]")
                                                          })
                    yield return Case(name,            "EVQI-NET-OCPI-12", expected,             role, "wss", "invalid-utf8", list, List(payload));

                yield return Case("an error",          "EVQI-NET-OCPI-12", Verdict.Fail,         role, "wss", "invalid-utf8", list, Error("l1", "InternalError"));
                yield return Case("never asked",       "EVQI-NET-OCPI-12", Verdict.Inconclusive, role, "wss", "invalid-utf8");

            }

            #endregion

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

        [Test]
        public void ATranscriptFromBeforeOCPI_IsOneOfOCPP()
        {

            var text = Of("client", "wss", "invalid-utf8", End, Control).ToText();

            Assert.That(text,                                                                              Does.Contain("\"protocol\":\"ocpp\","));
            Assert.That(Transcript.Parse(text.Replace("\"protocol\":\"ocpp\",", "")).Run.Protocol,         Is.EqualTo("ocpp"));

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

                    Assert.That(TransportMonitors.Judge(requirement, Of(ProtocolOf(requirement), requirement.Roles[0], TransportOf(requirement), @case, End)).Verdict,
                                Is.EqualTo(Verdict.Inconclusive), $"{requirement}, never connected");

                    Assert.That(TransportMonitors.Judge(requirement, Of(ProtocolOf(requirement), requirement.Roles[0], TransportOf(requirement), @case, End, Control[..2])).Verdict,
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
        public void ARequirementOfAnotherRoleTransportOrProtocolDoesNotApply()
        {
            Assert.Multiple(() => {
                Assert.That(TransportMonitors.Judge(CatalogueTests.Catalogue["EVQI-NET-TLS-01"], Of("server", "wss", "foreign-ca",   End, Control)).Verdict, Is.EqualTo(Verdict.NotApplicable));
                Assert.That(TransportMonitors.Judge(CatalogueTests.Catalogue["EVQI-NET-WS-02"],  Of("client", "ssh", "invalid-utf8", End, Control)).Verdict, Is.EqualTo(Verdict.NotApplicable));
                Assert.That(TransportMonitors.Judge(CatalogueTests.Catalogue["EVQI-NET-WS-02"],  Of("client", "wss", "wrong-name",   End, Control)).Verdict, Is.EqualTo(Verdict.NotApplicable));

                // OCPI has rules of its own for the subprotocol, and OCPP none for the messages of OCPI.
                Assert.That(TransportMonitors.Judge(CatalogueTests.Catalogue["EVQI-NET-OCPP-SSH-05"], Of("ocpi", "server", "ssh", "no-subprotocol", End, Control)).Verdict, Is.EqualTo(Verdict.NotApplicable));
                Assert.That(TransportMonitors.Judge(CatalogueTests.Catalogue["EVQI-NET-OCPI-12"],     Of("ocpp", "server", "ssh", "no-subprotocol", End, Control)).Verdict, Is.EqualTo(Verdict.NotApplicable));

            });
        }

        #endregion

    }

}
