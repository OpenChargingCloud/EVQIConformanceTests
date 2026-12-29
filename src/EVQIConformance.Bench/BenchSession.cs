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
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

#endregion

namespace cloud.charging.open.EVQI.Conformance.Bench
{

    /// <summary>
    /// What an end of a connection does with a text that is not valid UTF-8. The bench itself is
    /// always right; the others are for the products the bench is tested with.
    /// </summary>
    public enum OnInvalidUTF8
    {
        CloseWith1007,
        CloseWith1002,
        Ignore
    }


    /// <summary>
    /// A connection of the bench once the handshake is over: it writes down what comes, answers every
    /// request as the protocol asks for - also one it has never heard of - and does wrong what it is told to.
    /// </summary>
    public sealed class BenchSession(IWire          Wire,
                                     Recorder       Recorder,
                                     Int32          Connection,
                                     BenchProtocol  Protocol,
                                     OnInvalidUTF8  InvalidUTF8  = OnInvalidUTF8.CloseWith1007)
    {

        #region Data

        private static readonly UTF8Encoding           strictUTF8  = new (false, true);
        private static readonly JsonSerializerOptions  written     = new () { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

        private readonly SemaphoreSlim                 writing     = new (1, 1);
        private readonly TaskCompletionSource          over        = new (TaskCreationOptions.RunContinuationsAsynchronously);
        private          Int32                         closeSent;

        /// <summary>
        /// The number of the connection in the transcript.
        /// </summary>
        public Int32  Connection   { get; } = Connection;

        /// <summary>
        /// Completes when the connection is over.
        /// </summary>
        public Task   Over         => over.Task;

        #endregion


        #region Run()

        /// <summary>
        /// Read until the connection is over.
        /// </summary>
        public async Task Run(CancellationToken CancellationToken = default)
        {
            try
            {

                while (await Wire.Receive(CancellationToken) is WireFrame frame)
                {
                    switch (frame.Kind)
                    {

                        case WireKind.Text:
                            if (!await TextReceived(frame.Payload, CancellationToken))
                                return;
                            break;

                        case WireKind.Binary:
                            Recorder.Add(Party.Product, Connection, EventKinds.Message, ("encoding", "binary"), ("bytes", Convert.ToHexString(frame.Payload)));
                            break;

                        case WireKind.Ping:
                            await Send(WireKind.Pong, frame.Payload, CancellationToken);
                            break;

                        case WireKind.Pong:
                            break;

                        case WireKind.Close:

                            Recorder.Add(Party.Product, Connection, EventKinds.Close,
                                         ("code",   frame.Payload.Length >= 2 ? BinaryPrimitives.ReadUInt16BigEndian(frame.Payload).ToString(CultureInfo.InvariantCulture) : null),
                                         ("reason", frame.Payload.Length >  2 ? Encoding.UTF8.GetString(frame.Payload.AsSpan(2))                                            : null));

                            if (Interlocked.Exchange(ref closeSent, 1) == 0)
                            {
                                await Send(WireKind.Close, frame.Payload.AsMemory(0, Math.Min(frame.Payload.Length, 2)), CancellationToken);
                                Recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", "close"));
                            }
                            else
                                Recorder.Add(Party.Bench,   Connection, EventKinds.Ended, ("how", "close"));

                            return;

                        default:
                            Recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", "a frame that has no place after the handshake"));
                            return;

                    }
                }

                Recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", "end of the stream"));

            }
            catch (OperationCanceledException)
            {
                Recorder.Add(Party.Bench,   Connection, EventKinds.Ended, ("how", "the bench stopped"));
            }
            catch (Exception e)
            {
                Recorder.Add(Party.Product, Connection, EventKinds.Ended, ("how", $"{e.GetType().Name}: {e.Message}"));
            }
            finally
            {

                try
                {
                    await Wire.End();
                }
                catch (Exception)
                { }

                over.TrySetResult();

            }
        }

        #endregion

        #region (private) TextReceived(Bytes)

        /// <returns>False where the connection is to end here.</returns>
        private async Task<Boolean> TextReceived(Byte[] Bytes, CancellationToken CancellationToken)
        {

            String text;

            try
            {
                text = strictUTF8.GetString(Bytes);
            }
            catch (DecoderFallbackException)
            {

                Recorder.Add(Party.Product, Connection, EventKinds.Message, ("encoding", "text"), ("valid", "false"), ("bytes", Convert.ToHexString(Bytes)));

                if (InvalidUTF8 == OnInvalidUTF8.Ignore)
                    return true;

                await Close((UInt16) (InvalidUTF8 == OnInvalidUTF8.CloseWith1007 ? 1007 : 1002), "invalid UTF-8", CancellationToken);

                Recorder.Add(Party.Bench, Connection, EventKinds.Ended, ("how", "close"));

                return false;

            }

            JsonNode? json = null;

            try
            {
                json = JsonNode.Parse(text);
            }
            catch (JsonException)
            { }

            var message = json as JsonArray;

            var type    = message?.Count > 1 && message[0] is JsonValue first  && first. TryGetValue<Int32> (out var number) ? number : (Int32?) null;
            var id      = message?.Count > 1 && message[1] is JsonValue second && second.TryGetValue<String>(out var said)   ? said   : null;
            var action  = type == 2 && message!.Count > 2 && message[2] is JsonValue third && third.TryGetValue<String>(out var name) ? name : null;

            Recorder.Add(Party.Product, Connection, EventKinds.Message,
                         ("encoding",  "text"),
                         ("valid",     "true"),
                         ("type",      type?.ToString(CultureInfo.InvariantCulture)),
                         ("id",        type == 2      ? id : null),
                         ("answers",   type is 3 or 4 ? id : null),
                         ("action",    action),
                         ("text",      text));

            if (Protocol.AnswerTo(json) is JsonArray answer)
                await SendText(answer, CancellationToken, ("answers", id));

            return true;

        }

        #endregion

        #region (private) Send(Kind, Payload) / SendText(Text, Data)

        private async Task Send(WireKind Kind, ReadOnlyMemory<Byte> Payload, CancellationToken CancellationToken)
        {

            await writing.WaitAsync(CancellationToken);

            try
            {
                await Wire.Send(Kind, Payload, CancellationToken);
            }
            finally
            {
                writing.Release();
            }

        }

        // Written down before it is sent: the answer must never stand before the question.
        private async Task SendText(JsonNode Message, CancellationToken CancellationToken, params (String, String?)[] Data)
        {

            var text = Message.ToJsonString(written);

            Recorder.Add(Party.Bench, Connection, EventKinds.Message, [ ("encoding", "text"), ("valid", "true"), .. Data, ("text", text) ]);

            await Send(WireKind.Text, Encoding.UTF8.GetBytes(text), CancellationToken);

        }

        #endregion

        #region Ask(Id, Action, Payload, Timeout) / Request(...) / Say(Message, Probe, Answers)

        /// <summary>
        /// Send a request, and wait for its answer: a result or an error.
        /// </summary>
        public async Task<Boolean> Ask(String             Id,
                                       String             Action,
                                       JsonObject         Payload,
                                       TimeSpan           Timeout,
                                       CancellationToken  CancellationToken = default)

            => await Request(Id, Action, Payload, null, Timeout, CancellationToken) is not null;


        /// <summary>
        /// Send a request, right or wrong, and return its answer; null where there was none.
        /// </summary>
        /// <param name="Payload">The payload; null for a request that has none at all, which is wrong.</param>
        /// <param name="Probe">What is special about it, where it is one the product is tested with.</param>
        public async Task<TranscriptEvent?> Request(String             Id,
                                                    String             Action,
                                                    JsonNode?          Payload,
                                                    String?            Probe,
                                                    TimeSpan           Timeout,
                                                    CancellationToken  CancellationToken = default)
        {

            var request = new JsonArray(2, Id, Action);

            if (Payload is not null)
                request.Add(Payload);

            try
            {
                await SendText(request, CancellationToken, ("id", Id), ("action", Action), ("probe", Probe));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                return null;
            }

            return await Recorder.WaitFor(happened => happened.Connection == Connection &&
                                                      (happened.Kind == EventKinds.Ended ||
                                                       (happened.Is(EventKinds.Message, Party.Product) && happened["answers"] == Id)),
                                          Timeout,
                                          CancellationToken) is { Kind: EventKinds.Message } answer
                       ? answer
                       : null;

        }


        /// <summary>
        /// Send something no answer is expected to.
        /// </summary>
        /// <param name="Probe">What is special about it.</param>
        /// <param name="Answers">The id it answers, where it is an answer.</param>
        public async Task Say(JsonNode           Message,
                              String             Probe,
                              String?            Answers,
                              CancellationToken  CancellationToken = default)
        {
            try
            {
                await SendText(Message, CancellationToken, ("answers", Answers), ("probe", Probe));
            }
            catch (Exception e) when (e is not OperationCanceledException)
            { }
        }

        #endregion

        #region SendInvalidUTF8()

        /// <summary>
        /// Send a request whose text is not valid UTF-8: 0xC3 begins a character of two bytes, and
        /// 0x28 does not go on with it. The rest of it is a request as any other.
        /// </summary>
        public async Task SendInvalidUTF8(CancellationToken CancellationToken = default)
        {

            Byte[] bytes = [
                .. Encoding.ASCII.GetBytes($"[2,\"evqi-invalid-1\",\"{Protocol.HarmlessAction}\",{{\"vendorId\":\"org.evqi.conformance\",\"data\":\""),
                0xC3, 0x28,
                .. "\"}]"u8
            ];

            Recorder.Add(Party.Bench, Connection, EventKinds.Message, ("encoding", "text"), ("valid", "false"), ("bytes", Convert.ToHexString(bytes)));

            await Send(WireKind.Text, bytes, CancellationToken);

        }

        #endregion

        #region SendExtension()

        /// <summary>
        /// Send a frame of a kind kept for extensions.
        /// </summary>
        /// <returns>False where the transport has none.</returns>
        public async Task<Boolean> SendExtension(Byte Kind, CancellationToken CancellationToken = default)
        {

            if (!Wire.HasExtensions)
                return false;

            Recorder.Add(Party.Bench, Connection, EventKinds.ExtensionFrame, ("kind", $"0x{Kind:X2}"));

            await writing.WaitAsync(CancellationToken);

            try
            {
                return await Wire.SendExtension(Kind, "evqi"u8.ToArray(), CancellationToken);
            }
            finally
            {
                writing.Release();
            }

        }

        #endregion

        #region Close(Code, Reason)

        /// <summary>
        /// End the connection as it should be: a close frame, and no waiting for its answer.
        /// </summary>
        public async Task Close(UInt16             Code,
                                String             Reason,
                                CancellationToken  CancellationToken = default)
        {

            if (Interlocked.Exchange(ref closeSent, 1) != 0)
                return;

            var reason   = Encoding.UTF8.GetBytes(Reason);
            var payload  = new Byte[2 + reason.Length];

            BinaryPrimitives.WriteUInt16BigEndian(payload, Code);
            reason.CopyTo(payload, 2);

            Recorder.Add(Party.Bench, Connection, EventKinds.Close, ("code", Code.ToString(CultureInfo.InvariantCulture)), ("reason", Reason));

            try
            {
                await Send(WireKind.Close, payload, CancellationToken);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            { }

        }

        /// <summary>
        /// End the connection, and wait until it is over.
        /// </summary>
        public async Task CloseAndWait(UInt16 Code, String Reason)
        {

            await Close(Code, Reason);

            if (await Task.WhenAny(Over, Task.Delay(TimeSpan.FromSeconds(2))) != Over)
            {

                Recorder.Add(Party.Bench, Connection, EventKinds.Ended, ("how", "the answer to the close did not come"));

                try
                {
                    await Wire.End();
                }
                catch (Exception)
                { }

            }

        }

        #endregion

    }

}
