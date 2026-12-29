using static ehb_connect.Esco.Tests.Esco;

namespace ehb_connect.Esco.Tests
{
    public class EscoSyncPlannerTests
    {
        private const double FivePercent = 0.05;

        private static readonly string Sql = Skill("sql");
        private static readonly string Java = Skill("java");
        private static readonly string QueryLanguages = Skill("query-languages");
        private static readonly string Developer = Occupation("developer");

        private static CatalogueSkill Desired(string uri, string name, CatalogueReuseLevel? reuse = CatalogueReuseLevel.CrossSector) =>
            new(uri, name, null, null, CatalogueKind.Skill, CatalogueSkillType.Knowledge, reuse);

        private static ExistingSkill Existing(int id, string uri, string name, bool active = true, CatalogueReuseLevel? reuse = CatalogueReuseLevel.CrossSector) =>
            new(id, uri, name, null, null, CatalogueKind.Skill, CatalogueSkillType.Knowledge, reuse, active);

        private static EscoCatalogue Catalogue(
            IReadOnlyList<CatalogueSkill>? skills = null,
            IReadOnlyList<CatalogueHierarchyLink>? hierarchy = null,
            IReadOnlyList<CatalogueLabel>? labels = null,
            IReadOnlyList<CatalogueCollection>? collections = null,
            IReadOnlyList<CatalogueOccupation>? occupations = null,
            IReadOnlyList<CatalogueOccupationSkill>? occupationSkills = null,
            IReadOnlyList<CatalogueRelation>? relations = null,
            IReadOnlyList<string>? skipped = null) => new()
            {
                Skills = skills ?? [],
                Hierarchy = hierarchy ?? [],
                Relations = relations ?? [],
                Labels = labels ?? [],
                Collections = collections ?? [],
                Occupations = occupations ?? [],
                OccupationSkills = occupationSkills ?? [],
                Skipped = [.. (skipped ?? []).Select(uri => new CatalogueSkippedItem(uri, "no English name"))],
                Report = new EscoCatalogueReport(),
            };

        private static EscoSyncPlan Plan(EscoCatalogue catalogue, CatalogueSnapshot? snapshot = null, bool allowMass = false, bool allowDeletion = false) =>
            EscoSyncPlanner.Plan(catalogue, snapshot ?? CatalogueSnapshot.Empty, FivePercent, allowMass, allowDeletion);

        // ---- insert / update / deactivate ----

        [Fact]
        public void EmptyDatabase_InsertsEverything()
        {
            var plan = Plan(Catalogue(
                skills: [Desired(Sql, "SQL"), Desired(Java, "Java")],
                occupations: [new CatalogueOccupation(Developer, "developer", null)]));

            Assert.Equal(2, plan.Skills.Inserted.Count);
            Assert.Single(plan.Occupations.Inserted);
            Assert.Empty(plan.Skills.Updated);
            Assert.Empty(plan.Skills.Deactivated);
            Assert.False(plan.IsBlocked);
        }

        [Fact]
        public void KnownSkill_WithTheSameData_IsLeftAlone()
        {
            var plan = Plan(
                Catalogue(skills: [Desired(Sql, "SQL")]),
                new CatalogueSnapshot { Skills = [Existing(1, Sql, "SQL")] });

            Assert.Empty(plan.Skills.Inserted);
            Assert.Empty(plan.Skills.Updated);
            Assert.Equal(1, plan.Skills.Unchanged);
        }

        [Fact]
        public void KnownSkill_WithChangedData_IsUpdated()
        {
            var plan = Plan(
                Catalogue(skills: [Desired(Sql, "SQL (Structured Query Language)"), Desired(Java, "Java", CatalogueReuseLevel.Transversal)]),
                new CatalogueSnapshot { Skills = [Existing(1, Sql, "SQL"), Existing(2, Java, "Java")] });

            Assert.Equal([1, 2], plan.Skills.Updated.Select(u => u.Existing.SkillId).Order());
            Assert.Empty(plan.Skills.Inserted);
        }

