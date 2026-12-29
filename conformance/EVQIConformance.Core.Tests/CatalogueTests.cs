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

using NUnit.Framework;

#endregion

namespace cloud.charging.open.EVQI.Conformance.Tests
{

    /// <summary>
    /// The catalogue is complete, and nothing in it is without a monitor.
    /// </summary>
    [TestFixture]
    public class CatalogueTests
    {

        internal static readonly Catalogue Catalogue = Catalogue.Load(Path.Combine(AppContext.BaseDirectory, "catalogue", "EVQI-NET.yaml"));

        [Test]
        public void EveryRequirementIsComplete()
        {
            Assert.Multiple(() => {

                Assert.That(Catalogue.Requirements.Select(requirement => requirement.Id), Is.Unique);

                foreach (var requirement in Catalogue.Requirements)
                {
                    Assert.That(requirement.Id,         Does.Match(@"^EVQI-NET(-[A-Z]+)+-\d\d$"),          requirement.Id);
                    Assert.That(requirement.Level,      Is.AnyOf("must", "should"),                        requirement.Id);
                    Assert.That(requirement.Transport,  Is.AnyOf("wss", "ssh", "any"),                     requirement.Id);
                    Assert.That(requirement.Protocol,   Is.AnyOf("ocpp", "ocpi", "any"),                   requirement.Id);
                    Assert.That(requirement.Retest,     Is.AnyOf("N1", "N2", "N3", "N4"),                  requirement.Id);
                    Assert.That(requirement.Roles,      Is.Not.Empty.And.SubsetOf(new[] { "client", "server" }), requirement.Id);
                    Assert.That(requirement.Within,     Is.Positive,                                       requirement.Id);
                    Assert.That(requirement.Source,     Is.Not.Empty,                                      requirement.Id);
                }

            });
        }

        /// <summary>
        /// Both languages say how much is asked for: what is a MUST in one is one in the other.
        /// </summary>
        [Test]
        public void BothLanguagesAskForTheSame()
        {

            static Int32 count(String Text, params String[] Words)
                => Text.Split([ ' ', ',', '.' ]).Count(Words.Contains);

            Assert.Multiple(() => {
                foreach (var requirement in Catalogue.Requirements)
                {
                    Assert.That(requirement.En,                      Is.Not.Empty,                                          requirement.Id);
                    Assert.That(requirement.De,                      Is.Not.Empty,                                          requirement.Id);
                    Assert.That(count(requirement.De, "MUSS", "DARF"), Is.EqualTo(count(requirement.En, "MUST")),             requirement.Id);
                    Assert.That(count(requirement.De, "SOLLTE"),       Is.EqualTo(count(requirement.En, "SHOULD")),           requirement.Id);
                    Assert.That(requirement.En,                      Does.Contain(requirement.Level.ToUpperInvariant()),     requirement.Id);
                }
            });

        }

        [Test]
        public void EveryRequirementHasAMonitor_AndEveryMonitorARequirement()
            => Assert.That(TransportMonitors.Ids, Is.EquivalentTo(Catalogue.Requirements.Select(requirement => requirement.Id)));

        [Test]
        public void AMisspeltPropertyIsAnError()
            => Assert.That(() => Catalogue.Parse("format: evqi-catalogue/1\nmodule: X\nrequirements:\n  - id: X\n    levle: must\n"), Throws.Exception);

    }

}
