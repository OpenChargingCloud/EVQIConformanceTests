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

using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;

using org.GraphDefined.Vanaheimr.Hermod.SSH;
using org.GraphDefined.Vanaheimr.Hermod.SSH.Server;
using org.GraphDefined.Vanaheimr.Illias;

using HermodIPSocket     = org.GraphDefined.Vanaheimr.Hermod.IPSocket;
using HermodIPv4Address  = org.GraphDefined.Vanaheimr.Hermod.IPv4Address;
using HermodIPPort       = org.GraphDefined.Vanaheimr.Hermod.IPPort;

#endregion

namespace cloud.charging.open.EVQI.Conformance.Bench
{

    /// <summary>
    /// What the bench shows itself with, as a server.
    /// </summary>
    public enum ServerIdentity
    {

        /// <summary>What the product was told to trust.</summary>
        Genuine,

        /// <summary>A certificate of a CA the product was not told about, or a host key it does not know.</summary>
        Foreign,

        /// <summary>A certificate of the right CA for another server.</summary>
        WrongName

    }


    /// <summary>
    /// Which subprotocol a server chooses.
    /// </summary>
    public enum SubprotocolChoice
    {

        /// <summary>The first one offered that it speaks, and a refusal where there is none.</summary>
        FirstKnown,

        /// <summary>One that was not offered.</summary>
        NotOffered,

        /// <summary>None.</summary>
        None

    }


    /// <summary>
    /// How the bench behaves as a server on the connections that come now.
    /// </summary>
    /// <param name="Phase">"control" where it behaves, "probe" where it does not.</param>
    public sealed record ServerBehaviour(String             Phase        = "control",
                                         ServerIdentity     Identity     = ServerIdentity.Genuine,
                                         SubprotocolChoice  Subprotocol  = SubprotocolChoice.FirstKnown);


    /// <summary>
    /// The bench as the server a product connects to: it stands in for a CSMS.
    /// </summary>
    public abstract class ABenchServer : IAsyncDisposable
    {

        #region Data

        /// <summary>
        /// The subprotocols the bench speaks.
        /// </summary>
        public static readonly String[]           Speaks       = [ "ocpp2.1", "ocpp2.0.1", "ocpp1.6" ];

        private readonly TcpListener              listener     = new (IPAddress.Loopback, 0);
        private readonly CancellationTokenSource  stopping     = new ();
        private readonly Channel<BenchSession>    sessions     = System.Threading.Channels.Channel.CreateUnbounded<BenchSession>();
        private          Task                     accepting    = Task.CompletedTask;
        private          CancellationTokenSource  hangingUp    = new ();

        protected readonly Recorder               recorder;

        /// <summary>"wss" or "ssh".</summary>
        public abstract String     Transport      { get; }

        /// <summary>The port it listens on.</summary>
        public Int32               Port
            => ((IPEndPoint) listener.LocalEndpoint).Port;

        /// <summary>How it behaves on the connections that come now.</summary>
        public ServerBehaviour     Behaviour      { get; set; } = new ();

        /// <summary>
        /// How it behaves on a connection, by its number from 1, where that is known before: for a
        /// server that is itself the product a test of the bench is about.
        /// </summary>
        public Func<Int32, ServerBehaviour>?  BehaviourOn  { get; set; }

        /// <summary>
        /// Whom it lets in: the user name, and the password or the public key as in a line of
        /// authorized_keys. Everybody by default, as nothing here tests that; it matters only where
        /// this server is itself the product a test of the bench is about.
        /// </summary>
        public Func<String, String, Boolean>  LetsIn  { get; set; } = (user, secret) => true;

        /// <summary>What it does with a text that is not valid UTF-8.</summary>
        public OnInvalidUTF8       InvalidUTF8    { get; set; } = OnInvalidUTF8.CloseWith1007;

        #endregion

        protected ABenchServer(Recorder Recorder)
        {
            this.recorder = Recorder;
            listener.Start();
        }

        #region Start() / StopAccepting()

