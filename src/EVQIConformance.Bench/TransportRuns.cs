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

namespace cloud.charging.open.EVQI.Conformance.Bench
{

    /// <summary>
    /// The runs of the module "transport and cryptography". Each of them is a control, in which the
    /// bench behaves, and one probe, in which it does one thing wrong. What comes out is a transcript;
    /// the monitors of the core judge it.
    /// </summary>
    public static class TransportRuns
    {

        #region Data

        /// <summary>How long a product may take to connect, and to come back after its connection was closed.</summary>
        public static TimeSpan          ToConnect    { get; set; } = TimeSpan.FromSeconds(60);

        /// <summary>How long an answer may take.</summary>
        public static TimeSpan          ToAnswer     { get; set; } = TimeSpan.FromSeconds(15);

        /// <summary>How long the bench watches after it did something wrong: longer than any requirement gives the product.</summary>
        public static TimeSpan          ToReact      { get; set; } = TimeSpan.FromSeconds(11);

        /// <summary>How long it still listens after a connection is over, for what should not come any more.</summary>
        public static TimeSpan          Afterwards   { get; set; } = TimeSpan.FromMilliseconds(500);

        /// <summary>The cases for a client over wss://.</summary>
        public static readonly String[] WSSClient    = [ "foreign-ca", "wrong-name", "unoffered-subprotocol", "invalid-utf8" ];

        /// <summary>The cases for a client over ssh://.</summary>
        public static readonly String[] SSHClient    = [ "foreign-host-key", "unoffered-subprotocol", "no-subprotocol", "invalid-utf8" ];

        /// <summary>The cases for a server over wss://.</summary>
        public static readonly String[] WSSServer    = [ "wrong-credentials", "unknown-subprotocol", "invalid-utf8" ];

        /// <summary>The cases for a server over ssh://.</summary>
        public static readonly String[] SSHServer    = [ "wrong-credentials", "unknown-subprotocol", "no-subprotocol", "invalid-utf8" ];

        /// <summary>
        /// The cases for a product of the given role, transport and protocol. For OCPI, a connection
        /// without a subprotocol is wrong over a WebSocket as well, and there are the cases about its
        /// messages.
        /// </summary>
        public static String[] CasesOf(String Role, String Transport, String Protocol = "ocpp")
        {

            String[] cases = (Role, Transport) switch {
                                 ("client", "wss")  => WSSClient,
                                 ("client", "ssh")  => SSHClient,
                                 ("server", "wss")  => WSSServer,
                                 ("server", "ssh")  => SSHServer,
                                 _                  => []
                             };

            return Protocol == "ocpi"
                       ? [.. cases.Union([ "no-subprotocol" ]), .. OCPI.MessageCases]
                       : cases;

        }

        #endregion


        #region (private) ProbeTheSession(Session, Case)

        /// <summary>
        /// The cases that need no connection of their own: they go on with the one of the control.
        /// </summary>
        private static async Task ProbeTheSession(BenchSession Session, BenchProtocol Protocol, String Case)
        {

            if (Protocol is OCPI ocpi && OCPI.MessageCases.Contains(Case))
                await ocpi.Probe(Session, Case);

            else
            {
                await Session.SendInvalidUTF8();
                await Task.WhenAny(Session.Over, Task.Delay(ToReact));
            }

        }

        private static Boolean NeedsNoConnection(BenchProtocol Protocol, String Case)
            => Case == "invalid-utf8" || (Protocol is OCPI && OCPI.MessageCases.Contains(Case));

        #endregion

        #region OfAClient(Server, Recorder, Connect)

