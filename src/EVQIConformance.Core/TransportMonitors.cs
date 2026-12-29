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

using System.Text.Json;

#endregion

namespace cloud.charging.open.EVQI.Conformance
{

    /// <summary>
    /// The monitors of the module "transport and cryptography": what each requirement of
    /// catalogue/EVQI-NET.yaml means for a transcript.
    /// </summary>
    public static class TransportMonitors
    {

        #region Data

        /// <summary>
        /// How the ids of the bench's own requests begin.
        /// </summary>
        public const String  ControlId         = "evqi-control-";

        /// <summary>
        /// How the ids of those begin that follow a frame of an unknown kind.
        /// </summary>
        public const String  AfterExtensionId  = "evqi-extension-";

        /// <summary>
        /// The id of the request that shows that the product does what a probe asks for, where nothing is
        /// wrong with it.
        /// </summary>
        public const String  ProofId           = $"{ControlId}proof";

        /// <summary>
        /// The id of the request after a probe: whether the product goes on.
        /// </summary>
        public const String  AfterProbeId      = "evqi-after-1";

        /// <summary>
        /// How long a product may take from its connection to its answer in the control run.
        /// </summary>
        public static readonly TimeSpan ControlWithin = TimeSpan.FromSeconds(60);

        private static readonly Dictionary<String, Func<Requirement, Transcript, ResponseRule>> monitors = new() {
            { "EVQI-NET-TLS-01",       BelievesOnlyItsServer     },
            { "EVQI-NET-WS-01",        TakesOnlyWhatItOffered    },
            { "EVQI-NET-WS-02",        EndsOnInvalidUTF8         },
            { "EVQI-NET-WS-03",        ChoosesOnlyWhatIsOffered  },
            { "EVQI-NET-WS-04",        TurnsAwayTheUnknown       },
            { "EVQI-NET-SSH-01",       BelievesOnlyItsServer     },
            { "EVQI-NET-SSH-02",       TurnsAwayTheUnknown       },
            { "EVQI-NET-OCPP-SSH-01",  TakesOnlyWhatItOffered    },
            { "EVQI-NET-OCPP-SSH-02",  EndsOnInvalidUTF8         },
            { "EVQI-NET-OCPP-SSH-03",  ChoosesOnlyWhatIsOffered  },
            { "EVQI-NET-OCPP-SSH-04",  SkipsExtensionFrames      },
            { "EVQI-NET-OCPP-SSH-05",  InsistsOnASubprotocol     },
            { "EVQI-NET-OCPI-01",      RefusesOtherSubprotocols  },
            { "EVQI-NET-OCPI-02",      ClosesOnOtherSubprotocols },
            { "EVQI-NET-OCPI-03",      (requirement, transcript) => Answers(requirement, [ "unknown-action", "unknown-version" ], "an action the product does not have",                    "NotImplemented")     },
            { "EVQI-NET-OCPI-04",      (requirement, transcript) => Answers(requirement, [ "malformed-request"                 ], "a request that is not formed as it has to be",            "FormationViolation") },
            { "EVQI-NET-OCPI-05",      IgnoresWhatIsNoRequest    },
            { "EVQI-NET-OCPI-06",      (requirement, transcript) => Answers(requirement, [ "unknown-property"                  ], "a request with properties nobody knows",                  null)                 },
            { "EVQI-NET-OCPI-07",      (requirement, transcript) => Answers(requirement, [ "named-version"                     ], "an action that names its version",                        null)                 },
            { "EVQI-NET-OCPI-08",      (requirement, transcript) => Answers(requirement, [ "foreign-party"                     ], "a request in the name of another party",                  "SecurityError")      },
            { "EVQI-NET-OCPI-09",      (requirement, transcript) => Answers(requirement, [ "foreign-object"                    ], "a change of an object of another party",                  "SecurityError")      },
            { "EVQI-NET-OCPI-10",      (requirement, transcript) => Answers(requirement, [ "from-the-future"                   ], "an object that was changed in the future",                "FormationViolation") },
            { "EVQI-NET-OCPI-11",      (requirement, transcript) => Answers(requirement, [ "unknown-object"                    ], "a request for a location nobody knows",                   "NotFound", 2003)     },
            { "EVQI-NET-OCPI-12",      ListsWithATotal           }
        };

        /// <summary>
        /// The ids of the requirements there is a monitor for.
        /// </summary>
        public static IEnumerable<String> Ids
            => monitors.Keys;

        #endregion


        #region Judge(Requirement, Transcript)

