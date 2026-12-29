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

using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

#endregion

namespace cloud.charging.open.EVQI.Conformance
{

    /// <summary>
    /// A requirement of the catalogue.
    /// </summary>
    public sealed class Requirement
    {

        /// <summary>Its id, e.g. "EVQI-NET-WS-01".</summary>
        public String        Id         { get; set; } = "";

        /// <summary>"must" or "should".</summary>
        public String        Level      { get; set; } = "";

        /// <summary>The roles of the products it is about: "client", "server".</summary>
        public List<String>  Roles      { get; set; } = [];

        /// <summary>"wss" or "ssh", or "any" where it is about both.</summary>
        public String        Transport  { get; set; } = "";

        /// <summary>"ocpp" or "ocpi", or "any" where it is about whatever is spoken.</summary>
        public String        Protocol   { get; set; } = "any";

        /// <summary>How a user tests it again: "N1" to "N4".</summary>
        public String        Retest     { get; set; } = "";

        /// <summary>The seconds the bench gives the product.</summary>
        public Double        Within     { get; set; }

        /// <summary>What the bench does wrong to test it; none where the control run decides it.</summary>
        public List<String>  Cases      { get; set; } = [];

        /// <summary>Where it comes from.</summary>
        public List<String>  Source     { get; set; } = [];

        /// <summary>The normative text.</summary>
        public String        En         { get; set; } = "";

        /// <summary>The German translation.</summary>
        public String        De         { get; set; } = "";

        /// <summary>
        /// Whether it is about a product of this role, over this transport, speaking this protocol.
        /// </summary>
        public Boolean IsAbout(String Role, String Transport, String Protocol)
            => Roles.Contains(Role) &&
               (this.Transport == "any" || this.Transport == Transport) &&
               (this.Protocol  == "any" || this.Protocol  == Protocol);

        public override String ToString()
            => Id;

    }


    /// <summary>
    /// The requirements of a module.
    /// </summary>
    public sealed class Catalogue
    {

        /// <summary>The name and version of the format.</summary>
        public const String FormatName = "evqi-catalogue/1";

        public String             Format        { get; set; } = "";
        public String             Module        { get; set; } = "";
        public String             Version       { get; set; } = "";
        public List<Requirement>  Requirements  { get; set; } = [];

        /// <summary>
        /// The requirement of the given id.
        /// </summary>
        public Requirement this[String Id]
            => Requirements.Single(requirement => requirement.Id == Id);

        /// <summary>
        /// Read a catalogue. A property nobody knows is an error: a misspelt one would otherwise be
        /// a requirement that quietly says less than it seems to.
        /// </summary>
        public static Catalogue Parse(String YAML)
        {

            var catalogue = new DeserializerBuilder().
                                WithNamingConvention(CamelCaseNamingConvention.Instance).
                                WithDuplicateKeyChecking().
                                Build().
                                Deserialize<Catalogue>(YAML);

            return catalogue.Format == FormatName
                       ? catalogue
                       : throw new FormatException($"This is no catalogue of the format '{FormatName}'.");

        }

        /// <summary>
        /// Read a catalogue from a file.
        /// </summary>
        public static Catalogue Load(String Path)
            => Parse(File.ReadAllText(Path));

    }

}