        [Fact]
        public void ACaseChangeInTheName_IsAnUpdate()
        {
            var plan = Plan(
                Catalogue(skills: [Desired(Sql, "SQL")]),
                new CatalogueSnapshot { Skills = [Existing(1, Sql, "sql")] });

            Assert.Single(plan.Skills.Updated);
        }

        [Fact]
        public void SkillGoneFromEsco_IsDeactivated_NotDeleted()
        {
            var plan = Plan(
                Catalogue(skills: Enumerable.Range(0, 20).Select(i => Desired(Skill($"s{i}"), $"s{i}")).ToList()),
                new CatalogueSnapshot { Skills = [.. Enumerable.Range(0, 20).Select(i => Existing(i, Skill($"s{i}"), $"s{i}")), Existing(99, Sql, "SQL")] });

            Assert.Equal(99, Assert.Single(plan.Skills.Deactivated).SkillId);
            Assert.False(plan.IsBlocked); // 1 of 21 active skills (4.8%) is within the 5% limit
        }

        [Fact]
        public void InactiveSkillStillGone_IsLeftAlone()
        {
            var plan = Plan(Catalogue(), new CatalogueSnapshot { Skills = [Existing(1, Sql, "SQL", active: false)] });

            Assert.Empty(plan.Skills.Deactivated);
            Assert.Empty(plan.Skills.Updated);
        }

        [Fact]
        public void InactiveSkillBackInEsco_IsReactivated_EvenWithTheSameData()
        {
            var plan = Plan(
                Catalogue(skills: [Desired(Sql, "SQL")]),
                new CatalogueSnapshot { Skills = [Existing(1, Sql, "SQL", active: false)] });

            Assert.Equal(1, Assert.Single(plan.Skills.Updated).Existing.SkillId);
            Assert.Empty(plan.Skills.Inserted);
        }

        [Fact]
        public void UrisMatchIgnoringCase_LikeTheDatabase()
        {
            var plan = Plan(
                Catalogue(skills: [Desired(Skill("S1.2"), "group")]),
                new CatalogueSnapshot { Skills = [Existing(1, Skill("s1.2"), "group")] });

            Assert.Empty(plan.Skills.Inserted);
            Assert.Empty(plan.Skills.Deactivated);
        }

        [Fact]
        public void Occupations_FollowTheSameRules()
        {
            var plan = Plan(
                Catalogue(occupations: [new CatalogueOccupation(Developer, "software developer", "softwareontwikkelaar"), new CatalogueOccupation(Occupation("new"), "new", null)]),
                new CatalogueSnapshot
                {
                    Occupations = [new ExistingOccupation(1, Developer, "software developer", null, true), new ExistingOccupation(2, Occupation("gone"), "gone", null, true)],
                },
                allowMass: true);

            Assert.Single(plan.Occupations.Inserted);
            Assert.Equal(1, Assert.Single(plan.Occupations.Updated).Existing.OccupationId); // Dutch name added
            Assert.Equal(2, Assert.Single(plan.Occupations.Deactivated).OccupationId);
        }

        // ---- the mass-deactivation guard ----

        [Fact]
        public void DeactivatingMoreThanFivePercent_BlocksThePlan()
        {
            var existing = Enumerable.Range(0, 100).Select(i => Existing(i, Skill($"s{i}"), $"s{i}")).ToList();
            var stillInEsco = existing.Take(94).Select(e => Desired(e.Uri, e.Name)).ToList();

            var plan = Plan(Catalogue(skills: stillInEsco), new CatalogueSnapshot { Skills = existing });

            Assert.True(plan.IsBlocked);
            Assert.Contains("6 of 100", plan.BlockedReason);
        }

