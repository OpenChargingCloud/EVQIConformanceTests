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

using System.Diagnostics;

#endregion

namespace cloud.charging.open.EVQI.Conformance
{

    /// <summary>
    /// Writes down what happens during a run, on one monotonic clock.
    /// </summary>
    public sealed class Recorder(String         Product,
                                 String         Role,
                                 String         Transport,
                                 String         Case,
                                 String         Protocol   = "ocpp")
    {

        private readonly Lock                   writing       = new();
        private readonly Int64                  started       = Stopwatch.GetTimestamp();
        private readonly RunInfo                run           = new (Product, Role, Transport, Case, DateTimeOffset.UtcNow, Protocol);
        private readonly List<TranscriptEvent>  events        = [];
        private readonly HashSet<Int32>         ended         = [];
        private          Int32                  connections;

        /// <summary>"wss" or "ssh".</summary>
        public String Transport
            => run.Transport;

        /// <summary>
        /// A number for a new connection.
        /// </summary>
        public Int32 NewConnection()
            => Interlocked.Increment(ref connections);

        /// <summary>
        /// Write something down. What happens after a connection ended is still written down; that it
        /// ended is written once, by whoever ended it first.
        /// </summary>
        public TranscriptEvent? Add(Party                                  By,
                                    Int32                                  Connection,
                                    String                                 Kind,
                                    params (String Name, String? Value)[]  Data)
        {
            lock (writing)
            {

                if (Kind == EventKinds.Ended && !ended.Add(Connection))
                    return null;

                var happened = new TranscriptEvent(
                                   events.Count + 1,
                                   Stopwatch.GetElapsedTime(started),
                                   By,
                                   Connection,
                                   Kind,
                                   Data.Where       (pair => pair.Value is not null).
                                        ToDictionary(pair => pair.Name, pair => pair.Value!)
                               );

                events.Add(happened);

                return happened;

            }
        }

        /// <summary>
        /// What has happened so far.
        /// </summary>
        public IReadOnlyList<TranscriptEvent> Events
        {
            get
            {
                lock (writing)
                    return [.. events];
            }
        }

        /// <summary>
        /// Wait until something happened, and return the first of it; null where it did not in time.
        /// </summary>
        public async Task<TranscriptEvent?> WaitFor(Func<TranscriptEvent, Boolean>  Condition,
                                                    TimeSpan                        Timeout,
                                                    CancellationToken               CancellationToken = default)
        {

            var since = Stopwatch.GetTimestamp();

            while (true)
            {

                if (Events.FirstOrDefault(Condition) is TranscriptEvent happened)
                    return happened;

                if (Stopwatch.GetElapsedTime(since) > Timeout)
                    return null;

                await Task.Delay(10, CancellationToken);

            }

        }

        /// <summary>
        /// Stop watching.
        /// </summary>
        public Transcript Finish()
        {
            lock (writing)
                return new Transcript(run, [.. events], Stopwatch.GetElapsedTime(started));
        }

    }

}
