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

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

#endregion

namespace cloud.charging.open.EVQI.Conformance
{

    /// <summary>
    /// Who did what an event says.
    /// </summary>
    public enum Party
    {

        /// <summary>
        /// The test bench.
        /// </summary>
        Bench,

        /// <summary>
        /// The product under test.
        /// </summary>
        Product

    }


    /// <summary>
    /// The kinds of events of the transport module. A connection over a WebSocket and one over SSH
    /// are told in the same words, so that one monitor judges both.
    /// </summary>
    public static class EventKinds
    {

        /// <summary>The transport connection is there. "phase" says whether the bench behaves ("control") or not ("probe").</summary>
        public const String Opened                = "opened";

        /// <summary>The server showed its certificate or its host key. "genuine" says whether it is the one the client was told to trust.</summary>
        public const String ServerIdentity        = "server.identity";

        /// <summary>The client showed who it is. "genuine" says, where the bench is the client, whether the server knows these credentials. Never the secret itself.</summary>
        public const String Credentials           = "credentials";

        /// <summary>The server took the credentials: over SSH the login succeeded. Over a WebSocket this is part of the handshake.</summary>
        public const String SignedIn              = "signed-in";

        /// <summary>The client sent its handshake request: the HTTP request, or the HELLO.</summary>
        public const String HandshakeRequest      = "handshake.request";

        /// <summary>The server agreed: the 101, or the WELCOME. "subprotocol" is left out where it chose none.</summary>
        public const String HandshakeAccepted     = "handshake.accepted";

        /// <summary>The server declined: an HTTP status, a REFUSED, or a login that failed.</summary>
        public const String HandshakeRefused      = "handshake.refused";

        /// <summary>
        /// A message. "encoding" is "text" or "binary", "valid" says whether a text is UTF-8. "probe" is
        /// there where the bench sends it to see what the product does with it, and names what is
        /// special about it.
        /// </summary>
        public const String Message               = "message";

        /// <summary>A frame of a kind kept for extensions, over SSH.</summary>
        public const String ExtensionFrame        = "frame.extension";

        /// <summary>A close frame, with its "code" where it has one.</summary>
        public const String Close                 = "close";

        /// <summary>The connection is over, and who ended it.</summary>
        public const String Ended                 = "ended";

        /// <summary>Something went wrong in the bench itself: no verdict can rest on this run.</summary>
        public const String BenchError            = "bench.error";

    }


    /// <summary>
    /// One thing that happened.
    /// </summary>
    /// <param name="Number">Its place in the transcript, from 1.</param>
    /// <param name="At">When, since the start of the run, on the monotonic clock of the bench.</param>
    /// <param name="By">Who did it.</param>
    /// <param name="Connection">The connection it happened on, from 1.</param>
    /// <param name="Kind">What it is, one of <see cref="EventKinds"/>.</param>
    /// <param name="Data">What there is to say about it.</param>
    public sealed record TranscriptEvent(Int64                                Number,
                                         TimeSpan                             At,
                                         Party                                By,
                                         Int32                                Connection,
                                         String                               Kind,
                                         IReadOnlyDictionary<String, String>  Data)
    {

        /// <summary>
        /// What the event says under the given name, or null.
        /// </summary>
        public String? this[String Name]
            => Data.TryGetValue(Name, out var value) ? value : null;

        /// <summary>
        /// Whether it is of the given kind and by the given party.
        /// </summary>
        public Boolean Is(String Kind, Party By)
            => this.Kind == Kind && this.By == By;

        public override String ToString()
            => String.Create(CultureInfo.InvariantCulture,
                             $"#{Number} {At.TotalSeconds:0.000}s c{Connection} {By} {Kind}{(Data.Count > 0 ? " { " + String.Join(", ", Data.Select(pair => $"{pair.Key}: {pair.Value}")) + " }" : "")}");

    }


    /// <summary>
    /// What a run was about.
    /// </summary>
    /// <param name="Product">The product under test, as its adapter calls it.</param>
    /// <param name="Role">Whether the product was the "client" or the "server".</param>
    /// <param name="Transport">"wss" or "ssh".</param>
    /// <param name="Case">What the bench did wrong in the probe.</param>
    /// <param name="StartedAt">When the run began, by the wall clock of the bench.</param>
    /// <param name="Protocol">What is spoken: "ocpp" or "ocpi".</param>
    public sealed record RunInfo(String          Product,
                                 String          Role,
                                 String          Transport,
                                 String          Case,
                                 DateTimeOffset  StartedAt,
                                 String          Protocol   = "ocpp");


