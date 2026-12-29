using static ehb_connect.Esco.Tests.Esco;

namespace ehb_connect.Esco.Tests
{
    public class EscoCatalogueBuilderTests
    {
        private static readonly string Sql = Skill("sql");
        private static readonly string QueryLanguages = Skill("query-languages");
        private static readonly string MySql = Skill("mysql");
        private static readonly string Software = Isced("0613");
        private static readonly string Ict = Isced("061");
        private static readonly string Developer = Occupation("developer");

        private static EscoCatalogue Build(
            IEnumerable<EscoConcept>? skills = null,
            IEnumerable<EscoConcept>? groups = null,
            IEnumerable<EscoConcept>? occupations = null) =>
            EscoCatalogueBuilder.Build(skills ?? [], groups ?? [], occupations ?? []);

        private static EscoConcept Plain(string uri) => Item(uri, uri[(uri.LastIndexOf('/') + 1)..]);

        // ---- items ----

        [Fact]
        public void Items_MapNamesTypeAndReuseLevel()
        {
            var catalogue = Build(skills: [Item(Sql, "SQL", "SQL-taal").Description(" Query language. ").Type("knowledge").Reuse("cross-sector")]);

            var skill = Assert.Single(catalogue.Skills);
            Assert.Equal(new CatalogueSkill(Sql, "SQL", "SQL-taal", "Query language.", CatalogueKind.Skill,
                CatalogueSkillType.Knowledge, CatalogueReuseLevel.CrossSector), skill);
        }

        [Fact]
        public void Items_GroupsHaveNoSkillTypeOrReuseLevel()
        {
            var catalogue = Build(groups: [Item(Software, "software").Type("skill").Reuse("transversal")]);

            var group = Assert.Single(catalogue.Skills);
            Assert.Equal(CatalogueKind.Group, group.Kind);
            Assert.Null(group.SkillType);
            Assert.Null(group.ReuseLevel);
        }

        [Fact]
        public void Items_SameUriTwice_IsKeptOnce_IgnoringCase()
        {
            var catalogue = Build(skills: [Item(Sql, "SQL"), Item(Sql.ToUpperInvariant().Replace("HTTP://DATA.EUROPA.EU/ESCO/", "http://data.europa.eu/esco/"), "SQL again")]);

            Assert.Equal("SQL", Assert.Single(catalogue.Skills).Name);
            Assert.Equal(1, catalogue.Report.DuplicateItems);
        }

        [Fact]
        public void Items_UriInBothSkillAndGroupListing_IsKeptAsSkill()
        {
            var catalogue = Build(skills: [Item(Sql, "SQL")], groups: [Item(Sql, "SQL group")]);

            Assert.Equal(CatalogueKind.Skill, Assert.Single(catalogue.Skills).Kind);
            Assert.Equal(1, catalogue.Report.GroupSkillConflicts);
        }

        [Fact]
        public void Items_WithoutEnglishName_OrWithAForeignUri_AreSkipped()
        {
            var catalogue = Build(skills: [Item(Sql, null, "alleen Nederlands"), Item(Skill("blank"), "   "), Item("https://example.com/skill/x", "X")]);

            Assert.Empty(catalogue.Skills);
            Assert.Equal(3, catalogue.Report.SkippedItems);
        }

        [Fact]
        public void Items_ThatAreSkipped_AreListedWithTheReason()
        {
            var catalogue = Build(
                skills: [Item(Sql, null, "alleen Nederlands"), Item(MySql, "MySQL"), Item("https://example.com/skill/x", null)],
                groups: [Item(Software, "  ")],
                occupations: [Item(Developer, null)]);

            Assert.Equal(
                [
                    new CatalogueSkippedItem(Sql, "no English name"),
                    new CatalogueSkippedItem("https://example.com/skill/x", "not a valid ESCO URI"),
                    new CatalogueSkippedItem(Software, "no English name"),
                    new CatalogueSkippedItem(Developer, "no English name"),
                ],
                catalogue.Skipped);
        }

