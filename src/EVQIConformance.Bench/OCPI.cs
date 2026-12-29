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
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

#endregion

namespace cloud.charging.open.EVQI.Conformance.Bench
{

    /// <summary>
    /// A party of OCPI.
    /// </summary>
    /// <param name="IsCPO">Whether it is a CPO; otherwise it is an EMSP.</param>
    public sealed record OCPIParty(String CountryCode, String PartyId, Boolean IsCPO)
    {

        /// <summary>
        /// Whether these two are the names of this party.
        /// </summary>
        public Boolean Is(JsonNode? CountryCode, JsonNode? PartyId)
            => OCPI.TextOf(CountryCode) == this.CountryCode &&
               OCPI.TextOf(PartyId)     == this.PartyId;

    }


    /// <summary>
    /// OCPI 2.3.0 as messages, as "OCPI over WebSocket and SSH" describes it, between a CPO and an EMSP:
    /// the bench is one of them, and the product the other.
    /// </summary>
    /// <remarks>
    /// Everything here is JSON. The bench keeps what it is sent, and answers as the paper asks for;
    /// what it does not have, such as the commands, gets a NotImplemented.
    /// </remarks>
    /// <param name="Bench">Who the bench is.</param>
    /// <param name="Product">Who the product is.</param>
    public partial class OCPI(OCPIParty  Bench,
                              OCPIParty  Product) : BenchProtocol
    {

        #region Data

        /// <summary>The version of OCPI, as the names of actions have it.</summary>
        public const String Version = "2.3.0";

        /// <summary>How the ids of the requests begin that something is special about.</summary>
        public const String ProbeId = "evqi-probe-";

        /// <summary>
        /// How long the bench waits for an answer to a probe: longer than any requirement gives the
        /// product, or nobody could say that there was none.
        /// </summary>
        public static TimeSpan ToAnswerAProbe { get; set; } = TimeSpan.FromSeconds(31);

        /// <summary>
        /// The cases about messages. They are the same for every role and transport.
        /// </summary>
        public static readonly String[] MessageCases = [
            "unknown-action", "unknown-version", "malformed-request", "stray-answer",   "unknown-property",
            "named-version",  "foreign-party",   "foreign-object",    "from-the-future", "unknown-object"
        ];

        private readonly Lock                                                                                writing  = new ();
        private readonly Dictionary<(String Kind, String CountryCode, String PartyId, String Id), JsonObject>  stored   = [];

        public override String    Name            => "ocpi";
        public override String[]  Speaks          => [ "ocpi2.3.0", "ocpi" ];
        public override String    AlsoExists      => "ocpi2.2.1";
        public override String[]  NobodySpeaks    => [ "ocpi0.9", "evqi-unknown.example.org" ];
        public override String    Subsystem       => "ocpi@open.charging.cloud";

        /// <summary>
        /// Everybody is asked for a list of its own objects.
        /// </summary>
        public override String    HarmlessAction  => Product.IsCPO ? "GetLocations" : "GetTokens";

        #endregion


        #region Exercise(Session, AsAClient, ToAnswer)

        public override async Task<Boolean> Exercise(BenchSession Session, Boolean AsAClient, TimeSpan ToAnswer)
        {

            if (!await Session.Ask($"{TransportMonitors.ControlId}1", HarmlessAction, new JsonObject { ["limit"] = 10 }, ToAnswer))
                return false;

            if (await Session.SendExtension(0x80))
                await Session.Ask($"{TransportMonitors.AfterExtensionId}1", HarmlessAction, new JsonObject { ["limit"] = 10 }, ToAnswer);

            return !Session.Over.IsCompleted;

        }

        #endregion

        #region Probe(Session, Case)

        /// <summary>
        /// One of the <see cref="MessageCases"/>: first a request of the same kind with nothing wrong in
        /// it, then what the case is about, and then one more request, to see whether the product goes on.
        /// </summary>
        public async Task Probe(BenchSession Session, String Case)
        {

            var probes = 0;

            Task<TranscriptEvent?> Proof(String Action, JsonObject Payload)
                => Session.Request(TransportMonitors.ProofId, Action, Payload, null, ToAnswerAProbe);

            Task<TranscriptEvent?> Ask(String Action, JsonNode? Payload)
                => Session.Request($"{ProbeId}{++probes}", Action, Payload, Case, ToAnswerAProbe);

            static JsonObject Few()
                => new () { ["limit"] = 10 };

            var put = Bench.IsCPO ? "PutLocation" : "PutToken";
            var now = DateTimeOffset.UtcNow;

            switch (Case)
            {

                case "unknown-action":
                    await Proof(HarmlessAction,             Few());
                    await Ask  ("GetUnicorns",              new JsonObject());
                    await Ask  ("org.evqi.GetUnicorns",     new JsonObject());
                    break;

                case "unknown-version":
                    await Proof(HarmlessAction,             Few());
                    await Ask  ($"{HarmlessAction}.v9.9.9", Few());
                    break;

                case "malformed-request":
                    await Proof(HarmlessAction,             Few());
                    await Ask  (HarmlessAction,             null);
                    await Ask  (HarmlessAction,             new JsonArray());
                    break;

                case "stray-answer":
                    await Proof(HarmlessAction,             Few());
                    await Session.Say(new JsonArray (3, "evqi-stray-1", new JsonObject()),                       Case, "evqi-stray-1");
                    await Session.Say(new JsonArray (4, "evqi-stray-2", "InternalError", "", new JsonObject()),  Case, "evqi-stray-2");
                    await Session.Say(new JsonObject { ["evqi"] = "This is no frame." },                         Case, null);
                    break;

                case "unknown-property":
                    await Proof(HarmlessAction,             Few());
                    await Ask  (HarmlessAction,             new JsonObject { ["limit"] = 10, ["evqi_colour"] = "blue", ["evqi_more"] = new JsonObject { ["of"] = new JsonArray("this", 1, true) } });
                    break;

                case "named-version":
                    await Proof(HarmlessAction,                      Few());
                    await Ask  ($"{HarmlessAction}.v{Version}",      Few());
                    await Ask  ($"ocpi.{HarmlessAction}.v{Version}", Few());
                    break;

                case "foreign-party":
                    await Proof(HarmlessAction,             new JsonObject { ["limit"] = 10, ["from_country_code"] = Bench.CountryCode, ["from_party_id"] = Bench.PartyId   });
                    await Ask  (HarmlessAction,             new JsonObject { ["limit"] = 10, ["from_country_code"] = Bench.CountryCode, ["from_party_id"] = SomebodyElse    });
                    break;

                case "foreign-object":
                    await Proof(put,                        ObjectOf(Bench.PartyId, "EVQI-1", now));
                    await Ask  (put,                        ObjectOf(SomebodyElse,  "EVQI-2", now));
                    break;

                case "from-the-future":
                    await Proof(put,                        ObjectOf(Bench.PartyId, "EVQI-1", now));
                    await Ask  (put,                        ObjectOf(Bench.PartyId, "EVQI-2", now + TimeSpan.FromMinutes(10)));
                    break;

                case "unknown-object":
                    await AskForLocations(Session, Proof, Ask);
                    break;

                default:
                    throw new ArgumentException($"There is no case '{Case}' about the messages of OCPI.", nameof(Case));

            }

            if (!Session.Over.IsCompleted)
                await Session.Request(TransportMonitors.AfterProbeId, HarmlessAction, Few(), null, ToAnswerAProbe);

        }

        /// <summary>
        /// Ask for a location that is known, and for one that is not: a CPO for one of its own, and an
        /// EMSP for the copy of one it was sent before.
        /// </summary>
        private async Task AskForLocations(BenchSession                                       Session,
                                           Func<String, JsonObject, Task<TranscriptEvent?>>  Proof,
                                           Func<String, JsonNode?,  Task<TranscriptEvent?>>  Ask)
        {

            static JsonObject location(String Id, String CountryCode, String PartyId)
                => new () { ["country_code"] = CountryCode, ["party_id"] = PartyId, ["location_id"] = Id };

            if (Bench.IsCPO)
            {
                await Session.Request($"{TransportMonitors.ControlId}location", "PutLocation", ObjectOf(Bench.PartyId, "EVQI-1", DateTimeOffset.UtcNow), null, ToAnswerAProbe);
                await Proof("GetLocation", location("EVQI-1", Bench.CountryCode, Bench.PartyId));
            }

            else if (await Session.Request($"{TransportMonitors.ControlId}location", "GetLocations", new JsonObject { ["limit"] = 1 }, null, ToAnswerAProbe) is TranscriptEvent answer &&
                     ((Parsed(answer["text"]) as JsonArray)?.ElementAtOrDefault(2) as JsonObject)?["locations"] is JsonArray { Count: > 0 } locations &&
                     locations[0] is JsonObject known)
            {
                await Proof("GetLocation", location(TextOf(known["id"]) ?? "", TextOf(known["country_code"]) ?? "", TextOf(known["party_id"]) ?? ""));
            }

            var cpo = Bench.IsCPO ? Bench : Product;

            await Ask("GetLocation", location("EVQI-NOWHERE", cpo.CountryCode, cpo.PartyId));

        }

        #endregion

        #region SomebodyElse / (private) ObjectOf(PartyId, Id, LastUpdated)

        /// <summary>
        /// The party id of somebody else, of the same country and role as the bench. Whoever connects a
        /// product makes this a partner of it as well: one it does not know, it would refuse for that
        /// reason alone, and nobody would learn whether it tells its partners apart.
        /// </summary>
        public const String SomebodyElse = "XEV";

        /// <summary>
        /// What the bench has to tell: a location where it is the CPO, a token where it is the EMSP.
        /// </summary>
        private JsonObject ObjectOf(String PartyId, String Id, DateTimeOffset LastUpdated)

            => Bench.IsCPO

                   ? new () {
                         ["country_code"]  = Bench.CountryCode,
                         ["party_id"]      = PartyId,
                         ["id"]            = Id,
                         ["publish"]       = true,
                         ["name"]          = "A location of the test bench",
                         ["address"]       = "Biberweg 18",
                         ["city"]          = "Jena",
                         ["postal_code"]   = "07749",
                         ["country"]       = "DEU",
                         ["coordinates"]   = new JsonObject { ["latitude"] = "50.927054", ["longitude"] = "11.589237" },
                         ["time_zone"]     = "Europe/Berlin",
                         ["last_updated"]  = Written(LastUpdated)
                     }

                   : new () {
                         ["country_code"]  = Bench.CountryCode,
                         ["party_id"]      = PartyId,
                         ["uid"]           = Id,
                         ["type"]          = "RFID",
                         ["contract_id"]   = $"{Bench.CountryCode}-{PartyId}-C{Id}",
                         ["issuer"]        = "EVQI test bench",
                         ["valid"]         = true,
                         ["whitelist"]     = "ALLOWED",
                         ["last_updated"]  = Written(LastUpdated)
                     };

        #endregion


        #region AnswerTo(Message)

        // The version first, as it has dots itself; then what is before the last dot of the rest is the namespace.
        [GeneratedRegex(@"^(?:(?<namespace>.+?)\.)??(?<action>[^.]+)(?:\.v(?<version>\d+(?:\.\d+)*))?$")]
        private static partial Regex ActionName();

        [GeneratedRegex(@"^(?<verb>Get|Put|Patch|Delete|Post)(?<kind>Location|EVSE|Connector|Session|CDR|Tariff|Token)(?<list>s?)$")]
        private static partial Regex ObjectAction();

        /// <inheritdoc/>
        public override JsonArray? AnswerTo(JsonNode? Message)
        {

            // Not a request, or one whose id cannot be read: ignored.
            if (Message is not JsonArray { Count: > 1 } frame           ||
                frame[0] is not JsonValue first                         ||
                !first.TryGetValue<Int32>(out var type) || type != 2    ||
                TextOf(frame[1]) is not { Length: > 0 } id)
            {
                return null;
            }

            JsonArray error(String Code, String Description, JsonObject? Details = null)
                => new (4, id, Code, Description, Details ?? []);

            if (frame.Count != 4 || TextOf(frame[2]) is not String action || frame[3] is not JsonObject payload)
                return error("FormationViolation", "A request is [2, id, action, payload].");

            #region Which action it is, and whether the bench has it

            var name    = ActionName().  Match(action);
            var about   = ObjectAction().Match(name.Groups["action"].Value);
            var verb    = about.Groups["verb"].Value;
            var kind    = about.Groups["kind"].Value;
            var isList  = about.Groups["list"].Length > 0;

            // A token is the EMSP's, and everything else the CPO's: the bench is asked for lists of its
            // own, and told of the objects of the product.
            var benchs  = Bench.IsCPO != (kind == "Token");

            if (!about.Success                                                     ||
                (isList ? verb != "Get" || !benchs || kind is "EVSE" or "Connector"
                        : verb != "Get" && benchs)                                 ||
                name.Groups["namespace"] is { Success: true, Value: not "ocpi" })
            {
                return error("NotImplemented", "The test bench does not have this action.");
            }

            if (name.Groups["version"] is { Success: true, Value: not Version })
                return error("NotImplemented", "The test bench does not have this action in this version.", new JsonObject { ["versions"] = new JsonArray(Version) });

            #endregion

            if ((payload["from_country_code"] is not null || payload["from_party_id"] is not null) &&
                !Product.Is(payload["from_country_code"], payload["from_party_id"]))
            {
                return error("SecurityError", "This connection is not of that party.");
            }

            lock (writing)
            {

                if (isList)
                {

                    var all    = stored.Where(entry => entry.Key.Kind == kind && Bench.CountryCode == entry.Key.CountryCode && Bench.PartyId == entry.Key.PartyId).
                                        Select(entry => entry.Value).
                                        ToArray();

                    var offset = NumberOf(payload["offset"]) ?? 0;
                    var limit  = NumberOf(payload["limit"])  ?? all.Length;

                    return new JsonArray(3, id, new JsonObject {
                                                    [$"{kind.ToLowerInvariant()}s"]  = new JsonArray([.. all.Skip(offset).Take(limit).Select(found => found.DeepClone())]),
                                                    ["total_count"]                  = all.Length
                                                });

                }

                // An object has its id as "id", or a token as "uid"; a request about one as "location_id" and so on.
                var property = kind switch {
                                   "Token"                             => "token_uid",
                                   "EVSE" or "Connector" or "Location" => "location_id",
                                   _                                   => $"{kind.ToLowerInvariant()}_id"
                               };

                var key      = (Kind:         kind,
                                CountryCode:  TextOf(payload["country_code"]) ?? "",
                                PartyId:      TextOf(payload["party_id"])     ?? "",
                                Id:           TextOf(payload[property] ?? payload[kind == "Token" ? "uid" : "id"]) ?? "");

                if (verb == "Get")
                    return stored.TryGetValue(key, out var found)
                               ? new JsonArray(3, id, found.DeepClone())
                               : error("NotFound", "The test bench does not know this object.", new JsonObject { ["status_code"] = kind == "Token" ? 2004 : 2003 });

                if (!Product.Is(payload["country_code"], payload["party_id"]))
                    return error("SecurityError", "This object is not of the party of this connection.");

                var changed  = payload["patch"] ?? payload[kind.ToLowerInvariant()] ?? payload;

                if (DateTimeOffset.TryParse(TextOf((changed as JsonObject)?["last_updated"]), out var lastUpdated) &&
                    lastUpdated > DateTimeOffset.UtcNow + TimeSpan.FromMinutes(5))
                {
                    return error("FormationViolation", "This object was changed in the future.", new JsonObject { ["status_code"] = 2001 });
                }

                // Whole objects are kept; a part of one is only taken note of.
                if (verb is "Put" or "Post" && kind is not ("EVSE" or "Connector"))
                    stored[key] = (JsonObject) payload.DeepClone();

                else if (verb == "Delete")
                    stored.Remove(key);

                return new JsonArray(3, id, new JsonObject());

            }

        }

        #endregion

        #region Has(Id)

        /// <summary>
        /// Give the bench an object of its own, for a list that is not empty.
        /// </summary>
        public OCPI Has(String Id)
        {

            var mine = ObjectOf(Bench.PartyId, Id, DateTimeOffset.UtcNow);

            lock (writing)
                stored[(Bench.IsCPO ? "Location" : "Token", Bench.CountryCode, Bench.PartyId, Id)] = mine;

            return this;

        }

        #endregion


        #region (internal static) Reading JSON

        internal static String? TextOf(JsonNode? Node)
            => Node is JsonValue value && value.TryGetValue<String>(out var text)   ? text   : null;

        private static Int32? NumberOf(JsonNode? Node)
            => Node is JsonValue value && value.TryGetValue<Int32> (out var number) ? number : null;

        private static JsonNode? Parsed(String? Text)
        {
            try
            {
                return Text is not null ? JsonNode.Parse(Text) : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        #endregion

    }

}
