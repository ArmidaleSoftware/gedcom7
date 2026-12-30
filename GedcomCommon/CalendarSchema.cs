// Copyright (c) Armidale Software
// SPDX-License-Identifier: MIT
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using YamlDotNet.RepresentationModel;

namespace GedcomCommon
{
    public class CalendarSchema
    {
        public string Uri { get; private set; }
        public string Label { get; private set; }
        public string StandardTag { get; private set; }
        public override string ToString() => this.Label;
        public List<string> MonthUris { get; private set; }
        public List<string> MonthTags { get; private set; }
        public List<string> Epochs { get; private set; }
        CalendarSchema(Dictionary<object, object> dictionary)
        {
            this.Uri = dictionary["uri"] as string;
            this.Label = dictionary["label"] as string;
            this.StandardTag = dictionary["standard tag"] as string;
            this.Epochs = new List<string>();
            GedcomStructureSchema.AddStrings(this.Epochs, dictionary["epochs"] as List<Object>);
            this.MonthUris = new List<string>();
            GedcomStructureSchema.AddStrings(this.MonthUris, dictionary["months"] as List<Object>);

            this.MonthTags = new List<string>();
            foreach (var uri in this.MonthUris)
            {
                MonthSchema value = MonthSchema.GetMonth(uri);
                if (value != null)
                {
                    this.MonthTags.Add(value.StandardTag);
                    continue;
                }
            }
        }

        static readonly Dictionary<GedcomVersion, Dictionary<string, CalendarSchema>> s_CalendarsByVersion = new Dictionary<GedcomVersion, Dictionary<string, CalendarSchema>>();

        public static void LoadAll(GedcomVersion version, string gedcomRegistriesPath)
        {
            if (s_CalendarsByVersion.ContainsKey(version))
            {
                return;
            }
            MonthSchema.LoadAll(gedcomRegistriesPath);
            if (version == GedcomVersion.V551)
            {
                s_CalendarsByVersion.Add(version, new Dictionary<string, CalendarSchema>());
                return;
            }

            // Read the manifest file to get the list of calendar files for this version.
            var calendarFiles = GedcomStructureSchema.LoadManifestFilenames(gedcomRegistriesPath, version, "calendar/standard/");

            var path = Path.Combine(gedcomRegistriesPath, "calendar/standard");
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
            var calendars = new Dictionary<string, CalendarSchema>();
            foreach (string filename in files)
            {
                // Only load files that are in the manifest.
                var justFilename = Path.GetFileName(filename);
                if (!calendarFiles.Contains(justFilename))
                {
                    continue;
                }

                var yamlStream = new YamlStream();
                using var reader = new StreamReader(filename);
                yamlStream.Load(reader);
                var mapping = (YamlMappingNode)yamlStream.Documents[0].RootNode;
                var dictionary = GedcomStructureSchema.YamlNodeToDictionary(mapping);
                var schema = new CalendarSchema(dictionary);
                calendars.Add(schema.StandardTag, schema);
            }
            s_CalendarsByVersion.Add(version, calendars);
        }

        public static void AddOldCalendar(Dictionary<object, object> dictionary)
        {
            var schema = new CalendarSchema(dictionary);
            s_CalendarsByVersion[GedcomVersion.V551].Add(schema.StandardTag, schema);
        }

        public static bool IsValidCalendarTag(GedcomVersion version, string tag) => s_CalendarsByVersion[version].ContainsKey(tag);

        public static CalendarSchema GetCalendarByTag(GedcomVersion version, string tag) =>
            s_CalendarsByVersion[version].TryGetValue(tag, out var schema) ? schema : null;

        public bool IsValidMonth(string value)
        {
            return this.MonthTags.Contains(value);
        }

        public bool IsValidEpoch(string value)
        {
            return this.Epochs.Contains(value);
        }
    }
}