        /// <summary>
        /// Test a client: the product connects to the bench.
        /// </summary>
        /// <param name="Server">The bench, listening.</param>
        /// <param name="Recorder">What the bench writes to; its case says what is tested.</param>
        /// <param name="Connect">Tells the product to connect to the bench, and to come back by itself.</param>
        public static async Task<Transcript> OfAClient(ABenchServer  Server,
                                                       Recorder      Recorder,
                                                       String        Case,
                                                       Func<Task>    Connect)
        {

            var probe = Case switch {
                            "foreign-ca"             or
                            "foreign-host-key"       => new ServerBehaviour("probe", Identity:    ServerIdentity.Foreign),
                            "wrong-name"             => new ServerBehaviour("probe", Identity:    ServerIdentity.WrongName),
                            "unoffered-subprotocol"  => new ServerBehaviour("probe", Subprotocol: SubprotocolChoice.NotOffered),
                            "no-subprotocol"         => new ServerBehaviour("probe", Subprotocol: SubprotocolChoice.None),
                            _ when NeedsNoConnection(Server.Protocol, Case)
                                                     => null,
                            _                        => throw new ArgumentException($"There is no case '{Case}' for a client.", nameof(Case))
                        };

            if (probe is not null &&
                Server is WebSocketBenchServer overTLS &&
                !(await overTLS.CanShow(ServerIdentity.Genuine) && await overTLS.CanShow(probe.Identity)))
            {
                Recorder.Add(Party.Bench, 0, EventKinds.BenchError, ("what", "This machine cannot serve the certificate the case needs."));
                return Recorder.Finish();
            }

            Server.Start();

            await Connect();

            var session = await Server.NextSession(ToConnect);

            if (session is null || !await Server.Protocol.Exercise(session, AsAClient: false, ToAnswer))
                return Recorder.Finish();

            if (probe is null)
            {
                Server.StopAccepting();
                await ProbeTheSession(session, Server.Protocol, Case);
            }

            else
            {

                Server.Behaviour = probe;

                await session.CloseAndWait(1001, "The server is going away.");

                Server.HangUp();

                // Once more, and only once: a client that comes back again and again would never let
                // the transcript end between two connections.
                var back = await Recorder.WaitFor(happened => happened.Kind == EventKinds.Opened && happened["phase"] == "probe", ToConnect);

                Server.StopAccepting();

                // The product has its time from what the bench did wrong. In the handshake that may be long
                // after the connection was opened.
                if (back is not null &&
                    await Recorder.WaitFor(happened => happened.Connection == back.Connection && happened.Kind is EventKinds.Ended or EventKinds.HandshakeAccepted, ToReact) is not { Kind: EventKinds.Ended })
                {
                    await Recorder.WaitFor(happened => happened.Connection == back.Connection && happened.Kind == EventKinds.Ended, ToReact);
                }

            }

            await Task.Delay(Afterwards);

            return Recorder.Finish();

        }

        #endregion

        #region OfAServer(Client, Recorder, Case)

        /// <summary>
        /// Test a server: the bench connects to the product.
        /// </summary>
        /// <param name="Client">The bench, told how to reach the product and as whom.</param>
        /// <param name="Recorder">What the bench writes to.</param>
        public static async Task<Transcript> OfAServer(ABenchClient  Client,
                                                       Recorder      Recorder,
                                                       String        Case)
        {

            // Every product has to speak the first one: "ocpp2.1", "ocpi2.3.0".
            String[] speaks = [ Client.Protocol.Speaks[0] ];

            var probe = Case switch {
                            "wrong-credentials"    => new ClientBehaviour("probe", false, speaks,                       true),
                            "unknown-subprotocol"  => new ClientBehaviour("probe", true,  Client.Protocol.NobodySpeaks, false),
                            "no-subprotocol"       => new ClientBehaviour("probe", true,  [],                           false),
                            _ when NeedsNoConnection(Client.Protocol, Case)
                                                   => null,
                            _                      => throw new ArgumentException($"There is no case '{Case}' for a server.", nameof(Case))
                        };

            var session = await Client.Connect(new ClientBehaviour("control", true, speaks, true));

            if (session is null || !await Client.Protocol.Exercise(session, AsAClient: true, ToAnswer))
                return Recorder.Finish();

            if (probe is null)
            {
                await ProbeTheSession(session, Client.Protocol, Case);
                await Task.Delay(Afterwards);
                var transcript = Recorder.Finish();
                await session.CloseAndWait(1000, "The probe is over.");
                return transcript;
            }

            else
            {

                await session.CloseAndWait(1000, "The control is over.");

                if (await Client.Connect(probe) is BenchSession probed)
                {
                    await Task.WhenAny(probed.Over, Task.Delay(ToReact));
                    await Task.Delay(Afterwards);
                    var transcript = Recorder.Finish();
                    await probed.CloseAndWait(1000, "The probe is over.");
                    return transcript;
                }

            }

            await Task.Delay(Afterwards);

            return Recorder.Finish();

        }

        #endregion

    }

}