        [Fact]
        public void DeactivatingExactlyFivePercent_IsAllowed()
        {
            var existing = Enumerable.Range(0, 100).Select(i => Existing(i, Skill($"s{i}"), $"s{i}")).ToList();
            var stillInEsco = existing.Take(95).Select(e => Desired(e.Uri, e.Name)).ToList();

            Assert.False(Plan(Catalogue(skills: stillInEsco), new CatalogueSnapshot { Skills = existing }).IsBlocked);
        }

        [Fact]
        public void TheGuard_CanBeOverriddenExplicitly()
        {
            var plan = Plan(Catalogue(), new CatalogueSnapshot { Skills = [Existing(1, Sql, "SQL")] }, allowMass: true);

            Assert.False(plan.IsBlocked);
            Assert.Single(plan.Skills.Deactivated);
        }

        [Fact]
        public void TheGuard_AlsoProtectsOccupations()
        {
            var plan = Plan(Catalogue(), new CatalogueSnapshot { Occupations = [new ExistingOccupation(1, Developer, "developer", null, true)] });

            Assert.True(plan.IsBlocked);
            Assert.Contains("occupations", plan.BlockedReason);
        }

        // ---- the mass-deletion guard on the link tables ----

        // 20 skills and an occupation, with 20 rows in every link table.
        private static EscoCatalogue FullCatalogue()
        {
            var uris = Enumerable.Range(0, 20).Select(i => Skill($"s{i}")).ToList();
            return Catalogue(
                skills: [.. uris.Select(u => Desired(u, "name")), Desired(QueryLanguages, "query languages")],
                hierarchy: [.. uris.Select(u => new CatalogueHierarchyLink(QueryLanguages, u, CatalogueHierarchyType.BroaderSkill))],
                relations: [.. uris.Select(u => new CatalogueRelation(u, QueryLanguages, true))],
                labels: [.. uris.Select(u => new CatalogueLabel(u, "en", "name", true))],
                collections: [.. uris.Select(u => new CatalogueCollection(u, "Digital"))],
                occupations: [new CatalogueOccupation(Developer, "developer", null)],
                occupationSkills: [.. uris.Select(u => new CatalogueOccupationSkill(Developer, u, true))]);
        }

        /// <summary>The database after importing this catalogue.</summary>
        private static CatalogueSnapshot Imported(EscoCatalogue c) => new()
        {
            Skills = [.. c.Skills.Select((s, i) => new ExistingSkill(i + 1, s.Uri, s.Name, s.NameNl, s.Description, s.Kind, s.SkillType, s.ReuseLevel, true))],
            Hierarchy = c.Hierarchy,
            Relations = c.Relations,
            Labels = [.. c.Labels.Select((l, i) => new ExistingLabel(i + 1, l.SkillUri, l.Language, l.Label, l.IsPreferred))],
            Collections = c.Collections,
            Occupations = [.. c.Occupations.Select((o, i) => new ExistingOccupation(i + 1, o.Uri, o.Name, o.NameNl, true))],
            OccupationSkills = c.OccupationSkills,
        };

        private static EscoCatalogue Without(EscoCatalogue c, string table, int rows) => Catalogue(
            skills: c.Skills,
            hierarchy: [.. c.Hierarchy.Skip(table == "hierarchy links" ? rows : 0)],
            relations: [.. c.Relations.Skip(table == "skill relations" ? rows : 0)],
            labels: [.. c.Labels.Skip(table == "labels" ? rows : 0)],
            collections: [.. c.Collections.Skip(table == "collection memberships" ? rows : 0)],
            occupations: c.Occupations,
            occupationSkills: [.. c.OccupationSkills.Skip(table == "occupation skills" ? rows : 0)]);