        [Fact]
        public void Items_SkippedInOneListing_ButFineInAnother_AreNotListedAsSkipped()
        {
            var catalogue = Build(skills: [Item(Sql, null)], groups: [Item(Sql, "SQL")]);

            Assert.Single(catalogue.Skills);
            Assert.Empty(catalogue.Skipped);
        }

        [Fact]
        public void Items_TooLongTexts_AreShortenedToTheColumnSize()
        {
            var catalogue = Build(skills: [Item(Sql, new string('n', 300)).Description(new string('d', 5000))]);

            var skill = Assert.Single(catalogue.Skills);
            Assert.Equal(EscoCatalogueBuilder.MaxNameLength, skill.Name.Length);
            Assert.Equal(EscoCatalogueBuilder.MaxDescriptionLength, skill.Description!.Length);
            Assert.Equal(2, catalogue.Report.TruncatedTexts);
        }

        // ---- hierarchy ----

        [Fact]
        public void Hierarchy_BothDirections_BecomeOneLink()
        {
            var catalogue = Build(skills:
            [
                Item(Sql, "SQL").Link(EscoRel.BroaderSkill, QueryLanguages),
                Item(QueryLanguages, "query languages").Link(EscoRel.NarrowerSkill, Sql),
            ]);

            Assert.Equal(new CatalogueHierarchyLink(QueryLanguages, Sql, CatalogueHierarchyType.BroaderSkill), Assert.Single(catalogue.Hierarchy));
            Assert.Equal(1, catalogue.Report.MergedLinks);
        }

        [Fact]
        public void Hierarchy_TypeFollowsTheParentsKind()
        {
            var catalogue = Build(
                skills: [Item(QueryLanguages, "query languages").Link(EscoRel.BroaderHierarchyConcept, Software), Item(Sql, "SQL").Link(EscoRel.BroaderSkill, QueryLanguages)],
                groups: [Item(Software, "software").Link(EscoRel.NarrowerSkill, QueryLanguages).Link(EscoRel.BroaderConcept, Ict), Plain(Ict)]);

            Assert.Equal(3, catalogue.Hierarchy.Count);
            Assert.Contains(new CatalogueHierarchyLink(Software, QueryLanguages, CatalogueHierarchyType.BroaderGroup), catalogue.Hierarchy);
            Assert.Contains(new CatalogueHierarchyLink(Ict, Software, CatalogueHierarchyType.BroaderGroup), catalogue.Hierarchy);
            Assert.Contains(new CatalogueHierarchyLink(QueryLanguages, Sql, CatalogueHierarchyType.BroaderSkill), catalogue.Hierarchy);
        }

        [Fact]
        public void Hierarchy_ASkillCanHaveSeveralParents()
        {
            var catalogue = Build(skills:
            [
                Item(MySql, "MySQL").Link(EscoRel.BroaderSkill, Sql).Link(EscoRel.BroaderSkill, QueryLanguages),
                Plain(Sql), Plain(QueryLanguages),
            ]);

            Assert.Equal(2, catalogue.Hierarchy.Count(h => h.ChildUri == MySql));
        }

        [Fact]
        public void Hierarchy_DropsSelfLinksAndLinksToUnknownItems()
        {
            var catalogue = Build(skills: [Item(Sql, "SQL").Link(EscoRel.BroaderSkill, Sql).Link(EscoRel.BroaderSkill, Skill("not-imported"))]);

            Assert.Empty(catalogue.Hierarchy);
            Assert.Equal(1, catalogue.Report.SelfLinks);
            Assert.Equal(1, catalogue.Report.DanglingLinks);
        }

        // ---- relations ----

