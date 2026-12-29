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

using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json.Nodes;

using org.GraphDefined.Vanaheimr.Hermod.SSH;
using org.GraphDefined.Vanaheimr.Hermod.SSH.Client;
using org.GraphDefined.Vanaheimr.Illias;

#endregion

namespace cloud.charging.open.EVQI.Conformance.Bench
{

    /// <summary>
    /// How the bench behaves as a client on its next connection.
    /// </summary>
    /// <param name="Phase">"control" where it behaves, "probe" where it does not.</param>
    /// <param name="GenuineCredentials">Whether it signs in with what the server was given for it.</param>
    /// <param name="Subprotocols">What it offers.</param>
    /// <param name="Known">Whether a server is expected to speak one of them.</param>
    public sealed record ClientBehaviour(String    Phase,
                                         Boolean   GenuineCredentials,
                                         String[]  Subprotocols,
                                         Boolean   Known);


    /// <summary>
    /// The bench as the client that connects to a product: it stands in for a charging station, or for a
    /// party of OCPI.
    /// </summary>
    public abstract class ABenchClient(Recorder Recorder)
    {

        /// <summary>How long a handshake may take.</summary>
        protected static readonly TimeSpan  Patience       = TimeSpan.FromSeconds(15);

        protected readonly Recorder         recorder       = Recorder;

        /// <summary>"wss" or "ssh".</summary>
        public abstract String              Transport      { get; }

        /// <summary>What it speaks.</summary>
        public BenchProtocol                Protocol            { get; init; } = new OCPP();

        /// <summary>
        /// Whether it takes any server, and any subprotocol or none. Only for the tests of the bench,
        /// where this client is itself the product.
        /// </summary>
        public Boolean                      BelievesEverybody   { get; init; }

        /// <summary>See <see cref="BelievesEverybody"/>.</summary>
        public Boolean                      TakesAnySubprotocol { get; init; }

        /// <summary>What it does with a text that is not valid UTF-8.</summary>
        public OnInvalidUTF8                InvalidUTF8         { get; init; } = OnInvalidUTF8.CloseWith1007;

        #region Connect(Behaviour)

        /// <summary>
        /// Connect, and return the connection, already reading; null where there is none.
        /// </summary>
        public async Task<BenchSession?> Connect(ClientBehaviour Behaviour)
        {

            var connection = recorder.NewConnection();

            recorder.Add(Party.Bench, connection, EventKinds.Opened, ("phase", Behaviour.Phase));

            try
            {

                using var patience = new CancellationTokenSource(Patience);

                var wire = await Handshake(connection, Behaviour, patience.Token);

                if (wire is null)
                    return null;

                var session = new BenchSession(wire, recorder, connection, Protocol, InvalidUTF8);

                _ = Task.Run(() => session.Run());

                return session;

            }
            catch (OperationCanceledException)
            {
                recorder.Add(Party.Bench,   connection, EventKinds.Ended, ("how", $"no handshake within {Patience.TotalSeconds:0} s"));
                return null;
            }
            catch (Exception e) when (e is IOException or SocketException or SshWireException or WireException)
            {
                recorder.Add(Party.Product, connection, EventKinds.Ended, ("how", $"{e.GetType().Name}: {e.GetBaseException().Message}"));
                return null;
            }

        }

        protected abstract Task<IWire?> Handshake(Int32              Connection,
                                                  ClientBehaviour    Behaviour,
                                                  CancellationToken  CancellationToken);

        #endregion

        protected Boolean Takes(ClientBehaviour Behaviour, String? Subprotocol)
            => TakesAnySubprotocol || (Subprotocol is not null && Behaviour.Subprotocols.Contains(Subprotocol));

    }