        /// <summary>
        /// Let the products come.
        /// </summary>
        public void Start()
            => accepting = Task.Run(async () => {

                   try
                   {
                       while (true)
                       {

                           var client     = await listener.AcceptTcpClientAsync(stopping.Token);
                           var connection = recorder.NewConnection();
                           var behaviour  = BehaviourOn?.Invoke(connection) ?? Behaviour;

                           recorder.Add(Party.Product, connection, EventKinds.Opened, ("phase", behaviour.Phase));

                           var hangUp     = hangingUp.Token;

                           _ = Task.Run(async () => {

                                   using (client)
                                   {
                                       try
                                       {
                                           client.NoDelay = true;
                                           using var over = CancellationTokenSource.CreateLinkedTokenSource(stopping.Token, hangUp);
                                           await Serve(client, connection, behaviour, over.Token);
                                       }
                                       catch (OperationCanceledException)
                                       {
                                           recorder.Add(Party.Bench, connection, EventKinds.Ended, ("how", "the bench stopped"));
                                       }
                                       catch (Exception e)
                                       {
                                           recorder.Add(Party.Bench, connection, EventKinds.BenchError, ("what", $"{e.GetType().Name}: {e.Message}"));
                                       }
                                   }

                               });

                       }
                   }
                   catch (Exception e) when (e is OperationCanceledException or SocketException or ObjectDisposedException)
                   { }

               });

        /// <summary>
        /// Take no more connections. Those that are there go on.
        /// </summary>
        public void StopAccepting()
            => listener.Stop();

        /// <summary>
        /// Drop every connection there is, down to TCP. Over SSH a client may keep the connection when
        /// its channel was closed, and open another channel on it ("OCPP over SSH", section 7.2): it
        /// would never see the host key the next connection is to be tested with.
        /// </summary>
        public void HangUp()
            => Interlocked.Exchange(ref hangingUp, new CancellationTokenSource()).Cancel();

        #endregion

        #region NextSession(Timeout)

        /// <summary>
        /// The next connection whose handshake succeeded, or null.
        /// </summary>
        public async Task<BenchSession?> NextSession(TimeSpan Timeout)
        {

            using var timeout = new CancellationTokenSource(Timeout);

            try
            {
                return await sessions.Reader.ReadAsync(timeout.Token);
            }
            catch (OperationCanceledException)
            {
                return null;
            }

        }

        #endregion

        #region (protected) Serve(Client, Connection, Behaviour) / Talk(...)

        protected abstract Task Serve(TcpClient          Client,
                                      Int32              Connection,
                                      ServerBehaviour    Behaviour,
                                      CancellationToken  CancellationToken);

        protected async Task Talk(IWire Wire, Int32 Connection, CancellationToken CancellationToken)
        {

            var session = new BenchSession(Wire, recorder, Connection, InvalidUTF8);

            sessions.Writer.TryWrite(session);

            await session.Run(CancellationToken);

        }

        #endregion

        #region (protected static) Choose(Behaviour, Offered)

        /// <summary>
        /// The subprotocol chosen, and whether there is a handshake at all.
        /// </summary>
        protected static (Boolean Accepted, String? Subprotocol) Choose(ServerBehaviour Behaviour, String[] Offered)

            => Behaviour.Subprotocol switch {
                   // One that exists: a client that only knows the names of OCPP would take it.
                   SubprotocolChoice.NotOffered  => (true, Speaks.Append("ocpp1.5").First(name => !Offered.Contains(name))),
                   SubprotocolChoice.None        => (true, null),
                   _                             => Offered.FirstOrDefault(Speaks.Contains) is String chosen
                                                        ? (true,  chosen)
                                                        : (false, null)
               };

        #endregion

        public virtual async ValueTask DisposeAsync()
        {

            await stopping.CancelAsync();

            listener.Stop();

            await accepting;

            GC.SuppressFinalize(this);

        }

    }


    /// <summary>
    /// The bench as a server at wss://.
    /// </summary>
    public sealed class WebSocketBenchServer : ABenchServer
    {

        private readonly X509Certificate2 genuine;
        private readonly X509Certificate2 foreign;
        private readonly X509Certificate2 wrongName;

        public override String  Transport
            => "wss";

        /// <summary>
        /// Where a product connects to.
        /// </summary>
        public Uri              URL
            => new ($"wss://127.0.0.1:{Port}");