        [Theory]
        [InlineData("hierarchy links")]
        [InlineData("skill relations")]
        [InlineData("labels")]
        [InlineData("collection memberships")]
        [InlineData("occupation skills")]
        public void AllSkillsPresent_ButOneLinkTableLosesTooMuch_BlocksThePlan(string table)
        {
            var full = FullCatalogue();
            var snapshot = Imported(full);

            Assert.False(Plan(Without(full, table, 1), snapshot).IsBlocked); // 1 of 20 is exactly 5%

            var plan = Plan(Without(full, table, 2), snapshot);
            Assert.True(plan.IsBlocked);
            Assert.Contains($"delete 2 of 20 ESCO {table}", plan.BlockedReason);
            Assert.Contains("--allow-mass-deletion", plan.BlockedReason);

            Assert.True(Plan(Without(full, table, 20), snapshot).IsBlocked); // ESCO sent none at all
            Assert.False(Plan(Without(full, table, 20), snapshot, allowDeletion: true).IsBlocked);
        }

        [Fact]
        public void EachOverride_AllowsOnlyItsOwnKindOfLoss_AndTheReasonNamesEveryTable()
        {
            var snapshot = Imported(FullCatalogue());
            var nothing = Catalogue();

            var plan = Plan(nothing, snapshot);
            foreach (var table in new[] { "active ESCO skills", "active ESCO occupations", "hierarchy links", "skill relations", "labels", "collection memberships", "occupation skills" })
            {
                Assert.Contains(table, plan.BlockedReason);
            }

            Assert.DoesNotContain("deactivate", Plan(nothing, snapshot, allowMass: true).BlockedReason);
            Assert.DoesNotContain("delete", Plan(nothing, snapshot, allowDeletion: true).BlockedReason);
            Assert.False(Plan(nothing, snapshot, allowMass: true, allowDeletion: true).IsBlocked);
        }

        [Fact]
        public void AllSkillsPresent_ButNoHierarchyLinks_StopsTheRun()
        {
            // The same 21 items both times, so the completeness check has nothing to complain about.
            static EscoCatalogue Response(bool withHierarchy) => EscoCatalogueBuilder.Build(
                skills: [.. Enumerable.Range(0, 20).Select(i =>
                {
                    var item = Item(Skill($"s{i}"), $"s{i}").Link(EscoRel.IsInScheme, Scheme("digital"), "Digital");
                    return (EscoConcept)(withHierarchy ? item.Link(EscoRel.BroaderSkill, QueryLanguages) : item);
                }), Item(QueryLanguages, "query languages")],
                groups: [],
                occupations: []);

            var plan = Plan(Response(withHierarchy: false), Imported(Response(withHierarchy: true)));

            Assert.Equal(21, plan.Skills.Unchanged);
            Assert.Empty(plan.Skills.Deactivated);
            Assert.True(plan.IsBlocked);
            Assert.Contains("delete 20 of 20 ESCO hierarchy links", plan.BlockedReason);
            Assert.DoesNotContain("collection", plan.BlockedReason); // only the table that lost rows
        }

        // ---- in the response, but skipped as invalid ----

        [Fact]
        public void SkippedSkill_KeepsItsState_WithAllItsLinks_AndIsAWarning()
        {
            // SQL lost its English name, so the builder left out SQL and everything linked to it.
            var snapshot = new CatalogueSnapshot
            {
                Skills = [Existing(1, Sql, "SQL"), Existing(2, QueryLanguages, "query languages")],
                Hierarchy = [new CatalogueHierarchyLink(QueryLanguages, Sql, CatalogueHierarchyType.BroaderSkill)],
                Relations = [new CatalogueRelation(Sql, QueryLanguages, true)],
                Labels = [new ExistingLabel(1, Sql, "en", "SQL", true)],
                Collections = [new CatalogueCollection(Sql, "Digital")],
                Occupations = [new ExistingOccupation(1, Developer, "developer", null, true)],
                OccupationSkills = [new CatalogueOccupationSkill(Developer, Sql, true)],
            };

            var plan = Plan(
                Catalogue(
                    skills: [Desired(QueryLanguages, "query languages")],
                    occupations: [new CatalogueOccupation(Developer, "developer", null)],
                    skipped: [Sql.Replace("sql", "SQL")]), // URIs compare ignoring case
                snapshot);

            Assert.Equal(1, Assert.Single(plan.Skills.Kept).SkillId);
            Assert.Empty(plan.Skills.Deactivated);
            Assert.Empty(plan.Skills.Updated);
            Assert.Empty(plan.Hierarchy.Removed);
            Assert.Empty(plan.Relations.Removed);
            Assert.Empty(plan.Labels.Removed);
            Assert.Empty(plan.Collections.Removed);
            Assert.Empty(plan.OccupationSkills.Removed);
            Assert.False(plan.IsBlocked); // keeping is no loss, so it doesn't count for the guards

            var warning = Assert.Single(plan.Warnings);
            Assert.Contains("no English name", warning);
            Assert.Contains("\"SQL\" keeps its current state", warning);
        }