    /// <summary>
    /// What was seen during one run, in order. A verdict rests on nothing else: judged again, by whom
    /// and wherever, the same transcript gives the same verdict.
    /// </summary>
    /// <param name="Run">What the run was about.</param>
    /// <param name="Events">What happened.</param>
    /// <param name="End">When the bench stopped watching, since the start of the run.</param>
    public sealed record Transcript(RunInfo                         Run,
                                    IReadOnlyList<TranscriptEvent>  Events,
                                    TimeSpan                        End)
    {

        /// <summary>
        /// The name and version of the format.
        /// </summary>
        public const String Format = "evqi-transcript/1";

        private static readonly JsonSerializerOptions json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private static String Micros(TimeSpan Time)
            => (Time.Ticks / TimeSpan.TicksPerMicrosecond).ToString(CultureInfo.InvariantCulture);

        private static TimeSpan Micros(JsonNode? Node)
            => TimeSpan.FromTicks(Node!.GetValue<Int64>() * TimeSpan.TicksPerMicrosecond);


        #region ToText()

        /// <summary>
        /// The transcript as text: one JSON object per line, first the run, then every event. Times are
        /// microseconds since the start of the run.
        /// </summary>
        public String ToText()
        {

            var text = new StringBuilder();

            text.Append(new JsonObject {
                            ["format"]     = Format,
                            ["product"]    = Run.Product,
                            ["role"]       = Run.Role,
                            ["transport"]  = Run.Transport,
                            ["protocol"]   = Run.Protocol,
                            ["case"]       = Run.Case,
                            ["startedAt"]  = Run.StartedAt.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", CultureInfo.InvariantCulture),
                            ["end"]        = JsonNode.Parse(Micros(End))
                        }.ToJsonString(json)).
                 Append('\n');

            foreach (var happened in Events)
            {

                var data = new JsonObject();

                foreach (var pair in happened.Data.OrderBy(pair => pair.Key, StringComparer.Ordinal))
                    data[pair.Key] = pair.Value;

                text.Append(new JsonObject {
                                ["n"]     = happened.Number,
                                ["at"]    = JsonNode.Parse(Micros(happened.At)),
                                ["by"]    = happened.By.ToString().ToLowerInvariant(),
                                ["c"]     = happened.Connection,
                                ["kind"]  = happened.Kind,
                                ["data"]  = data
                            }.ToJsonString(json)).
                     Append('\n');

            }

            return text.ToString();

        }

        #endregion

        #region (static) Parse(Text)

        /// <summary>
        /// Read a transcript back.
        /// </summary>
        public static Transcript Parse(String Text)
        {

            var lines   = Text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
            var header  = JsonNode.Parse(lines[0])!.AsObject();

            if (header["format"]?.GetValue<String>() != Format)
                throw new FormatException($"This is no transcript of the format '{Format}'.");

            var events  = lines.Skip(1).
                                Select(line => JsonNode.Parse(line)!.AsObject()).
                                Select(line => new TranscriptEvent(
                                                   line["n"]!.   GetValue<Int64>(),
                                                   Micros(line["at"]),
                                                   Enum.Parse<Party>(line["by"]!.GetValue<String>(), true),
                                                   line["c"]!.   GetValue<Int32>(),
                                                   line["kind"]!.GetValue<String>(),
                                                   line["data"]!.AsObject().ToDictionary(pair => pair.Key, pair => pair.Value!.GetValue<String>())
                                               )).
                                ToArray();

            for (var i = 0; i < events.Length; i++)
                if (events[i].Number != i + 1 || (i > 0 && events[i].At < events[i-1].At))
                    throw new FormatException($"Event {i + 1} is out of order: the transcript is not complete.");

            return new Transcript(
                       new RunInfo(
                           header["product"]!.  GetValue<String>(),
                           header["role"]!.     GetValue<String>(),
                           header["transport"]!.GetValue<String>(),
                           header["case"]!.     GetValue<String>(),
                           DateTimeOffset.Parse(header["startedAt"]!.GetValue<String>(), CultureInfo.InvariantCulture),

                           // The first transcripts do not say it: there was only OCPP.
                           header["protocol"]?. GetValue<String>() ?? "ocpp"

                       ),
                       events,
                       Micros(header["end"])
                   );

        }

        #endregion

    }

}
