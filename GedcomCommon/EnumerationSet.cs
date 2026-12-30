// Copyright (c) Armidale Software
// SPDX-License-Identifier: MIT
using System;
using System.Collections.Generic;
using System.IO;
using YamlDotNet.RepresentationModel;

namespace GedcomCommon
{
    public class EnumerationSet
    {
        public string Uri { get; private set; }
        public override string ToString() => this.Uri;
        public List<string> ValueUris { get; private set; }
        public List<string> ValueTags { get; private set; }
        EnumerationSet(Dictionary<object, object> dictionary)
        {
            this.Uri = dictionary["uri"] as string;
            this.ValueUris = new List<string>();
            GedcomStructureSchema.AddStrings(this.ValueUris, dictionary["enumeration values"] as List<Object>);

            this.ValueTags = new List<string>();
            foreach (var uri in this.ValueUris)
            {
                // First try an enumeration value.
                EnumerationValue value = EnumerationValue.GetEnumerationValue(uri);
                if (value != null)
                {
                    this.ValueTags.Add(value.StandardTag);
                    continue;
                }

                // Now try a structure URI.
                GedcomStructureSchema schema = GedcomStructureSchema.GetSchema(uri);
                if (schema != null)
                {
                    this.ValueTags.Add(schema.StandardTag);
                }
            }
        }

        static readonly Dictionary<GedcomVersion, Dictionary<string, EnumerationSet>> s_EnumerationSetsByVersion = new Dictionary<GedcomVersion, Dictionary<string, EnumerationSet>>();

        /// <summary>
        /// Loads all enumeration values and standard enumeration sets for the specified GEDCOM version.
        /// </summary>
        /// <param name="version">The GEDCOM version whose enumeration-set definitions are loaded.</param>
        /// <param name="gedcomRegistriesPath">The path containing the GEDCOM registries files.</param>
        public static void LoadAll(GedcomVersion version, string gedcomRegistriesPath)
        {
            if (s_EnumerationSetsByVersion.ContainsKey(version))
            {
                return;
            }
            if (version == GedcomVersion.V551)
            {
                s_EnumerationSetsByVersion.Add(version, new Dictionary<string, EnumerationSet>());
                return;
            }
            EnumerationValue.LoadAll(gedcomRegistriesPath);

            // Read the manifest file to get the list of enumeration-set files for this version.
            var enumSetFiles = GedcomStructureSchema.LoadManifestFilenames(gedcomRegistriesPath, version, "enumeration-set/standard/");

            var path = Path.Combine(gedcomRegistriesPath, "enumeration-set", "standard");
            string[] files;
            try
            {
                files = Directory.GetFiles(path);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.Message);
                return;
            }
            var enumerationSets = new Dictionary<string, EnumerationSet>();
            foreach (string filename in files)
            {
                // Only load files that are in the manifest.
                var justFilename = Path.GetFileName(filename);
                if (!enumSetFiles.Contains(justFilename))
                {
                    continue;
                }

                var yamlStream = new YamlStream();
                using var reader = new StreamReader(filename);
                yamlStream.Load(reader);
                var mapping = (YamlMappingNode)yamlStream.Documents[0].RootNode;
                var dictionary = GedcomStructureSchema.YamlNodeToDictionary(mapping);
                var schema = new EnumerationSet(dictionary);
                enumerationSets.Add(schema.Uri, schema);
            }
            s_EnumerationSetsByVersion.Add(version, enumerationSets);
        }

        public static EnumerationSet GetEnumerationSet(GedcomVersion version, string uri) => s_EnumerationSetsByVersion[version][uri];

        public bool IsValidValue(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return false;
            }
            return this.ValueTags.Contains(value) || value.StartsWith('_');
        }
    }
}