    /// <summary>
    /// The bench as a client at wss://.
    /// </summary>
    public sealed class WebSocketBenchClient(Recorder          Recorder,
                                             Uri               URL,
                                             X509Certificate2  Root,
                                             String            User,
                                             String            Password) : ABenchClient(Recorder)
    {

        public override String Transport
            => "wss";

        #region (private) Believes(Certificate, Errors)

        private Boolean Believes(X509Certificate? Certificate, X509Chain? Chain, SslPolicyErrors Errors)
        {

            if (BelievesEverybody)
                return true;

            if (Certificate is null || (Errors & SslPolicyErrors.RemoteCertificateNameMismatch) != 0)
                return false;

            using var chain = new X509Chain();

            chain.ChainPolicy.TrustMode       = X509ChainTrustMode.CustomRootTrust;
            chain.ChainPolicy.RevocationMode  = X509RevocationMode.NoCheck;
            chain.ChainPolicy.CustomTrustStore.Add(Root);

            foreach (var element in Chain?.ChainElements ?? Enumerable.Empty<X509ChainElement>())
                chain.ChainPolicy.ExtraStore.Add(element.Certificate);

            using var certificate = X509CertificateLoader.LoadCertificate(Certificate.GetRawCertData());

            return chain.Build(certificate);

        }

        #endregion

        #region (protected) Handshake(...)

        protected override async Task<IWire?> Handshake(Int32              Connection,
                                                        ClientBehaviour    Behaviour,
                                                        CancellationToken  CancellationToken)
        {

            var client = new TcpClient { NoDelay = true };

            await client.ConnectAsync(URL.Host, URL.Port, CancellationToken);

            var tls    = new SslStream(client.GetStream(), false, (sender, certificate, chain, errors) => Believes(certificate, chain, errors));

            try
            {
                await tls.AuthenticateAsClientAsync(new SslClientAuthenticationOptions {
                                                        TargetHost           = URL.Host,
                                                        EnabledSslProtocols  = SslProtocols.Tls12 | SslProtocols.Tls13
                                                    },
                                                    CancellationToken);
            }
            catch (AuthenticationException e)
            {
                recorder.Add(Party.Bench, Connection, EventKinds.Ended, ("how", $"TLS handshake: {e.Message}"));
                client.Dispose();
                return null;
            }

            var key       = Convert.ToBase64String(RandomNumberGenerator.GetBytes(16));
            var password  = Behaviour.GenuineCredentials ? Password : Password + "-wrong";

            recorder.Add(Party.Bench, Connection, EventKinds.Credentials,
                         ("method", "Basic"), ("user", User), ("genuine", Behaviour.GenuineCredentials ? "true" : "false"));

            recorder.Add(Party.Bench, Connection, EventKinds.HandshakeRequest,
                         ("subprotocols", String.Join(", ", Behaviour.Subprotocols)), ("known", Behaviour.Known ? "true" : "false"));

            await tls.WriteAsync(Encoding.ASCII.GetBytes($"GET {URL.AbsolutePath.TrimEnd('/')}/{User} HTTP/1.1\r\n" +
                                                         $"Host: {URL.Authority}\r\n" +
                                                          "Upgrade: websocket\r\n" +
                                                          "Connection: Upgrade\r\n" +
                                                         $"Sec-WebSocket-Key: {key}\r\n" +
                                                          "Sec-WebSocket-Version: 13\r\n" +
                                                          (Behaviour.Subprotocols.Length > 0 ? $"Sec-WebSocket-Protocol: {String.Join(", ", Behaviour.Subprotocols)}\r\n" : "") +
                                                         $"Authorization: Basic {Convert.ToBase64String(Encoding.UTF8.GetBytes($"{User}:{password}"))}\r\n" +
                                                          "\r\n"),
                                 CancellationToken);

            if (await HTTPHead.Read(tls, CancellationToken) is not HTTPHead response)
            {
                recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", "end of the stream"));
                client.Dispose();
                return null;
            }

            var status    = response.StartLine.Split(' ').ElementAtOrDefault(1);

            if (status != "101")
            {
                recorder.Add(Party.Product, Connection, EventKinds.HandshakeRefused, ("code", status));
                recorder.Add(Party.Product, Connection, EventKinds.Ended,            ("how",  "refused"));
                client.Dispose();
                return null;
            }

            var chosen    = response["Sec-WebSocket-Protocol"];

            recorder.Add(Party.Product, Connection, EventKinds.HandshakeAccepted, ("code", status), ("subprotocol", chosen));

            if (response["Sec-WebSocket-Accept"] != HTTPHead.AcceptOf(key))
                throw new WireException("The Sec-WebSocket-Accept is wrong.");

            // In a probe the bench stays, to see what the server does with it.
            if (Behaviour.Phase == "control" && !Takes(Behaviour, chosen))
            {
                await new WebSocketWire(tls, IsClient: true).Send(WireKind.Close, new Byte[] { 0x03, 0xEA }, CancellationToken);       // 1002
                recorder.Add(Party.Bench, Connection, EventKinds.Ended, ("how", "the subprotocol was not offered"));
                client.Dispose();
                return null;
            }

            return new WebSocketWire(tls, IsClient: true);

        }

        #endregion

    }


