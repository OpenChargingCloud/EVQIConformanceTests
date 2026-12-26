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

using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

using org.GraphDefined.Vanaheimr.Hermod.SSH;

#endregion

namespace cloud.charging.open.EVQI.Conformance.Bench
{

    /// <summary>
    /// What a frame is, whatever it travels in.
    /// </summary>
    public enum WireKind
    {
        Text,
        Binary,
        Ping,
        Pong,
        Close,
        Handshake,
        Other
    }


    /// <summary>
    /// A frame as it was read.
    /// </summary>
    public sealed record WireFrame(WireKind Kind, Byte[] Payload);


    /// <summary>
    /// The other side broke the framing, so that nothing after it can be read.
    /// </summary>
    public sealed class WireException(String Message) : Exception(Message);


    /// <summary>
    /// A connection that carries messages. It sends what it is told to, right or wrong.
    /// </summary>
    public interface IWire
    {

        /// <summary>Send one frame.</summary>
        Task Send(WireKind Kind, ReadOnlyMemory<Byte> Payload, CancellationToken CancellationToken = default);

        /// <summary>Read the next message or control frame; null at the end.</summary>
        Task<WireFrame?> Receive(CancellationToken CancellationToken = default);

        /// <summary>Whether the transport has frames kept for extensions.</summary>
        Boolean HasExtensions { get; }

        /// <summary>Send a frame of a kind kept for extensions. False where the transport has none.</summary>
        Task<Boolean> SendExtension(Byte Kind, ReadOnlyMemory<Byte> Payload, CancellationToken CancellationToken = default);

        /// <summary>Let go of the connection.</summary>
        Task End();

    }


    /// <summary>
    /// The frames of RFC 6455, section 5, written from the RFC for this bench.
    /// </summary>
    public sealed class WebSocketWire(Stream   Stream,
                                      Boolean  IsClient) : IWire
    {

        private const Int64 MaxPayload = 4 * 1024 * 1024;

        public Boolean HasExtensions
            => false;

        #region Send(Kind, Payload)

        public async Task Send(WireKind Kind, ReadOnlyMemory<Byte> Payload, CancellationToken CancellationToken = default)
        {

            var opcode  = Kind switch {
                              WireKind.Text    => 0x1,
                              WireKind.Binary  => 0x2,
                              WireKind.Close   => 0x8,
                              WireKind.Ping    => 0x9,
                              WireKind.Pong    => 0xA,
                              _                => throw new ArgumentOutOfRangeException(nameof(Kind))
                          };

            using var frame = new MemoryStream();

            frame.WriteByte((Byte) (0x80 | opcode));

            var mask    = IsClient ? 0x80 : 0x00;
            var length  = new Byte[8];

            if      (Payload.Length < 126)
                frame.WriteByte((Byte) (mask | Payload.Length));

            else if (Payload.Length <= UInt16.MaxValue)
            {
                frame.WriteByte((Byte) (mask | 126));
                BinaryPrimitives.WriteUInt16BigEndian(length, (UInt16) Payload.Length);
                frame.Write(length, 0, 2);
            }

            else
            {
                frame.WriteByte((Byte) (mask | 127));
                BinaryPrimitives.WriteUInt64BigEndian(length, (UInt64) Payload.Length);
                frame.Write(length, 0, 8);
            }

            var payload = Payload.ToArray();

            if (IsClient)
            {

                var key = RandomNumberGenerator.GetBytes(4);

                frame.Write(key);

                for (var i = 0; i < payload.Length; i++)
                    payload[i] ^= key[i % 4];

            }

            frame.Write(payload);

            await Stream.WriteAsync(frame.ToArray(), CancellationToken);
            await Stream.FlushAsync(CancellationToken);

        }

        public Task<Boolean> SendExtension(Byte Kind, ReadOnlyMemory<Byte> Payload, CancellationToken CancellationToken = default)
            => Task.FromResult(false);

        #endregion

        #region Receive()

        private readonly MemoryStream  fragments      = new();
        private          WireKind?     fragmentsKind;

        public async Task<WireFrame?> Receive(CancellationToken CancellationToken = default)
        {
            while (true)
            {

                var head = new Byte[2];

                if (await Stream.ReadAtLeastAsync(head, 2, false, CancellationToken) < 2)
                    return null;

                var final   = (head[0] & 0x80) != 0;
                var opcode  =  head[0] & 0x0F;
                var masked  = (head[1] & 0x80) != 0;
                var length  = (Int64) (head[1] & 0x7F);

                if ((head[0] & 0x70) != 0)
                    throw new WireException("A reserved bit is set, and no extension was agreed.");

                if (masked == IsClient)
                    throw new WireException(IsClient ? "The server masked a frame." : "The client did not mask a frame.");

                if (length > 125)
                {

                    if (opcode >= 0x8)
                        throw new WireException("A control frame is longer than 125 bytes.");

                    var more = new Byte[length == 126 ? 2 : 8];

                    await Stream.ReadExactlyAsync(more, CancellationToken);

                    length = more.Length == 2
                                 ? BinaryPrimitives.ReadUInt16BigEndian(more)
                                 : BinaryPrimitives.ReadInt64BigEndian (more);

                    if (length is < 0 or > MaxPayload)
                        throw new WireException($"A frame claims {length} bytes.");

                }

                var key = new Byte[4];

                if (masked)
                    await Stream.ReadExactlyAsync(key, CancellationToken);

                var payload = new Byte[length];

                await Stream.ReadExactlyAsync(payload, CancellationToken);

                if (masked)
                    for (var i = 0; i < payload.Length; i++)
                        payload[i] ^= key[i % 4];

                switch (opcode)
                {

                    case 0x1 or 0x2 when fragmentsKind is not null:
                        throw new WireException("A new message began before the last fragment of the one before.");

                    case 0x0 when fragmentsKind is null:
                        throw new WireException("A fragment continues no message.");

                    case 0x0 or 0x1 or 0x2:

                        if (opcode != 0x0)
                            fragmentsKind = opcode == 0x1 ? WireKind.Text : WireKind.Binary;

                        fragments.Write(payload);

                        if (fragments.Length > MaxPayload)
                            throw new WireException("A message is too long for the bench.");

                        if (!final)
                            continue;

                        var message = new WireFrame(fragmentsKind!.Value, fragments.ToArray());

                        fragments.SetLength(0);
                        fragmentsKind = null;

                        return message;

                    case 0x8 or 0x9 or 0xA:

                        if (!final)
                            throw new WireException("A control frame is fragmented.");

                        return new WireFrame(opcode switch { 0x8 => WireKind.Close, 0x9 => WireKind.Ping, _ => WireKind.Pong }, payload);

                    default:
                        throw new WireException($"The opcode 0x{opcode:X} is reserved.");

                }

            }
        }

        #endregion

        public async Task End()
            => await Stream.DisposeAsync();

    }


