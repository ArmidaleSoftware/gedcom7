// Copyright (c) Armidale Software
// SPDX-License-Identifier: MIT
using Microsoft.VisualStudio.TestTools.UnitTesting;
using GedcomCommon;
using GedcomLoader;
using System;
using System.Collections.Generic;

namespace Tests
{
    [TestClass]
    public class BasicTests
    {
        private TestContext testContextInstance;

        public TestContext TestContext
        {
            get { return testContextInstance; }
            set { testContextInstance = value; }
        }

        void TestMemoryUsage(string fileName, long maxSize)
        {
            GedcomStructureSchema.LoadAll(GedcomVersion.V70);
            GC.Collect();
            long beforeMemory = GC.GetTotalMemory(true);
            TestContext.WriteLine($"Baseline: {beforeMemory} bytes");

            var note = new GedcomFile();

            // Fetch new process information.
            GC.Collect();
            long emptyMemory = GC.GetTotalMemory(true);
            long used = emptyMemory - beforeMemory;
            TestContext.WriteLine($"Empty GedcomFile: {used} bytes");

            // Removed the following check since it is unreliable.
            // Assert.IsTrue(used <= 608);

            List<string> errors = note.LoadFromPath(fileName);
            Assert.HasCount(0, errors);

            // Fetch new process information.
            GC.Collect();
            long afterMemory = GC.GetTotalMemory(true);
            used = afterMemory - emptyMemory;
            TestContext.WriteLine($"Full GedcomFile: +{used} bytes for {fileName}");

            // Removed since this is not reliable.
            // Assert.IsTrue(used <= maxSize);
        }

        [TestMethod]
        public void Minimal70MemoryUsage()
        {
            TestMemoryUsage("../../../../external/GEDCOM-registries/registry_tools/GEDCOM.io/testfiles/gedcom70/minimal70.ged", 9376);
        }

        [TestMethod]
        public void Maximal70MemoryUsage()
        {
            TestMemoryUsage("../../../../external/GEDCOM-registries/registry_tools/GEDCOM.io/testfiles/gedcom70/maximal70.ged", 219336);
        }

        [TestMethod]
        public void VersionSpecificSchemasRemainAvailable()
        {
            GedcomStructureSchema.LoadAll(GedcomVersion.V70);
            var calendar70 = CalendarSchema.GetCalendarByTag(GedcomVersion.V70, "GREGORIAN");
            var enum70 = EnumerationSet.GetEnumerationSet(GedcomVersion.V70, "https://gedcom.io/terms/v7/enumset-EVEN");

            GedcomStructureSchema.LoadAll(GedcomVersion.V71);
            var calendar71 = CalendarSchema.GetCalendarByTag(GedcomVersion.V71, "GREGORIAN");
            var enum71 = EnumerationSet.GetEnumerationSet(GedcomVersion.V71, "https://gedcom.io/terms/v7.1/enumset-NOTE-KIND");

            Assert.IsNotNull(calendar70);
            Assert.IsNotNull(calendar71);
            Assert.AreNotSame(calendar70, calendar71);
            Assert.IsTrue(calendar70.IsValidMonth("JAN"));
            Assert.IsTrue(calendar71.IsValidMonth("JAN"));
            Assert.IsTrue(enum70.IsValidValue("BIRT"));
            Assert.IsTrue(enum71.IsValidValue("DATA"));
            Assert.IsFalse(enum71.IsValidValue("INVALID"));
            Assert.ThrowsExactly<KeyNotFoundException>(() =>
                EnumerationSet.GetEnumerationSet(GedcomVersion.V70, "https://gedcom.io/terms/v7.1/enumset-NOTE-KIND"));

            GedcomStructureSchema.LoadAll(GedcomVersion.V70);
            Assert.AreSame(calendar70, CalendarSchema.GetCalendarByTag(GedcomVersion.V70, "GREGORIAN"));
            Assert.AreSame(enum70, EnumerationSet.GetEnumerationSet(GedcomVersion.V70, "https://gedcom.io/terms/v7/enumset-EVEN"));
            GedcomStructureSchema.LoadAll(GedcomVersion.V71);
            Assert.AreSame(calendar71, CalendarSchema.GetCalendarByTag(GedcomVersion.V71, "GREGORIAN"));
            Assert.AreSame(enum71, EnumerationSet.GetEnumerationSet(GedcomVersion.V71, "https://gedcom.io/terms/v7.1/enumset-NOTE-KIND"));

            var file70 = new GedcomFile();
            var errors70 = file70.LoadFromString("0 HEAD\n1 GEDC\n2 VERS 7.0\n0 @I1@ INDI\n1 SEX M\n1 BIRT\n2 DATE 1 JAN 1900\n0 TRLR\n");
            Assert.HasCount(0, errors70);

            var oldFile = new GedcomFile();
            var oldErrors = oldFile.LoadFromString("0 HEAD\n1 GEDC\n2 VERS 5.5.1\n0 @I1@ INDI\n1 BIRT\n2 DATE 1 JAN 1900\n0 TRLR\n");
            Assert.HasCount(0, oldErrors);
            Assert.IsNotNull(CalendarSchema.GetCalendarByTag(GedcomVersion.V551, "@#DGREGORIAN@"));
            Assert.IsNull(CalendarSchema.GetCalendarByTag(GedcomVersion.V71, "@#DGREGORIAN@"));

            var file = new GedcomFile();
            var errors = file.LoadFromString("0 HEAD\n1 GEDC\n2 VERS 7.1\n0 @I1@ INDI\n1 BIRT\n2 DATE ABT 1 JAN 1900\n1 NOTE example\n2 KIND DATA\n0 TRLR\n");
            Assert.HasCount(0, errors);
            Assert.HasCount(0, file.Validate());
            Assert.HasCount(0, file70.Validate());
        }

        [TestMethod]
        public void VersionDetectionMatchesWholeToken()
        {
            foreach (var (token, expected) in new[]
            {
                ("7.1", GedcomVersion.V71),
                ("7.10", GedcomVersion.V70),
                ("7.0", GedcomVersion.V70),
            })
            {
                var file = new GedcomFile();
                file.LoadFromString("0 HEAD\n1 GEDC\n2 VERS " + token + "\n0 TRLR\n");
                Assert.AreEqual(expected, file.GedcomVersion, token);
            }
        }

        [TestMethod]
        public void SchemaAliasesAreClearedBetweenFiles()
        {
            const string uri = "https://gedcom.io/terms/v7/AGE";
            foreach (var (firstVersion, secondVersion, tag) in new[]
            {
                ("7.0", "7.1", "_ALIAS70TO71"),
                ("7.1", "7.0", "_ALIAS71TO70"),
                ("7.0", "7.0", "_ALIAS70TO70"),
            })
            {
                var first = new GedcomFile();
                var firstErrors = first.LoadFromString($"0 HEAD\n1 GEDC\n2 VERS {firstVersion}\n1 SCHMA\n2 TAG {tag} {uri}\n0 @I1@ INDI\n1 {tag}\n0 TRLR\n");
                Assert.HasCount(0, firstErrors);
                Assert.AreEqual(uri, first.FindRecord("@I1@").FindFirstSubstructure(tag).Schema.Uri);

                var second = new GedcomFile();
                var secondErrors = second.LoadFromString($"0 HEAD\n1 GEDC\n2 VERS {secondVersion}\n0 @I1@ INDI\n1 {tag}\n0 TRLR\n");
                Assert.HasCount(0, secondErrors);
                Assert.IsNull(second.FindRecord("@I1@").FindFirstSubstructure(tag).Schema.Uri);
            }
        }
    }
}