    /// <summary>
    /// The bench as a client at ssh://.
    /// </summary>
    public sealed class SSHBenchClient(Recorder     Recorder,
                                       Int32        Port,
                                       String       HostKey,
                                       String       User,
                                       ISshHostKey  Key) : ABenchClient(Recorder)
    {

        public override String Transport
            => "ssh";

        #region (private class) Wire: a channel, and the SSH connection below it

        private sealed class Owned(SSHClient SSH, SshWire Inner) : IWire
        {

            public Boolean HasExtensions
                => Inner.HasExtensions;

            public Task             Send         (WireKind Kind, ReadOnlyMemory<Byte> Payload, CancellationToken CancellationToken = default)  => Inner.Send         (Kind, Payload, CancellationToken);
            public Task<WireFrame?> Receive      (CancellationToken CancellationToken = default)                                              => Inner.Receive      (CancellationToken);
            public Task<Boolean>    SendExtension(Byte Kind, ReadOnlyMemory<Byte> Payload, CancellationToken CancellationToken = default)     => Inner.SendExtension(Kind, Payload, CancellationToken);

            public async Task End()
            {
                await Inner.End();
                await SSH.  DisposeAsync();
            }

        }

        #endregion

        #region (protected) Handshake(...)

        protected override async Task<IWire?> Handshake(Int32              Connection,
                                                        ClientBehaviour    Behaviour,
                                                        CancellationToken  CancellationToken)
        {

            var key = Behaviour.GenuineCredentials ? Key : SshHostKey.GenerateEd25519();

            recorder.Add(Party.Bench, Connection, EventKinds.Credentials,
                         ("method",   "publickey"),
                         ("user",     User),
                         ("key",      SshFingerprint.Sha256(key.PublicKeyBlob)),
                         ("genuine",  Behaviour.GenuineCredentials ? "true" : "false"));

            SSHClient ssh;

            try
            {
                ssh = await SSHClient.Connect(
                                "127.0.0.1",
                                org.GraphDefined.Vanaheimr.Hermod.IPPort.Parse((UInt16) Port),
                                new SSHClientOptions {
                                    Username       = User_Id.Parse(User),
                                    VerifyHostKey  = blob => BelievesEverybody || SshFingerprint.Sha256(blob) == HostKey,
                                    Credentials    = [ key ]
                                },
                                CancellationToken
                            );
            }
            catch (SshAuthenticationException)
            {
                recorder.Add(Party.Product, Connection, EventKinds.HandshakeRefused, ("code", "authentication"));
                recorder.Add(Party.Product, Connection, EventKinds.Ended,            ("how",  "refused"));
                return null;
            }
            catch (SshHostKeyRejectedException e)
            {
                recorder.Add(Party.Bench,   Connection, EventKinds.Ended,            ("how",  e.Message));
                return null;
            }

            try
            {

                recorder.Add(Party.Product, Connection, EventKinds.SignedIn, ("user", User));

                var wire  = new SshWire(await ssh.OpenSubsystem(Protocol.Subsystem, CancellationToken: CancellationToken));

                // "evqiUnknown": a server ignores what it does not know, and is asked to every time.
                var hello = new JsonObject { ["maxMessageSize"] = 1024 * 1024, ["evqiUnknown"] = true };

                if (Behaviour.Subprotocols.Length > 0)
                    hello["subprotocols"] = new JsonArray([.. Behaviour.Subprotocols.Select(name => (JsonNode) name)]);

                recorder.Add(Party.Bench, Connection, EventKinds.HandshakeRequest,
                             ("subprotocols",  String.Join(", ", Behaviour.Subprotocols)),
                             ("known",         Behaviour.Known ? "true" : "false"),
                             ("hello",         hello.ToJsonString()));

                await wire.SendRaw(SshWire.HELLO, Encoding.UTF8.GetBytes(hello.ToJsonString()), CancellationToken);

                if (await wire.ReceiveRaw(CancellationToken) is not (Byte kind, Byte[] payload))
                {
                    recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", "the channel ended without an answer to the HELLO"));
                    await ssh.DisposeAsync();
                    return null;
                }

                var answer = JsonNode.Parse(payload) as JsonObject;

                if (kind != SshWire.WELCOME)
                {

                    recorder.Add(Party.Product, Connection, EventKinds.HandshakeRefused,
                                 ("code",         kind == SshWire.REFUSED ? answer?["code"]?.GetValue<String>() ?? "refused" : $"a frame of kind 0x{kind:X2}"),
                                 ("description",  answer?["description"]?.GetValue<String>()));

                    recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", "refused"));

                    await ssh.DisposeAsync();
                    return null;

                }

                var chosen = answer?["subprotocol"]?.GetValue<String>();

                recorder.Add(Party.Product, Connection, EventKinds.HandshakeAccepted, ("subprotocol", chosen), ("welcome", answer?.ToJsonString()));

                var owned  = new Owned(ssh, wire);

                if (Behaviour.Phase == "control" && !Takes(Behaviour, chosen))
                {
                    await owned.Send(WireKind.Close, new Byte[] { 0x03, 0xEA }, CancellationToken);       // 1002
                    recorder.Add(Party.Bench, Connection, EventKinds.Ended, ("how", "the subprotocol was not offered"));
                    await owned.End();
                    return null;
                }

                return owned;

            }
            catch (SshSubsystemRefusedException)
            {
                recorder.Add(Party.Product, Connection, EventKinds.HandshakeRefused, ("code", "subsystem"));
                recorder.Add(Party.Product, Connection, EventKinds.Ended,            ("how",  "refused"));
                await ssh.DisposeAsync();
                return null;
            }

        }

        #endregion

    }

}
