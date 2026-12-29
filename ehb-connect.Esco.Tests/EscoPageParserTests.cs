namespace ehb_connect.Esco.Tests
{
    public class EscoPageParserTests
    {
        private const string DesignApplicationInterfaces = "http://data.europa.eu/esco/skill/b0096dc5-2e2d-4bc1-8172-05bf486c3968";
        private const string MachineTools = "http://data.europa.eu/esco/skill/f5084a43-42c9-4bbb-b47c-b3029cf8381d";
        private const string DesignComputerNetwork = "http://data.europa.eu/esco/skill/2164e860-7f20-48bc-b98c-5d9f8a561550";

        private static readonly EscoPage SkillsPage = EscoPageParser.Parse(Fixture.Read("skills-page.json"));

        private static EscoConcept Skill(string uri) => SkillsPage.Concepts.Single(c => c.Uri == uri);

        [Fact]
        public void Parse_ReadsTotalAndEveryEmbeddedItem()
        {
            Assert.Equal(3, SkillsPage.Total);
            Assert.Equal(
                new[] { DesignApplicationInterfaces, MachineTools, DesignComputerNetwork }.Order(),
                SkillsPage.Concepts.Select(c => c.Uri).Order());
        }

        [Fact]
        public void Parse_ReadsPreferredAndAlternativeLabels_InEnglishAndDutch()
        {
            var skill = Skill(DesignApplicationInterfaces);

            Assert.Equal("design application interfaces", skill.PreferredLabel("en"));
            Assert.Equal("toepassingsinterfaces ontwerpen", skill.PreferredLabel("nl"));
            Assert.Equal(["design API"], skill.AlternativeLabelsFor("en"));
            Assert.Contains("API ontwerpen", skill.AlternativeLabelsFor("nl"));
        }

        [Fact]
        public void Parse_DropsOtherLanguages()
        {
            Assert.All(SkillsPage.Concepts, c =>
            {
                Assert.Subset(new HashSet<string> { "en", "nl" }, c.PreferredLabels.Keys.ToHashSet());
                Assert.Subset(new HashSet<string> { "en", "nl" }, c.AlternativeLabels.Keys.ToHashSet());
            });
            Assert.Null(Skill(DesignApplicationInterfaces).PreferredLabel("de")); // the fixture has German
        }

        [Fact]
        public void Parse_ToleratesAMissingLanguage()
        {
            var skill = Skill(DesignComputerNetwork); // has Dutch alternatives, no English ones

            Assert.Empty(skill.AlternativeLabelsFor("en"));
            Assert.NotEmpty(skill.AlternativeLabelsFor("nl"));
        }

        [Fact]
        public void Parse_ReadsTheEnglishDescription()
        {
            Assert.Equal(
                "Create and program application interfaces, their operations, inputs and outputs and underlying types.",
                Skill(DesignApplicationInterfaces).Description);
        }

        [Fact]
        public void Parse_ReadsLinksWithUriAndTitle()
        {
            var skill = Skill(DesignApplicationInterfaces);

            Assert.Equal("http://data.europa.eu/esco/skill-type/skill", Assert.Single(skill.LinksFor(EscoRel.HasSkillType)).Uri);
            Assert.Equal("http://data.europa.eu/esco/skill-reuse-level/sector-specific", Assert.Single(skill.LinksFor(EscoRel.HasReuseLevel)).Uri);
            Assert.Contains(skill.LinksFor(EscoRel.IsInScheme), l => l.Title == "Digital");
            Assert.NotEmpty(skill.LinksFor(EscoRel.NarrowerSkill));
            Assert.NotEmpty(skill.LinksFor(EscoRel.IsEssentialForOccupation));
        }

        [Fact]
        public void Parse_KeepsOnlyTheLinksTheImporterUses()
        {
            var skill = Skill(DesignApplicationInterfaces);

            Assert.False(skill.Links.ContainsKey("self"));
            Assert.False(skill.Links.ContainsKey("isTopConceptInScheme"));
        }

        [Fact]
        public void Parse_ReadsGroupsAndOccupations()
        {
            var groups = EscoPageParser.Parse(Fixture.Read("groups-page.json"));
            var occupations = EscoPageParser.Parse(Fixture.Read("occupations-page.json"));

            var isced = groups.Concepts.Single(c => c.Uri == "http://data.europa.eu/esco/isced-f/1000");
            Assert.Equal("http://data.europa.eu/esco/isced-f/100", Assert.Single(isced.LinksFor(EscoRel.BroaderConcept)).Uri);

            var occupation = Assert.Single(occupations.Concepts);
            Assert.Equal("weaving textile technician", occupation.PreferredLabel("en"));
            Assert.Equal("textieltechnicus weverij", occupation.PreferredLabel("nl"));
            Assert.Equal(3, occupation.LinksFor(EscoRel.HasEssentialSkill).Count);
        }

        [Fact]
        public void Parse_AcceptsALinkAsSingleObjectOrArray()
        {
            const string json = """
                {"total":1,"_embedded":{"x":{"uri":"http://data.europa.eu/esco/skill/a",
                  "_links":{
                    "broaderSkill":{"uri":"http://data.europa.eu/esco/skill/b","title":"b"},
                    "narrowerSkill":[{"uri":"http://data.europa.eu/esco/skill/c"},{"title":"no uri"}]}}}}
                """;

            var concept = Assert.Single(EscoPageParser.Parse(json).Concepts);

            Assert.Equal("http://data.europa.eu/esco/skill/b", Assert.Single(concept.LinksFor(EscoRel.BroaderSkill)).Uri);
            Assert.Equal("http://data.europa.eu/esco/skill/c", Assert.Single(concept.LinksFor(EscoRel.NarrowerSkill)).Uri);
        }

        [Fact]
        public void Parse_PagePastTheEnd_HasNoItemsButKeepsTheTotal()
        {
            var page = EscoPageParser.Parse("""{"count":0,"total":13939,"offset":140,"_embedded":{}}""");

            Assert.Equal(13939, page.Total);
            Assert.Empty(page.Concepts);
        }

        [Fact]
        public void Parse_SkipsItemsWithoutUri()
        {
            var page = EscoPageParser.Parse("""{"total":2,"_embedded":{"a":{"uri":"http://data.europa.eu/esco/skill/a"},"b":{"title":"no uri"}}}""");

            Assert.Single(page.Concepts);
        }

        [Theory]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("""{"count":1}""")]
        [InlineData("""{"total":"many"}""")]
        [InlineData("""{"total":-1}""")]
        public void Parse_RejectsWhatIsNotAListingPage(string json)
        {
            Assert.Throws<EscoFormatException>(() => EscoPageParser.Parse(json));
        }
    }
}