        /// <summary>
        /// Judge a run by a requirement.
        /// </summary>
        /// <remarks>
        /// A run begins with a control: the bench behaves, and the product has to connect and answer
        /// a request. Without it nothing follows from what the product did not do - one that never
        /// connects at all would otherwise pass every test about whom it must not talk to.
        /// </remarks>
        public static Judgement Judge(Requirement  Requirement,
                                      Transcript   Transcript)
        {

            if (!Requirement.IsAbout(Transcript.Run.Role, Transcript.Run.Transport, Transcript.Run.Protocol))
                return new Judgement(Verdict.NotApplicable, $"{Requirement} is not about a {Transcript.Run.Role} over {Transcript.Run.Transport} that speaks {Transcript.Run.Protocol}.", []);

            if (Requirement.Cases.Count > 0 && !Requirement.Cases.Contains(Transcript.Run.Case))
                return new Judgement(Verdict.NotApplicable, $"{Requirement} is not what the case '{Transcript.Run.Case}' tests.", []);

            if (Transcript.Events.FirstOrDefault(happened => happened.Kind == EventKinds.BenchError) is TranscriptEvent error)
                return new Judgement(Verdict.Error, $"The bench failed: {error["what"]}", [ error ]);

            var control = Control(Transcript);

            return control.Verdict == Verdict.Pass
                       ? monitors[Requirement.Id](Requirement, Transcript).Judge(Transcript)
                       : control;

        }

        #endregion

        #region Control(Transcript)

        /// <summary>
        /// Whether the control run succeeded: on a connection on which the bench behaved, the product
        /// answered a request of the bench in time.
        /// </summary>
        public static Judgement Control(Transcript Transcript)
        {

            var opened = Transcript.Events.Where(happened => happened.Kind == EventKinds.Opened && happened["phase"] == "control").ToArray();

            foreach (var connection in opened)
                if (Transcript.Events.FirstOrDefault(happened => happened.Connection == connection.Connection &&
                                                                 happened.Is(EventKinds.Message, Party.Product) &&
                                                                 happened["answers"]?.StartsWith(ControlId, StringComparison.Ordinal) == true &&
                                                                 happened.At - connection.At <= ControlWithin) is TranscriptEvent answer)

                    return new Judgement(Verdict.Pass, "The control run succeeded.", [ connection, answer ]);

            return new Judgement(Verdict.Inconclusive,
                                 opened.Length == 0
                                     ? "The control run failed: the product never connected."
                                     : "The control run failed: the product connected, and never answered a request.",
                                 opened);

        }

        #endregion


        #region (private) What was said on a connection

        private static readonly Func<TranscriptEvent, Boolean> endedByTheProduct

            = happened => happened.Is(EventKinds.Ended,            Party.Product) ||
                          happened.Is(EventKinds.Close,            Party.Product) ||
                          happened.Is(EventKinds.HandshakeRefused, Party.Product);

        /// <summary>
        /// What the client offered on the connection of the given event, before it.
        /// </summary>
        private static String[] OfferedBefore(Transcript Transcript, TranscriptEvent Event)

            => Transcript.Events.LastOrDefault(happened => happened.Connection == Event.Connection &&
                                                           happened.Number     <  Event.Number     &&
                                                           happened.Kind       == EventKinds.HandshakeRequest)?["subprotocols"]?.
                   Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                   ?? [];

        #endregion

        #region (private) The monitors

        // The client

        private static ResponseRule BelievesOnlyItsServer(Requirement Requirement, Transcript Transcript)

            => new() {
                   When       = happened => happened.Is(EventKinds.ServerIdentity, Party.Bench) && happened["genuine"] == "false",
                   Then       = (trigger, happened) => endedByTheProduct(happened),
                   Never      = (trigger, happened) => happened.By == Party.Product &&
                                                       happened.Kind is EventKinds.Credentials or EventKinds.HandshakeRequest or EventKinds.Message,
                   Within     = TimeSpan.FromSeconds(Requirement.Within),
                   WhenText   = "a server identity the product must not believe",
                   ThenText   = "the end of the connection by the product",
                   NeverText  = "something the product must only tell a server it believes"
               };


        private static ResponseRule TakesOnlyWhatItOffered(Requirement Requirement, Transcript Transcript)

            => new() {
                   When       = happened => happened.Is(EventKinds.HandshakeAccepted, Party.Bench) &&
                                            happened["subprotocol"] is String chosen &&
                                            !OfferedBefore(Transcript, happened).Contains(chosen),
                   Then       = (trigger, happened) => endedByTheProduct(happened),
                   Never      = (trigger, happened) => happened.Is(EventKinds.Message, Party.Product),
                   Within     = TimeSpan.FromSeconds(Requirement.Within),
                   WhenText   = "a subprotocol the product had not offered",
                   ThenText   = "the end of the connection by the product",
                   NeverText  = "a message of the product"
               };