        [Fact]
        public void SkippedOccupation_KeepsItsState_WithItsSkills_AndIsAWarning()
        {
            var plan = Plan(
                Catalogue(skills: [Desired(Sql, "SQL")], skipped: [Developer]),
                new CatalogueSnapshot
                {
                    Skills = [Existing(1, Sql, "SQL")],
                    Occupations = [new ExistingOccupation(1, Developer, "developer", null, true)],
                    OccupationSkills = [new CatalogueOccupationSkill(Developer, Sql, true)],
                });

            Assert.Single(plan.Occupations.Kept);
            Assert.Contains("\"developer\" keeps its current state", Assert.Single(plan.Warnings));
            Assert.Empty(plan.Occupations.Deactivated);
            Assert.Empty(plan.OccupationSkills.Removed);
        }

        [Fact]
        public void ASkippedSkill_DoesNotProtectSkillsThatAreAbsent()
        {
            var plan = Plan(
                Catalogue(skipped: [Sql]),
                new CatalogueSnapshot
                {
                    Skills = [Existing(1, Sql, "SQL"), Existing(2, Java, "Java")],
                    Labels = [new ExistingLabel(1, Sql, "en", "SQL", true), new ExistingLabel(2, Java, "en", "Java", true)],
                },
                allowMass: true, allowDeletion: true);

            Assert.Equal(2, Assert.Single(plan.Skills.Deactivated).SkillId);
            Assert.Equal(2, Assert.Single(plan.Labels.Removed).SkillLabelId);
        }

        [Fact]
        public void SkippedInactiveSkill_StaysInactive()
        {
            var plan = Plan(
                Catalogue(skipped: [Sql]),
                new CatalogueSnapshot { Skills = [Existing(1, Sql, "SQL", active: false)] });

            Assert.Empty(plan.Skills.Kept);
            Assert.Empty(plan.Skills.Updated);
            Assert.Empty(plan.Skills.Deactivated);
        }

        [Fact]
        public void ASkippedItemThatIsNew_IsAWarningToo_ButNotImported()
        {
            var plan = Plan(Catalogue(skipped: [Sql, "https://example.com/\u001b[31mx"]));

            Assert.Empty(plan.Skills.Inserted);
            Assert.Equal(2, plan.Warnings.Count);
            Assert.All(plan.Warnings, w => Assert.Contains("Not in the database", w));
            Assert.DoesNotContain(plan.Warnings, w => w.Any(char.IsControl)); // it's printed on a console
        }

        [Fact]
        public void NothingSkipped_MeansNoWarnings()
        {
            Assert.Empty(Plan(FullCatalogue()).Warnings);
        }

        [Theory]
        [InlineData("http://data.europa.eu/esco/skill/sql", null)]             // no English name
        [InlineData("HTTP://DATA.EUROPA.EU/ESCO/skill/sql", "SQL")]            // the same URI to the database, but not valid to us
        public void BuilderAndPlannerTogether_ASkillThatIsSkippedButInTheResponse_IsNotDeactivated(string uri, string? name)
        {
            var catalogue = EscoCatalogueBuilder.Build(skills: [Item(uri, name)], groups: [], occupations: []);

            var plan = Plan(catalogue, new CatalogueSnapshot { Skills = [Existing(1, Sql, "SQL")] });

            Assert.Single(plan.Skills.Kept);
            Assert.Empty(plan.Skills.Deactivated);
            Assert.Single(plan.Warnings);
        }