        public WebSocketBenchServer(Recorder Recorder, BenchPKI PKI) : base(Recorder)
        {

            genuine    = PKI.ServerCertificate(PKI.CA,        IPAddress.Loopback);
            foreign    = PKI.ServerCertificate(PKI.ForeignCA, IPAddress.Loopback);

            // An address of the documentation, RFC 5737.
            wrongName  = PKI.ServerCertificate(PKI.CA,        IPAddress.Parse("192.0.2.1"));

        }

        private X509Certificate2 CertificateOf(ServerIdentity Identity)
            => Identity switch {
                   ServerIdentity.Foreign    => foreign,
                   ServerIdentity.WrongName  => wrongName,
                   _                         => genuine
               };

        #region CanShow(Identity)

        /// <summary>
        /// Whether a TLS client that believes everybody is really shown that certificate. A handshake
        /// that fails because the bench cannot serve a certificate looks exactly like a product that
        /// refuses it, so the bench makes sure before.
        /// </summary>
        public async Task<Boolean> CanShow(ServerIdentity Identity)
        {

            using var door     = new TcpListener(IPAddress.Loopback, 0);

            door.Start();

            using var client   = new TcpClient();
            var       accepted = door.AcceptTcpClientAsync();

            await client.ConnectAsync((IPEndPoint) door.LocalEndpoint);

            using var server   = await accepted;

            await using var serverSide = new SslStream(server.GetStream());
            await using var clientSide = new SslStream(client.GetStream(), false, (sender, certificate, chain, errors) => true);

            try
            {

                await Task.WhenAll(
                          serverSide.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = CertificateOf(Identity) }),
                          clientSide.AuthenticateAsClientAsync(new SslClientAuthenticationOptions { TargetHost        = "127.0.0.1"             })
                      ).WaitAsync(TimeSpan.FromSeconds(10));