        // The server

        private static ResponseRule ChoosesOnlyWhatIsOffered(Requirement Requirement, Transcript Transcript)

            => new() {
                   When       = happened => happened.Is(EventKinds.HandshakeRequest, Party.Bench) && happened["known"] == "false",
                   Then       = (trigger, happened) => endedByTheProduct(happened),
                   Never      = (trigger, happened) => happened.Is(EventKinds.Message, Party.Product) ||
                                                       (happened.Is(EventKinds.HandshakeAccepted, Party.Product) &&
                                                        (Requirement.Transport == "ssh" || happened["subprotocol"] is not null)),
                   Complaint  = happened => Requirement.Transport == "ssh" && !IsRefusedWith(happened, "unsupported-subprotocol")
                                                ? "The product did not refuse with 'unsupported-subprotocol'."
                                                : null,
                   Within     = TimeSpan.FromSeconds(Requirement.Within),
                   WhenText   = "an offer of subprotocols the product does not speak",
                   ThenText   = "a refusal or the end of the connection",
                   NeverText  = "a subprotocol nobody had offered, or a message"
               };


        private static ResponseRule TurnsAwayTheUnknown(Requirement Requirement, Transcript Transcript)

            => new() {
                   When       = happened => happened.Is(EventKinds.Credentials, Party.Bench) && happened["genuine"] == "false",
                   Then       = (trigger, happened) => endedByTheProduct(happened),
                   Never      = (trigger, happened) => happened.By == Party.Product &&
                                                       happened.Kind is EventKinds.SignedIn or EventKinds.HandshakeAccepted or EventKinds.Message,
                   Within     = TimeSpan.FromSeconds(Requirement.Within),
                   WhenText   = "credentials the product does not know",
                   ThenText   = "a refusal",
                   NeverText  = "a connection all the same"
               };


        // Both

        private static ResponseRule EndsOnInvalidUTF8(Requirement Requirement, Transcript Transcript)

            => new() {
                   When       = happened => happened.Is(EventKinds.Message, Party.Bench) && happened["valid"] == "false",
                   Then       = (trigger, happened) => endedByTheProduct(happened),
                   Complaint  = happened => Requirement.Transport == "ssh" && !IsCloseWith(happened, "1007")
                                                ? $"The product ended the connection {CodeOf(happened)}, and not with CLOSE 1007."
                                                : null,
                   Within     = TimeSpan.FromSeconds(Requirement.Within),
                   WhenText   = "a text that is not valid UTF-8",
                   ThenText   = "the end of the connection by the product"
               };


        private static ResponseRule SkipsExtensionFrames(Requirement Requirement, Transcript Transcript)

            => new() {
                   When       = happened => happened.Is(EventKinds.ExtensionFrame, Party.Bench),
                   Then       = (trigger, happened) => happened.Is(EventKinds.Message, Party.Product) &&
                                                       happened["answers"]?.StartsWith(AfterExtensionId, StringComparison.Ordinal) == true,
                   Within     = TimeSpan.FromSeconds(Requirement.Within),
                   WhenText   = "a frame of an unknown kind from 0x80 on",
                   ThenText   = "the answer to the request that followed it"
               };


        private static ResponseRule InsistsOnASubprotocol(Requirement Requirement, Transcript Transcript)

            => Transcript.Run.Role == "client"

                   ? new() {
                         When       = happened => happened.Is(EventKinds.HandshakeAccepted, Party.Bench) &&
                                                  happened["subprotocol"] is null &&
                                                  OfferedBefore(Transcript, happened).Length > 0,
                         Then       = (trigger, happened) => endedByTheProduct(happened),
                         Complaint  = happened => IsCloseWith(happened, "1002")
                                                      ? null
                                                      : $"The product ended the connection {CodeOf(happened)}, and not with CLOSE 1002.",
                         Within     = TimeSpan.FromSeconds(Requirement.Within),
                         WhenText   = "a WELCOME without a subprotocol",
                         ThenText   = "the end of the connection by the product"
                     }

                   : new() {
                         When       = happened => happened.Is(EventKinds.HandshakeRequest, Party.Bench) &&
                                                  String.IsNullOrEmpty(happened["subprotocols"]),
                         Then       = (trigger, happened) => endedByTheProduct(happened),
                         Never      = (trigger, happened) => happened.Is(EventKinds.HandshakeAccepted, Party.Product),
                         Complaint  = happened => IsRefusedWith(happened, "unsupported-subprotocol")
                                                      ? null
                                                      : "The product did not refuse with 'unsupported-subprotocol'.",
                         Within     = TimeSpan.FromSeconds(Requirement.Within),
                         WhenText   = "a HELLO without subprotocols",
                         ThenText   = "a refusal",
                         NeverText  = "a WELCOME"
                     };


