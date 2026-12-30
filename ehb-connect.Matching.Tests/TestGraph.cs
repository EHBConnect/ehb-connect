namespace ehb_connect.Matching.Tests
{
    /// <summary>
    /// A small hand-built graph, shaped like ESCO:
    /// <code>
    /// [software development] (group)            [communication] (group)
    ///   ├─ database management systems            ├─ teamwork
    ///   │    ├─ MySQL                             └─ public speaking
    ///   │    ├─ PostgreSQL
    ///   │    └─ SQL Server ──┐ (two parents)
    ///   ├─ query languages   │
    ///   │    ├─ SQL          │
    ///   │    └───────────────┘
    ///   └─ Java
    /// isolated skill (no parents, no group)
    /// SQL is essential for PostgreSQL; teamwork is optional for public speaking.
    /// </code>
    /// </summary>
    internal static class TestGraph
    {
        public const int Dbms = 1;
        public const int MySql = 2;
        public const int PostgreSql = 3;
        public const int QueryLanguages = 4;
        public const int Sql = 5;
        public const int Java = 6;
        public const int Teamwork = 7;
        public const int PublicSpeaking = 8;
        public const int SqlServer = 9;
        public const int Isolated = 10;

        public const int SoftwareGroup = 100;
        public const int CommunicationGroup = 200;

        public static SkillGraph Build() => new(
            [
                new SkillNode(SoftwareGroup, "software development", SkillNodeKind.Group),
                new SkillNode(CommunicationGroup, "communication", SkillNodeKind.Group),
                new SkillNode(Dbms, "database management systems"),
                new SkillNode(MySql, "MySQL"),
                new SkillNode(PostgreSql, "PostgreSQL"),
                new SkillNode(QueryLanguages, "query languages"),
                new SkillNode(Sql, "SQL"),
                new SkillNode(Java, "Java"),
                new SkillNode(Teamwork, "teamwork"),
                new SkillNode(PublicSpeaking, "public speaking"),
                new SkillNode(SqlServer, "SQL Server"),
                new SkillNode(Isolated, "isolated skill"),
            ],
            [
                new HierarchyLink(SoftwareGroup, Dbms),
                new HierarchyLink(SoftwareGroup, QueryLanguages),
                new HierarchyLink(SoftwareGroup, Java),
                new HierarchyLink(Dbms, MySql),
                new HierarchyLink(Dbms, PostgreSql),
                new HierarchyLink(Dbms, SqlServer),
                new HierarchyLink(QueryLanguages, Sql),
                new HierarchyLink(QueryLanguages, SqlServer),
                new HierarchyLink(CommunicationGroup, Teamwork),
                new HierarchyLink(CommunicationGroup, PublicSpeaking),
            ],
            [
                new RelationLink(Sql, PostgreSql, IsEssential: true),
                new RelationLink(Teamwork, PublicSpeaking, IsEssential: false),
            ]);
    }
}