        [Fact]
        public void BuilderAndPlannerTogether_ANameMissingForOneRun_ChangesNothing()
        {
            EscoCatalogue Run(string? sqlName) => EscoCatalogueBuilder.Build(
                skills:
                [
                    Item(Sql, sqlName, "SQL").Alt("en", "SEQUEL").Link(EscoRel.BroaderSkill, QueryLanguages).Link(EscoRel.IsInScheme, Scheme("digital"), "Digital"),
                    Item(QueryLanguages, "query languages").Link(EscoRel.NarrowerSkill, Sql).Link(EscoRel.HasEssentialSkill, Sql),
                ],
                groups: [],
                occupations: [Item(Developer, "developer").Link(EscoRel.HasEssentialSkill, Sql)]);

            var plan = Plan(Run(sqlName: null), Imported(Run(sqlName: "SQL")));

            Assert.Single(plan.Skills.Kept);
            Assert.Equal(1, plan.Skills.Unchanged);
            Assert.Empty(plan.Skills.Deactivated);
            Assert.Empty(plan.Hierarchy.Removed);
            Assert.Empty(plan.Relations.Removed);
            Assert.Empty(plan.Labels.Removed);
            Assert.Empty(plan.Collections.Removed);
            Assert.Empty(plan.OccupationSkills.Removed);
        }

        // ---- link tables mirror ESCO ----

        [Fact]
        public void Hierarchy_AddsNewLinks_RemovesDroppedOnes_UpdatesChangedTypes()
        {
            var kept = new CatalogueHierarchyLink(QueryLanguages, Sql, CatalogueHierarchyType.BroaderSkill);
            var retyped = new CatalogueHierarchyLink(Skill("group"), Java, CatalogueHierarchyType.BroaderGroup);
            var dropped = new CatalogueHierarchyLink(QueryLanguages, Java, CatalogueHierarchyType.BroaderSkill);
            var added = new CatalogueHierarchyLink(Skill("group"), Sql, CatalogueHierarchyType.BroaderGroup);

            var plan = Plan(
                Catalogue(hierarchy: [kept, retyped, added]),
                new CatalogueSnapshot { Hierarchy = [kept, retyped with { Type = CatalogueHierarchyType.BroaderSkill }, dropped] });

            Assert.Equal([added], plan.Hierarchy.Added);
            Assert.Equal([dropped], plan.Hierarchy.Removed);
            Assert.Equal(retyped, Assert.Single(plan.Hierarchy.Changed).Desired);
        }

        [Fact]
        public void Relations_EssentialFlagChange_IsAnUpdate()
        {
            var plan = Plan(
                Catalogue(relations: [new CatalogueRelation(Sql, Java, IsEssential: true)]),
                new CatalogueSnapshot { Relations = [new CatalogueRelation(Sql, Java, IsEssential: false)] });

            Assert.Single(plan.Relations.Changed);
            Assert.Empty(plan.Relations.Added);
            Assert.Empty(plan.Relations.Removed);
        }

        [Fact]
        public void Labels_ACaseChange_UpdatesTheRowInsteadOfReplacingIt()
        {
            var plan = Plan(
                Catalogue(labels: [new CatalogueLabel(Sql, "en", "SQL Server", false)]),
                new CatalogueSnapshot { Labels = [new ExistingLabel(7, Sql, "en", "SQL server", false)] });

            var change = Assert.Single(plan.Labels.Changed);
            Assert.Equal(7, change.Existing.SkillLabelId);
            Assert.Equal("SQL Server", change.Desired.Label);
            Assert.Empty(plan.Labels.Added);
            Assert.Empty(plan.Labels.Removed);
        }