    /// <summary>
    /// The frames of "OCPP over SSH", section 3.2, written from the paper for this bench.
    /// </summary>
    public sealed class SshWire(SshMuxChannel Channel) : IWire
    {

        public const Byte HELLO    = 0x01;
        public const Byte WELCOME  = 0x02;
        public const Byte REFUSED  = 0x03;

        private const UInt32 MaxPayload = 4 * 1024 * 1024;

        public Boolean HasExtensions
            => true;

        /// <summary>
        /// Send one frame of the given kind, whatever that is.
        /// </summary>
        public async Task SendRaw(Byte Kind, ReadOnlyMemory<Byte> Payload, CancellationToken CancellationToken = default)
        {

            var frame = new Byte[5 + Payload.Length];

            BinaryPrimitives.WriteUInt32BigEndian(frame, (UInt32) (1 + Payload.Length));
            frame[4] = Kind;
            Payload.CopyTo(frame.AsMemory(5));

            await Channel.SendDataAsync(frame, CancellationToken);

        }

        /// <summary>
        /// Read the next frame, whatever it is; null at the end.
        /// </summary>
        public async Task<(Byte Kind, Byte[] Payload)?> ReceiveRaw(CancellationToken CancellationToken = default)
        {

            var head = new Byte[5];

            if (await Channel.Input.ReadAtLeastAsync(head, 5, false, CancellationToken) < 5)
                return null;

            var length = BinaryPrimitives.ReadUInt32BigEndian(head);

            if (length is 0 or > MaxPayload + 1)
                throw new WireException($"A frame claims {length} bytes.");

            var payload = new Byte[length - 1];

            await Channel.Input.ReadExactlyAsync(payload, CancellationToken);

            return (head[4], payload);

        }

        public Task Send(WireKind Kind, ReadOnlyMemory<Byte> Payload, CancellationToken CancellationToken = default)

            => SendRaw(Kind switch {
                           WireKind.Text    => 0x10,
                           WireKind.Binary  => 0x11,
                           WireKind.Ping    => 0x20,
                           WireKind.Pong    => 0x21,
                           WireKind.Close   => 0x30,
                           _                => throw new ArgumentOutOfRangeException(nameof(Kind))
                       },
                       Payload,
                       CancellationToken);

        public async Task<Boolean> SendExtension(Byte Kind, ReadOnlyMemory<Byte> Payload, CancellationToken CancellationToken = default)
        {
            await SendRaw(Kind, Payload, CancellationToken);
            return true;
        }

        public async Task<WireFrame?> Receive(CancellationToken CancellationToken = default)
        {
            while (true)
            {

                if (await ReceiveRaw(CancellationToken) is not (Byte kind, Byte[] payload))
                    return null;

                if (kind >= 0x80)
                    continue;

                return new WireFrame(kind switch {
                                         0x10                        => WireKind.Text,
                                         0x11                        => WireKind.Binary,
                                         0x20                        => WireKind.Ping,
                                         0x21                        => WireKind.Pong,
                                         0x30                        => WireKind.Close,
                                         HELLO or WELCOME or REFUSED => WireKind.Handshake,
                                         _                           => WireKind.Other
                                     },
                                     payload);

            }
        }

        public async Task End()
            => await Channel.CloseAsync();

    }

}
