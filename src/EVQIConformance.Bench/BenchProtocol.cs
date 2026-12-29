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
using System.Text.Json.Nodes;

#endregion

namespace cloud.charging.open.EVQI.Conformance.Bench
{

    /// <summary>
    /// What is spoken on a connection: its names in the handshake, what the bench asks a product, and
    /// how it answers one. The connection itself is the same for all of them.
    /// </summary>
    public abstract class BenchProtocol
    {

        /// <summary>"ocpp" or "ocpi", as in the catalogue.</summary>
        public abstract String    Name            { get; }

        /// <summary>The subprotocols the bench speaks, the preferred one first.</summary>
        public abstract String[]  Speaks          { get; }

        /// <summary>
        /// One more that exists, for the case that a client offers all of those the bench speaks: a
        /// client that only knows the names would take it.
        /// </summary>
        public abstract String    AlsoExists      { get; }

        /// <summary>Subprotocols no server speaks.</summary>
        public abstract String[]  NobodySpeaks    { get; }

        /// <summary>The subsystem it is spoken on over SSH.</summary>
        public abstract String    Subsystem       { get; }

        /// <summary>A request that changes nothing at the product.</summary>
        public abstract String    HarmlessAction  { get; }

        /// <summary>
        /// The control: requests the product has to answer; over SSH then a frame of an unknown kind,
        /// and another request.
        /// </summary>
        /// <param name="AsAClient">Whether the bench dialled.</param>
        /// <returns>Whether the product answered, and is still there.</returns>
        public abstract Task<Boolean> Exercise(BenchSession Session, Boolean AsAClient, TimeSpan ToAnswer);

        /// <summary>
        /// The answer to what came, or null where there is none to give.
        /// </summary>
        /// <param name="Message">What came, where it is JSON.</param>
        public abstract JsonArray? AnswerTo(JsonNode? Message);

        protected static String Written(DateTimeOffset Time)
            => Time.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);

    }


    /// <summary>
    /// OCPP 2.x between a charging station and a CSMS.
    /// </summary>
    public sealed class OCPP : BenchProtocol
    {

        public override String    Name            => "ocpp";
        public override String[]  Speaks          => [ "ocpp2.1", "ocpp2.0.1", "ocpp1.6" ];
        public override String    AlsoExists      => "ocpp1.5";
        public override String[]  NobodySpeaks    => [ "ocpp0.9", "evqi-unknown.example.org" ];
        public override String    Subsystem       => "ocpp@open.charging.cloud";
        public override String    HarmlessAction  => "DataTransfer";

        #region Exercise(Session, AsAClient, ToAnswer)

        /// <summary>
        /// A DataTransfer of a vendor nobody has heard of; before it, a station says that it was
        /// switched on.
        /// </summary>
        public override async Task<Boolean> Exercise(BenchSession Session, Boolean AsAClient, TimeSpan ToAnswer)
        {

            static JsonObject vendors(String Data)
                => new () { ["vendorId"] = "org.evqi.conformance", ["data"] = Data };

            if (AsAClient &&
                !await Session.Ask($"{TransportMonitors.ControlId}boot",
                                   "BootNotification",
                                   new JsonObject {
                                       ["reason"]           = "PowerUp",
                                       ["chargingStation"]  = new JsonObject { ["model"] = "Test bench", ["vendorName"] = "EVQI" }
                                   },
                                   ToAnswer))
            {
                return false;
            }

            if (!await Session.Ask($"{TransportMonitors.ControlId}1", HarmlessAction, vendors("Whoever does not know this vendor says so, and goes on."), ToAnswer))
                return false;

            if (await Session.SendExtension(0x80))
                await Session.Ask($"{TransportMonitors.AfterExtensionId}1", HarmlessAction, vendors("Still there?"), ToAnswer);

            return !Session.Over.IsCompleted;

        }

        #endregion

        #region AnswerTo(Message)

        /// <summary>
        /// Every request is answered as OCPP asks for. One the bench does not know gets a
        /// NotImplemented, and a vendor's DataTransfer an UnknownVendorId: neither says anything about
        /// the product.
        /// </summary>
        public override JsonArray? AnswerTo(JsonNode? Message)
        {

            if (Message is not JsonArray { Count: > 1 } frame              ||
                frame[0] is not JsonValue first                            ||
                !first. TryGetValue<Int32> (out var type) || type != 2     ||
                frame[1] is not JsonValue second                           ||
                !second.TryGetValue<String>(out var id))
            {
                return null;
            }

            var action = frame.Count > 2 && frame[2] is JsonValue third && third.TryGetValue<String>(out var name) ? name : null;

            JsonObject? payload = action switch {

                "BootNotification"  => new () {
                                           ["status"]       = "Accepted",
                                           ["currentTime"]  = Written(DateTimeOffset.UtcNow),
                                           ["interval"]     = 300
                                       },

                "Heartbeat"         => new () { ["currentTime"]  = Written(DateTimeOffset.UtcNow) },
                "DataTransfer"      => new () { ["status"]       = "UnknownVendorId" },

                "StatusNotification"          or
                "NotifyEvent"                 or
                "NotifyReport"                or
                "NotifyMonitoringReport"      or
                "SecurityEventNotification"   or
                "FirmwareStatusNotification"  or
                "LogStatusNotification"       or
                "MeterValues"                 or
                "TransactionEvent"            => [],

                _                   => null

            };

            return payload is not null
                       ? new JsonArray(3, id, payload)
                       : new JsonArray(4, id, "NotImplemented", "The test bench does not know this request.", new JsonObject());

        }

        #endregion

    }

}