        [Fact]
        public void Labels_PreferredBecomingAlternative_IsAnUpdate_AndDroppedLabelsAreRemoved()
        {
            var plan = Plan(
                Catalogue(labels: [new CatalogueLabel(Sql, "en", "SQL", false), new CatalogueLabel(Sql, "nl", "SQL", true)]),
                new CatalogueSnapshot
                {
                    Labels = [new ExistingLabel(1, Sql, "en", "SQL", true), new ExistingLabel(2, Sql, "en", "SEQUEL", false)],
                });

            Assert.Equal(1, Assert.Single(plan.Labels.Changed).Existing.SkillLabelId);
            Assert.Equal(2, Assert.Single(plan.Labels.Removed).SkillLabelId);
            Assert.Equal("nl", Assert.Single(plan.Labels.Added).Language);
        }

        [Fact]
        public void Collections_DroppedByEsco_AreRemoved()
        {
            var plan = Plan(
                Catalogue(collections: [new CatalogueCollection(Sql, "Digital")]),
                new CatalogueSnapshot { Collections = [new CatalogueCollection(Sql, "digital"), new CatalogueCollection(Sql, "Green")] });

            Assert.Empty(plan.Collections.Added); // "digital" = "Digital", like the database compares
            Assert.Equal("Green", Assert.Single(plan.Collections.Removed).Collection);
        }

        [Fact]
        public void OccupationSkills_EssentialFlip_IsAnUpdate()
        {
            var plan = Plan(
                Catalogue(occupationSkills: [new CatalogueOccupationSkill(Developer, Sql, IsEssential: false)]),
                new CatalogueSnapshot { OccupationSkills = [new CatalogueOccupationSkill(Developer, Sql, IsEssential: true)] });

            Assert.False(Assert.Single(plan.OccupationSkills.Changed).Desired.IsEssential);
        }

        [Fact]
        public void LinksOfASkillGoneFromEsco_AreRemoved_WhileTheSkillIsOnlyDeactivated()
        {
            var link = new CatalogueHierarchyLink(QueryLanguages, Sql, CatalogueHierarchyType.BroaderSkill);

            var plan = Plan(
                Catalogue(skills: [Desired(QueryLanguages, "query languages")]),
                new CatalogueSnapshot
                {
                    Skills = [Existing(1, QueryLanguages, "query languages"), Existing(2, Sql, "SQL")],
                    Hierarchy = [link],
                },
                allowMass: true);

            Assert.Equal(2, Assert.Single(plan.Skills.Deactivated).SkillId);
            Assert.Equal([link], plan.Hierarchy.Removed);
        }

        [Fact]
        public void SecondRun_WithNothingChanged_PlansNothing()
        {
            var catalogue = Catalogue(
                skills: [Desired(Sql, "SQL"), Desired(QueryLanguages, "query languages")],
                hierarchy: [new CatalogueHierarchyLink(QueryLanguages, Sql, CatalogueHierarchyType.BroaderSkill)],
                labels: [new CatalogueLabel(Sql, "en", "SQL", true)],
                collections: [new CatalogueCollection(Sql, "Digital")]);
            var snapshot = new CatalogueSnapshot
            {
                Skills = [Existing(1, Sql, "SQL"), Existing(2, QueryLanguages, "query languages")],
                Hierarchy = catalogue.Hierarchy,
                Labels = [new ExistingLabel(1, Sql, "en", "SQL", true)],
                Collections = catalogue.Collections,
            };

            var plan = Plan(catalogue, snapshot);

            Assert.Equal(2, plan.Skills.Unchanged);
            Assert.Empty(plan.Skills.Inserted);
            Assert.Empty(plan.Skills.Updated);
            Assert.Empty(plan.Hierarchy.Added);
            Assert.Empty(plan.Hierarchy.Removed);
            Assert.Empty(plan.Labels.Changed);
            Assert.Empty(plan.Collections.Added);
        }
    }
}