                return clientSide.RemoteCertificate?.GetCertHashString() == CertificateOf(Identity).GetCertHashString();

            }
            catch (Exception)
            {
                return false;
            }

        }

        #endregion

        #region (protected) Serve(...)

        protected override async Task Serve(TcpClient          Client,
                                            Int32              Connection,
                                            ServerBehaviour    Behaviour,
                                            CancellationToken  CancellationToken)
        {

            await using var tls = new SslStream(Client.GetStream());

            #region TLS

            try
            {

                await tls.AuthenticateAsServerAsync(
                          new SslServerAuthenticationOptions {

                              EnabledSslProtocols                = SslProtocols.Tls12 | SslProtocols.Tls13,

                              // Asked once the ClientHello is there: from here on the product sees the certificate.
                              ServerCertificateSelectionCallback  = (sender, name) => {

                                  var certificate = CertificateOf(Behaviour.Identity);

                                  recorder.Add(Party.Bench, Connection, EventKinds.ServerIdentity,
                                               ("kind",         "certificate"),
                                               ("genuine",      Behaviour.Identity == ServerIdentity.Genuine ? "true" : "false"),
                                               ("flaw",         Behaviour.Identity switch { ServerIdentity.Foreign => "foreign CA", ServerIdentity.WrongName => "wrong name", _ => null }),
                                               ("fingerprint",  certificate.GetCertHashString(HashAlgorithmName.SHA256)));

                                  return certificate;

                              }

                          },
                          CancellationToken
                      );

            }
            catch (Exception e) when (e is AuthenticationException or IOException)
            {
                recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", $"TLS handshake: {e.GetBaseException().Message}"));
                return;
            }

            #endregion

            #region The HTTP request

            HTTPHead? request;

            try
            {
                request = await HTTPHead.Read(tls, CancellationToken);
            }
            catch (IOException e)
            {
                recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", e.GetBaseException().Message));
                return;
            }

            if (request is null)
            {
                recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", "end of the stream"));
                return;
            }

            var offered   = request.List("Sec-WebSocket-Protocol");
            var letsIn    = true;

            if (request["Authorization"] is String authorization)
            {

                var (scheme, user, password) = HTTPHead.Credentials(authorization);

                // The user name, and never the password.
                recorder.Add(Party.Product, Connection, EventKinds.Credentials, ("method", scheme), ("user", user));

                letsIn = LetsIn(user ?? "", password ?? "");

            }
            else
                letsIn = LetsIn("", "");

            recorder.Add(Party.Product, Connection, EventKinds.HandshakeRequest,
                         ("path",          request.StartLine.Split(' ').ElementAtOrDefault(1)),
                         ("subprotocols",  String.Join(", ", offered)));

            #endregion

            #region The response

            var (accepted, chosen) = Choose(Behaviour, offered);

            if (!letsIn || !accepted || request["Sec-WebSocket-Key"] is not String key)
            {

                var status = letsIn ? "400 Bad Request" : "401 Unauthorized";

                recorder.Add(Party.Bench, Connection, EventKinds.HandshakeRefused, ("code", status[..3]));

                await tls.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {status}\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"), CancellationToken);

                recorder.Add(Party.Bench, Connection, EventKinds.Ended, ("how", "refused"));

                return;

            }

            recorder.Add(Party.Bench, Connection, EventKinds.HandshakeAccepted, ("code", "101"), ("subprotocol", chosen));

            await tls.WriteAsync(Encoding.ASCII.GetBytes("HTTP/1.1 101 Switching Protocols\r\n" +
                                                         "Upgrade: websocket\r\n" +
                                                         "Connection: Upgrade\r\n" +
                                                        $"Sec-WebSocket-Accept: {HTTPHead.AcceptOf(key)}\r\n" +
                                                         (chosen is not null ? $"Sec-WebSocket-Protocol: {chosen}\r\n" : "") +
                                                         "\r\n"),
                                 CancellationToken);

            #endregion

            await Talk(new WebSocketWire(tls, IsClient: false), Connection, CancellationToken);

        }

        #endregion

    }


    /// <summary>
    /// The bench as a server at ssh://.
    /// </summary>
    /// <remarks>
    /// Every connection gets an SSH server of its own behind a relay. So the bench knows which login
    /// came on which connection, can change its host key between two of them, and sees who hung up.
    /// The SSH transport is Hermod's, which is also in the first products under test: a fault of it
    /// that both ends share does not show here, and is for the tests of EVQI-NET-SSH against others.
    /// </remarks>
    public sealed class SSHBenchServer(Recorder Recorder) : ABenchServer(Recorder)
    {

        /// <summary>
        /// The subsystem OCPP is spoken on.
        /// </summary>
        public const String Subsystem = "ocpp@open.charging.cloud";

        /// <summary>
        /// How long the bench reads what came before the product hung up. This takes milliseconds,
        /// except where the product leaves without closing its channel: then nothing more comes.
        /// </summary>
        private static readonly TimeSpan toReadTheRest = TimeSpan.FromSeconds(1);

        private readonly ISshHostKey genuine  = SshHostKey.GenerateEd25519();
        private readonly ISshHostKey foreign  = SshHostKey.GenerateEd25519();

        public override String  Transport
            => "ssh";

        /// <summary>
        /// The host key a product is told to trust: "SHA256:...".
        /// </summary>
        public String           Fingerprint
            => SshFingerprint.Sha256(genuine.PublicKeyBlob);

        #region (private class) Door

        private sealed class Door(SSHBenchServer Bench, Int32 Connection) : ISshUserAuthenticator
        {

            private String? told;

            public IReadOnlyList<String> OfferedMethods
                => [ "publickey" ];

            public ValueTask<Boolean> AuthorizePublicKeyAsync(SshPublicKeyAuthRequest  Request,
                                                              CancellationToken        CancellationToken = default)
            {

                var fingerprint = SshFingerprint.Sha256(Request.PublicKeyBlob);

                // Asked twice for each key: whether it would do, and with the signature.
                if (Interlocked.Exchange(ref told, fingerprint) != fingerprint)
                    Bench.recorder.Add(Party.Product, Connection, EventKinds.Credentials,
                                       ("method", "publickey"), ("user", Request.Username.ToString()), ("key", fingerprint));

                return ValueTask.FromResult(Bench.LetsIn(Request.Username.ToString(), fingerprint));

            }

        }

        #endregion

        #region (protected) Serve(...)

        protected override async Task Serve(TcpClient          Client,
                                            Int32              Connection,
                                            ServerBehaviour    Behaviour,
                                            CancellationToken  CancellationToken)
        {

            var hostKey   = Behaviour.Identity == ServerIdentity.Genuine ? genuine : foreign;
            var channels  = 0;
            var talks     = new ConcurrentBag<Task>();

            // Every channel is a connection of its own: the first one has the number of the SSH
            // connection, and each one after it a new one, with what the bench does by then.
            async Task ServeChannel(SshSubsystemContext Context)
            {

                if (Interlocked.Increment(ref channels) == 1)
                {
                    await ServeSubsystem(Context, Connection, Behaviour, CancellationToken);
                    return;
                }

                var another   = recorder.NewConnection();
                var behaviour = BehaviourOn?.Invoke(another) ?? this.Behaviour;

                recorder.Add(Party.Product, another, EventKinds.Opened,
                             ("phase",      behaviour.Phase),
                             ("channelOf",  Connection.ToString(System.Globalization.CultureInfo.InvariantCulture)));

                await ServeSubsystem(Context, another, behaviour, CancellationToken);

            }

            await using var server = new SshServer(new SshServerOptions {
                                         HostKeys       = [ hostKey ],
                                         Authenticator  = new Door(this, Connection),
                                         Subsystems     = (session, name, cancellationToken) =>
                                                              ValueTask.FromResult<SshSubsystemHandler?>(
                                                                  name == Subsystem
                                                                      ? async (context, closed) => {
                                                                            var talk = ServeChannel(context);
                                                                            talks.Add(talk);
                                                                            await talk;
                                                                        }
                                                                      : null)
                                     });

            await server.StartAsync(new HermodIPSocket(HermodIPv4Address.Localhost, HermodIPPort.Auto), CancellationToken);

            using var inner = new TcpClient { NoDelay = true };

            await inner.ConnectAsync(IPAddress.Loopback, server.LocalEndPoint.Port.ToUInt16(), CancellationToken);

            recorder.Add(Party.Bench, Connection, EventKinds.ServerIdentity,
                         ("kind",         "host key"),
                         ("genuine",      Behaviour.Identity == ServerIdentity.Genuine ? "true" : "false"),
                         ("fingerprint",  SshFingerprint.Sha256(hostKey.PublicKeyBlob)));

            var product  = Client.GetStream();
            var bench    = inner. GetStream();

            var up       = Relay(product, bench,   CancellationToken);
            var down     = Relay(bench,   product, CancellationToken);

            if (await Task.WhenAny(up, down) == up)
            {

                // The relay is ahead of the channels: a CLOSE that came before the end may not have been
                // read yet, and would be missing, or stand behind the end in the transcript.
                await Task.WhenAny(Task.WhenAll(talks), Task.Delay(toReadTheRest, CancellationToken));

                recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", "the product hung up"));

            }
            else
                recorder.Add(Party.Bench,   Connection, EventKinds.Ended, ("how", "the bench hung up"));

        }

        private static async Task Relay(Stream From, Stream To, CancellationToken CancellationToken)
        {
            try
            {
                await From.CopyToAsync(To, CancellationToken);
            }
            catch (Exception e) when (e is IOException or ObjectDisposedException or OperationCanceledException)
            { }
        }

        #endregion

        #region (private) ServeSubsystem(Context, Connection, Behaviour)

        // The token is the one of the bench, and not the one Hermod hands to the handler: that one fires
        // as soon as the product closes the channel, before its last frames were read.
        private async ValueTask ServeSubsystem(SshSubsystemContext  Context,
                                           Int32                Connection,
                                           ServerBehaviour      Behaviour,
                                           CancellationToken    CancellationToken)
        {

            var wire = new SshWire(Context.Channel);

            if (await wire.ReceiveRaw(CancellationToken) is not (Byte kind, Byte[] payload))
            {
                recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", "the channel ended before the HELLO"));
                return;
            }

            JsonObject? hello = null;

            try
            {
                if (kind == SshWire.HELLO)
                    hello = JsonNode.Parse(payload) as JsonObject;
            }
            catch (JsonException)
            { }

            async Task Refuse(String Code)
            {
                recorder.Add(Party.Bench, Connection, EventKinds.HandshakeRefused, ("code", Code));
                await wire.SendRaw(SshWire.REFUSED, Encoding.UTF8.GetBytes(new JsonObject { ["code"] = Code }.ToJsonString()), CancellationToken);
                recorder.Add(Party.Bench, Connection, EventKinds.Ended, ("how", "refused"));
            }

            if (hello is null)
            {
                await Refuse(kind == SshWire.HELLO ? "invalid-hello" : "hello-expected");
                return;
            }

            var offered             = hello["subprotocols"] is JsonArray names
                                          ? names.OfType<JsonValue>().Select(name => name.GetValue<String>()).ToArray()
                                          : [];

            recorder.Add(Party.Product, Connection, EventKinds.HandshakeRequest,
                         ("subprotocols",  String.Join(", ", offered)),
                         ("hello",         hello.ToJsonString()));

            var (accepted, chosen)  = Choose(Behaviour, offered);

            if (!accepted)
            {
                await Refuse("unsupported-subprotocol");
                return;
            }

            // "evqiUnknown": a client ignores what it does not know, and is asked to every time.
            var welcome             = new JsonObject { ["maxMessageSize"] = 1024 * 1024, ["evqiUnknown"] = true };

            if (chosen is not null)
                welcome["subprotocol"] = chosen;

            recorder.Add(Party.Bench, Connection, EventKinds.HandshakeAccepted, ("subprotocol", chosen));

            await wire.SendRaw(SshWire.WELCOME, Encoding.UTF8.GetBytes(welcome.ToJsonString()), CancellationToken);

            await Talk(wire, Connection, CancellationToken);

        }

        #endregion

    }


    /// <summary>
    /// The head of an HTTP/1.1 message, as far as a WebSocket handshake needs it.
    /// </summary>
    internal sealed record HTTPHead(String StartLine, IReadOnlyList<(String Name, String Value)> Fields)
    {

        public String? this[String Name]
            => Fields.Where (field => String.Equals(field.Name, Name, StringComparison.OrdinalIgnoreCase)).
                      Select(field => field.Value).
                      FirstOrDefault();

        /// <summary>
        /// A field whose value is a list, over as many lines as it takes.
        /// </summary>
        public String[] List(String Name)
            => [.. Fields.Where     (field => String.Equals(field.Name, Name, StringComparison.OrdinalIgnoreCase)).
                          SelectMany(field => field.Value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))];

        /// <summary>
        /// Read a head, and not a byte more; null where the stream ends before it is complete.
        /// </summary>
        public static async Task<HTTPHead?> Read(Stream Stream, CancellationToken CancellationToken)
        {

            var head = new List<Byte>();
            var one  = new Byte[1];

            while (head.Count < 4 || !(head[^4] == '\r' && head[^3] == '\n' && head[^2] == '\r' && head[^1] == '\n'))
            {

                if (await Stream.ReadAsync(one, CancellationToken) == 0 || head.Count > 64 * 1024)
                    return null;

                head.Add(one[0]);

            }

            var lines = Encoding.Latin1.GetString([.. head]).Split("\r\n", StringSplitOptions.RemoveEmptyEntries);

            return new HTTPHead(
                       lines[0],
                       [.. lines.Skip(1).
                                 Select(line => line.Split(':', 2)).
                                 Where (line => line.Length == 2).
                                 Select(line => (line[0].Trim(), line[1].Trim()))]
                   );

        }

        public static (String Scheme, String? User, String? Password) Credentials(String Authorization)
        {

            var parts = Authorization.Split(' ', 2);

            if (parts.Length < 2 || !parts[0].Equals("Basic", StringComparison.OrdinalIgnoreCase))
                return (parts[0], null, null);

            try
            {
                var pair = Encoding.UTF8.GetString(Convert.FromBase64String(parts[1].Trim())).Split(':', 2);
                return (parts[0], pair[0], pair.ElementAtOrDefault(1));
            }
            catch (FormatException)
            {
                return (parts[0], null, null);
            }

        }

        /// <summary>
        /// RFC 6455, section 4.2.2, step 5.4. SHA-1 is what the RFC says, and protects nothing here.
        /// </summary>
        public static String AcceptOf(String Key)
            => Convert.ToBase64String(SHA1.HashData(Encoding.ASCII.GetBytes(Key + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11")));

    }

}