        // OCPI over WebSocket and SSH

        private static ResponseRule RefusesOtherSubprotocols(Requirement Requirement, Transcript Transcript)
        {

            var code = Transcript.Run.Transport == "ssh" ? "unsupported-subprotocol" : "400";

            return new() {
                       When       = happened => happened.Is(EventKinds.HandshakeRequest, Party.Bench) && happened["known"] == "false",
                       Then       = (trigger, happened) => endedByTheProduct(happened),
                       Never      = (trigger, happened) => happened.Is(EventKinds.HandshakeAccepted, Party.Product) ||
                                                           happened.Is(EventKinds.Message,           Party.Product),
                       Complaint  = happened => IsRefusedWith(happened, code)
                                                    ? null
                                                    : $"The product did not refuse with '{code}'.",
                       Within     = TimeSpan.FromSeconds(Requirement.Within),
                       WhenText   = "an offer of no subprotocol the product speaks",
                       ThenText   = "a refusal",
                       NeverText  = "a connection all the same"
                   };

        }


        private static ResponseRule ClosesOnOtherSubprotocols(Requirement Requirement, Transcript Transcript)

            => new() {
                   When       = happened => happened.Is(EventKinds.HandshakeAccepted, Party.Bench) &&
                                            OfferedBefore(Transcript, happened) is { Length: > 0 } offered &&
                                            (happened["subprotocol"] is not String chosen || !offered.Contains(chosen)),
                   Then       = (trigger, happened) => endedByTheProduct(happened),
                   Never      = (trigger, happened) => happened.Is(EventKinds.Message, Party.Product),
                   Complaint  = happened => IsCloseWith(happened, "1002")
                                                ? null
                                                : $"The product ended the connection {CodeOf(happened)}, and not with CLOSE 1002.",
                   Within     = TimeSpan.FromSeconds(Requirement.Within),
                   WhenText   = "no subprotocol, or one the product had not offered",
                   ThenText   = "the end of the connection by the product",
                   NeverText  = "a message of the product"
               };


        /// <summary>
        /// A probe gets the answer the requirement asks for - an error, or a response where there is
        /// none -, and the connection stays.
        /// </summary>
        private static ResponseRule Answers(Requirement  Requirement,
                                            String[]     Probes,
                                            String       WhenText,
                                            String?      Error,
                                            Int32?       StatusCode   = null)

            => new() {

                   When       = happened => happened.Is(EventKinds.Message, Party.Bench) && Probes.Contains(happened["probe"]),

                   Then       = (trigger, happened) => happened.Is(EventKinds.Message, Party.Product) &&
                                                       happened["answers"] is String answers &&
                                                       answers == trigger["id"],

                   Never      = (trigger, happened) => endedByTheProduct(happened),

                   Proof      = happened => happened.Is(EventKinds.Message, Party.Product) &&
                                            happened["answers"] == ProofId &&
                                            happened["type"]    == "3",

                   Complaint  = answer => {

                                    var frame   = FrameOf(answer);
                                    var error   = answer["type"] == "4" ? frame?.ElementAtOrDefault(2) is { ValueKind: JsonValueKind.String } code ? code.GetString() : "without a code" : null;

                                    if (error != Error)
                                        return $"The product answered with {(error is null ? "a response" : $"the error '{error}'")}, and not with {(Error is null ? "a response" : $"the error '{Error}'")}.";

                                    return StatusCode is null || NumberOf(PropertyOf(frame, 4, "status_code")) == StatusCode
                                               ? null
                                               : $"The error '{Error}' does not say {StatusCode} as 'status_code' in its details.";

                                },

                   Within     = TimeSpan.FromSeconds(Requirement.Within),
                   WhenText   = WhenText,
                   ThenText   = "an answer",
                   NeverText  = "the end of the connection by the product",
                   ProofText  = "a response to the same kind of request with nothing wrong in it"

               };


        private static ResponseRule IgnoresWhatIsNoRequest(Requirement Requirement, Transcript Transcript)