        [Fact]
        public void Relations_BothEnds_BecomeOneRelation_InTheRightDirection()
        {
            // "MySQL hasEssentialSkill SQL" and "SQL isEssentialForSkill MySQL": SQL is essential for MySQL.
            var catalogue = Build(skills:
            [
                Item(MySql, "MySQL").Link(EscoRel.HasEssentialSkill, Sql),
                Item(Sql, "SQL").Link(EscoRel.IsEssentialForSkill, MySql),
            ]);

            Assert.Equal(new CatalogueRelation(Sql, MySql, IsEssential: true), Assert.Single(catalogue.Relations));
            Assert.Equal(1, catalogue.Report.MergedLinks);
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void Relations_EssentialWinsOverOptional_InEitherOrder(bool essentialFirst)
        {
            ConceptBuilder mySql = Item(MySql, "MySQL");
            ConceptBuilder sql = Item(Sql, "SQL");
            if (essentialFirst)
            {
                mySql.Link(EscoRel.HasEssentialSkill, Sql);
                sql.Link(EscoRel.IsOptionalForSkill, MySql);
            }
            else
            {
                mySql.Link(EscoRel.HasOptionalSkill, Sql);
                sql.Link(EscoRel.IsEssentialForSkill, MySql);
            }

            var catalogue = Build(skills: [mySql, sql]);

            Assert.True(Assert.Single(catalogue.Relations).IsEssential);
            Assert.Equal(1, catalogue.Report.EssentialOverOptional);
        }

        // ---- labels ----

        [Fact]
        public void Labels_PreferredWinsOverTheSameAlternative_IgnoringCase()
        {
            var catalogue = Build(skills: [Item(Sql, "SQL").Alt("en", "sql", "SEQUEL")]);

            Assert.Equal(
                [new CatalogueLabel(Sql, "en", "SQL", true), new CatalogueLabel(Sql, "en", "SEQUEL", false)],
                catalogue.Labels);
            Assert.Equal(1, catalogue.Report.MergedLabels);
        }

        [Fact]
        public void Labels_DuplicateAlternatives_AreMerged_AfterTrimming()
        {
            var catalogue = Build(skills: [Item(Sql, "SQL").Alt("en", "SEQUEL", " sequel ", "Sequel")]);

            Assert.Equal(2, catalogue.Labels.Count);
            Assert.Equal(2, catalogue.Report.MergedLabels);
        }

        [Fact]
        public void Labels_TheSameTextInEnglishAndDutch_IsKeptForBoth()
        {
            var catalogue = Build(skills: [Item(Sql, "SQL", "SQL")]);

            Assert.Equal(["en", "nl"], catalogue.Labels.Select(l => l.Language));
        }

        [Fact]
        public void Labels_EmptyOrTooLong_AreSkipped()
        {
            var catalogue = Build(skills: [Item(Sql, "SQL").Alt("en", "  ", new string('x', 257), "ok")]);

            Assert.Equal(["SQL", "ok"], catalogue.Labels.Select(l => l.Label));
            Assert.Equal(2, catalogue.Report.SkippedLabels);
        }

        // ---- collections ----

        [Fact]
        public void Collections_UseTheTitle_AndIgnoreStructuralSchemes()
        {
            var digital = Scheme("6c930acd-c104-4ece-acf7-f44fd7333036");
            var catalogue = Build(
                skills:
                [
                    Item(Sql, "SQL")
                        .Link(EscoRel.IsInScheme, Scheme("member-skills"), "ESCO member skills")
                        .Link(EscoRel.IsInScheme, Scheme("skills"), "ESCO skills")
                        .Link(EscoRel.IsInScheme, digital, "Digital")
                        .Link(EscoRel.IsInScheme, digital, "Digital"),
                ],
                groups: [Item(Software, "software").Link(EscoRel.IsInScheme, Scheme("isced-f"), "ISCED-F").Link(EscoRel.IsInScheme, Scheme("skills-hierarchy"))]);

            Assert.Equal(new CatalogueCollection(Sql, "Digital"), Assert.Single(catalogue.Collections));
            Assert.Equal(1, catalogue.Report.Collections["Digital"]);
        }

        [Fact]
        public void Collections_WithoutTitle_UseTheLastPartOfTheUri()
        {
            var catalogue = Build(skills: [Item(Sql, "SQL").Link(EscoRel.IsInScheme, Scheme("green"))]);

            Assert.Equal("green", Assert.Single(catalogue.Collections).Collection);
        }

        // ---- occupations ----

        [Fact]
        public void Occupations_AreDeduplicated_AndNeedAnEnglishName()
        {
            var catalogue = Build(occupations: [Item(Developer, "software developer", "softwareontwikkelaar"), Item(Developer, "again"), Item(Occupation("x"), null)]);

            Assert.Equal(new CatalogueOccupation(Developer, "software developer", "softwareontwikkelaar"), Assert.Single(catalogue.Occupations));
            Assert.Equal(1, catalogue.Report.DuplicateItems);
            Assert.Equal(1, catalogue.Report.SkippedItems);
        }

        [Fact]
        public void OccupationSkills_BothEnds_BecomeOneLink_EssentialWins()
        {
            var catalogue = Build(
                skills: [Item(Sql, "SQL").Link(EscoRel.IsOptionalForOccupation, Developer), Item(MySql, "MySQL").Link(EscoRel.IsOptionalForOccupation, Developer)],
                occupations: [Item(Developer, "software developer").Link(EscoRel.HasEssentialSkill, Sql).Link(EscoRel.HasOptionalSkill, MySql)]);

            Assert.Equal(2, catalogue.OccupationSkills.Count);
            Assert.Contains(new CatalogueOccupationSkill(Developer, Sql, IsEssential: true), catalogue.OccupationSkills);
            Assert.Contains(new CatalogueOccupationSkill(Developer, MySql, IsEssential: false), catalogue.OccupationSkills);
            Assert.Equal(1, catalogue.Report.EssentialOverOptional);
            Assert.Equal(1, catalogue.Report.MergedLinks);
        }

        [Fact]
        public void OccupationSkills_ToUnknownSkillsOrOccupations_AreDropped()
        {
            var catalogue = Build(
                skills: [Item(Sql, "SQL").Link(EscoRel.IsEssentialForOccupation, Occupation("unknown"))],
                occupations: [Item(Developer, "software developer").Link(EscoRel.HasEssentialSkill, Skill("unknown"))]);

            Assert.Empty(catalogue.OccupationSkills);
            Assert.Equal(2, catalogue.Report.DanglingLinks);
        }

        [Fact]
        public void HasEssentialSkill_OnAnOccupation_IsNotASkillRelation()
        {
            var catalogue = Build(
                skills: [Plain(Sql)],
                occupations: [Item(Developer, "software developer").Link(EscoRel.HasEssentialSkill, Sql)]);

            Assert.Empty(catalogue.Relations);
            Assert.Single(catalogue.OccupationSkills);
        }

        // ---- the real fixtures, end to end ----

        [Fact]
        public void RealFixtures_BuildACatalogue()
        {
            var catalogue = Build(
                skills: EscoPageParser.Parse(Fixture.Read("skills-page.json")).Concepts,
                groups: EscoPageParser.Parse(Fixture.Read("groups-page.json")).Concepts,
                occupations: EscoPageParser.Parse(Fixture.Read("occupations-page.json")).Concepts);

            Assert.Equal(3, catalogue.Skills.Count(s => s.Kind == CatalogueKind.Skill));
            Assert.Equal(2, catalogue.Skills.Count(s => s.Kind == CatalogueKind.Group));
            Assert.Single(catalogue.Occupations);
            Assert.Contains(catalogue.Collections, c => c.Collection == "Digital");
            Assert.DoesNotContain(catalogue.Labels, l => l.Language is not ("en" or "nl"));
            Assert.Equal(CatalogueSkillType.Knowledge, catalogue.Skills.Single(s => s.Name == "machine tools").SkillType);
        }
    }
}
