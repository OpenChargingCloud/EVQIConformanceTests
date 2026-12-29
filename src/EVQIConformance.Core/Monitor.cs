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

namespace cloud.charging.open.EVQI.Conformance
{

    /// <summary>
    /// What a monitor says about a transcript.
    /// </summary>
    public enum Verdict
    {

        /// <summary>The requirement was put to the test, and held.</summary>
        Pass,

        /// <summary>The requirement was violated; the evidence shows where.</summary>
        Fail,

        /// <summary>The transcript does not decide it: what triggers the requirement never came, or the bench stopped watching too early. This is not a pass.</summary>
        Inconclusive,

        /// <summary>The requirement is not about a product of this role or transport.</summary>
        NotApplicable,

        /// <summary>The bench failed, not the product.</summary>
        Error

    }


    /// <summary>
    /// A verdict and what it rests on.
    /// </summary>
    /// <param name="Verdict">The verdict.</param>
    /// <param name="Reason">Why, in one sentence.</param>
    /// <param name="Evidence">The events it rests on.</param>
    public sealed record Judgement(Verdict                         Verdict,
                                   String                          Reason,
                                   IReadOnlyList<TranscriptEvent>  Evidence)
    {

        public override String ToString()
            => String.Join(Environment.NewLine, [ $"{Verdict}: {Reason}", .. Evidence.Select(happened => $"    {happened}") ]);

    }


    /// <summary>
    /// A rule over a transcript: when A happens, B follows on the same connection within a time, and C
    /// never comes. Whatever is none of A, B and C does not touch it - that is how a message of a
    /// vendor, wherever it comes, changes no verdict.
    /// </summary>
    public sealed record ResponseRule
    {

        /// <summary>
        /// A: what triggers the rule.
        /// </summary>
        public required Func<TranscriptEvent, Boolean>                    When          { get; init; }

        /// <summary>
        /// B: what has to follow, given A.
        /// </summary>
        public required Func<TranscriptEvent, TranscriptEvent, Boolean>   Then          { get; init; }

        /// <summary>
        /// Within which time B has to follow A.
        /// </summary>
        public required TimeSpan                                          Within        { get; init; }

        /// <summary>
        /// C: what must not come after A on the same connection, given A.
        /// </summary>
        public Func<TranscriptEvent, TranscriptEvent, Boolean>?           Never         { get; init; }

        /// <summary>
        /// What is wrong with this B, or null where nothing is.
        /// </summary>
        public Func<TranscriptEvent, String?>?                            Complaint     { get; init; }

        /// <summary>
        /// D: what has to stand before A on the same connection, or A proves nothing. A product that
        /// refuses everything would otherwise pass every test about what it has to refuse.
        /// </summary>
        public Func<TranscriptEvent, Boolean>?                            Proof         { get; init; }

        /// <summary>What A is, in words, for the reason of a verdict.</summary>
        public required String                                            WhenText      { get; init; }

        /// <summary>What B is, in words.</summary>
        public required String                                            ThenText      { get; init; }

        /// <summary>What C is, in words.</summary>
        public String                                                     NeverText     { get; init; } = "";

        /// <summary>What D is, in words.</summary>
        public String                                                     ProofText     { get; init; } = "";


        #region Judge(Transcript)

        /// <summary>
        /// Judge a transcript by this rule. Every A has to be followed: the first violation decides, then
        /// the first open end, and a pass needs at least one A.
        /// </summary>
        public Judgement Judge(Transcript Transcript)
        {

            var        triggers  = Transcript.Events.Where(When).ToArray();
            var        followed  = new List<TranscriptEvent>();
            Judgement? open      = null;

            foreach (var trigger in triggers)
            {

                if (Proof is not null &&
                    !Transcript.Events.Any(happened => happened.Connection == trigger.Connection && happened.Number < trigger.Number && Proof(happened)))
                {
                    open ??= new Judgement(Verdict.Inconclusive, $"Nothing follows from {WhenText}: before it, {ProofText} is missing.", [ trigger ]);
                    continue;
                }

                var later   = Transcript.Events.Where(happened => happened.Connection == trigger.Connection && happened.Number > trigger.Number).ToArray();
                var worst   = Never is not null ? later.FirstOrDefault(happened => Never(trigger, happened)) : null;

                if (worst is not null)
                    return new Judgement(Verdict.Fail, $"After {WhenText} came {NeverText}.", [ trigger, worst ]);

                var answer  = later.FirstOrDefault(happened => Then(trigger, happened));

                if (answer is not null && answer.At - trigger.At <= Within)
                {

                    if (Complaint?.Invoke(answer) is String complaint)
                        return new Judgement(Verdict.Fail, complaint, [ trigger, answer ]);

                    followed.Add(trigger);
                    followed.Add(answer);

                }

                else if (answer is not null)
                    return new Judgement(Verdict.Fail, $"After {WhenText}, {ThenText} came only after {(answer.At - trigger.At).TotalSeconds:0.0} s, and not within {Within.TotalSeconds:0.#} s.", [ trigger, answer ]);

                else if (Transcript.End - trigger.At >= Within)
                    return new Judgement(Verdict.Fail, $"After {WhenText}, {ThenText} did not come within {Within.TotalSeconds:0.#} s.", [ trigger ]);

                else
                    open ??= new Judgement(Verdict.Inconclusive, $"The bench stopped watching before {ThenText} had to come.", [ trigger ]);

            }

            return open ?? (triggers.Length == 0
                                ? new Judgement(Verdict.Inconclusive, $"Not observed: {WhenText} never came.", [])
                                : new Judgement(Verdict.Pass,         $"After {WhenText} came {ThenText}.",    followed));

        }

        #endregion

    }

}