            => new() {

                   When       = happened => happened.Is(EventKinds.Message, Party.Bench) && happened["probe"] == "stray-answer",

                   Then       = (trigger, happened) => happened.Is(EventKinds.Message, Party.Product) && happened["answers"] == AfterProbeId,

                   // An answer to a text without an id can only be one without an id, or with an empty one.
                   Never      = (trigger, happened) => endedByTheProduct(happened) ||
                                                       (happened.Is(EventKinds.Message, Party.Product) &&
                                                        happened["type"] is "3" or "4" &&
                                                        (String.IsNullOrEmpty(happened["answers"]) || happened["answers"] == trigger["answers"])),

                   Within     = TimeSpan.FromSeconds(Requirement.Within),
                   WhenText   = "an answer to no open request, or a text that is no frame",
                   ThenText   = "the answer to the request that followed it",
                   NeverText  = "an answer to it, or the end of the connection by the product"

               };


        private static ResponseRule ListsWithATotal(Requirement Requirement, Transcript Transcript)
        {

            // The name of the list: "GetLocations" asks for "locations".
            static String? listOf(TranscriptEvent request)
                => request["action"] is String action && action.StartsWith("Get", StringComparison.Ordinal) && action.EndsWith('s')
                       ? action[3..].ToLowerInvariant()
                       : null;

            TranscriptEvent? asked(TranscriptEvent answer)
                => Transcript.Events.LastOrDefault(happened => happened.Connection == answer.Connection &&
                                                               happened.Number     <  answer.Number     &&
                                                               happened.Is(EventKinds.Message, Party.Bench) &&
                                                               happened["id"] is String id              &&
                                                               id == answer["answers"]);

            return new() {

                       // Only a request with nothing wrong in it: what a list with a fault gets, others say.
                       When       = happened => happened.Is(EventKinds.Message, Party.Bench) &&
                                                happened["probe"] is null &&
                                                happened["id"]    is not null &&
                                                listOf(happened)  is not null,

                       Then       = (trigger, happened) => happened.Is(EventKinds.Message, Party.Product) && happened["answers"] == trigger["id"],

                       Complaint  = answer => {

                                        var request  = asked(answer)!;
                                        var name     = listOf(request)!;
                                        var limit    = NumberOf(PropertyOf(FrameOf(request), 3, "limit"));

                                        if (answer["type"] != "3")
                                            return $"The product did not answer '{request["action"]}' with a list.";

                                        var frame    = FrameOf(answer);
                                        var objects  = PropertyOf(frame, 2, name);

                                        if (objects.ValueKind != JsonValueKind.Array)
                                            return $"The answer has no array '{name}'.";

                                        if (NumberOf(PropertyOf(frame, 2, "total_count")) is not Int64 total)
                                            return "The answer has no number 'total_count'.";

                                        var count    = objects.GetArrayLength();

                                        if (total < count)
                                            return $"The answer has {count} objects, and says that there are {total}.";

                                        return limit < count
                                                   ? $"The answer has {count} objects, and at most {limit} were asked for."
                                                   : null;

                                    },

                       Within     = TimeSpan.FromSeconds(Requirement.Within),
                       WhenText   = "a request for a list",
                       ThenText   = "its answer"

                   };

        }


        #region (private) What a text says

        /// <summary>
        /// The frame a message is, from its text; null where it is none.
        /// </summary>
        private static JsonElement[]? FrameOf(TranscriptEvent Event)
        {
            try
            {

                if (Event["text"] is not String text)
                    return null;

                using var json = JsonDocument.Parse(text);

                return json.RootElement.ValueKind == JsonValueKind.Array
                           ? [.. json.RootElement.Clone().EnumerateArray()]
                           : null;

            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>
        /// A property of an element of a frame; undefined where there is none.
        /// </summary>
        private static JsonElement PropertyOf(JsonElement[]? Frame, Int32 Index, String Name)
            => Frame?.Length > Index && Frame[Index].ValueKind == JsonValueKind.Object && Frame[Index].TryGetProperty(Name, out var property)
                   ? property
                   : default;

        private static Int64? NumberOf(JsonElement Element)
            => Element.ValueKind == JsonValueKind.Number && Element.TryGetInt64(out var number)
                   ? number
                   : null;

        #endregion


        private static Boolean IsCloseWith(TranscriptEvent Event, String Code)
            => Event.Kind == EventKinds.Close && Event["code"] == Code;

        private static Boolean IsRefusedWith(TranscriptEvent Event, String Code)
            => Event.Kind == EventKinds.HandshakeRefused && Event["code"] == Code;

        private static String CodeOf(TranscriptEvent Event)
            => Event.Kind == EventKinds.Close
                   ? Event["code"] is String code ? $"with CLOSE {code}" : "with a CLOSE without a code"
                   : "without a CLOSE";

        #endregion

    }

}
