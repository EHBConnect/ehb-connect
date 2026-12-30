using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ehb_connect.Server.Migrations
{
    /// <inheritdoc />
    public partial class SkillsModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Edited by hand after scaffolding, so existing rows keep their meaning. See
            // docs/features/skills-model-design.md, "Migration".

            // Data loss on purpose: the ESCO hierarchy replaces Category (key design choice 5).
            migrationBuilder.DropColumn(
                name: "Category",
                table: "Skills");

            // A rename instead of EF's drop + add, which would lose the values.
            migrationBuilder.RenameColumn(
                name: "RequiredLevel",
                table: "ProjectSkills",
                newName: "MinLevel");

            migrationBuilder.AlterColumn<byte>(
                name: "MinLevel",
                table: "ProjectSkills",
                type: "tinyint",
                nullable: true,
                oldClrType: typeof(byte),
                oldType: "tinyint");

            migrationBuilder.AlterColumn<byte>(
                name: "Level",
                table: "UserSkills",
                type: "tinyint",
                nullable: true,
                oldClrType: typeof(byte),
                oldType: "tinyint");

            migrationBuilder.AddColumn<int>(
                name: "Intent",
                table: "UserSkills",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "IsConfirmed",
                table: "UserSkills",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<int>(
                name: "Source",
                table: "UserSkills",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Skills",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(100)",
                oldMaxLength: 100);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Skills",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EscoSkillType",
                table: "Skills",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EscoUri",
                table: "Skills",
                type: "nvarchar(512)",
                maxLength: 512,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Skills",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsEnabled",
                table: "Skills",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "Skills",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<DateTime>(
                name: "LastSyncedAt",
                table: "Skills",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NameNl",
                table: "Skills",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ReuseLevel",
                table: "Skills",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Source",
                table: "Skills",
                type: "int",
                nullable: false,
                defaultValue: 2);

            migrationBuilder.AddColumn<bool>(
                name: "IsRequired",
                table: "ProjectSkills",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<double>(
                name: "Weight",
                table: "ProjectSkills",
                type: "float",
                nullable: true);

            // Existing rows. The defaults above give them: Skills Kind = Skill (1), Source = EhB (2),
            // active; UserSkills Intent = Offered (1), Source = SelfDeclared (1), confirmed;
            // ProjectSkills required.
            // IsEnabled is set here and not as a column default: new skills start disabled (curation).
            // EXEC: in a generated SQL script the new columns don't exist yet when the batch is compiled.
            migrationBuilder.Sql("EXEC(N'UPDATE [Skills] SET [IsEnabled] = 1;');");

            // SkillLevel got a fourth level: Expert moved from 3 to 4, and 3 now means Advanced.
            migrationBuilder.Sql("EXEC(N'UPDATE [UserSkills] SET [Level] = 4 WHERE [Level] = 3;');");
            migrationBuilder.Sql("EXEC(N'UPDATE [ProjectSkills] SET [MinLevel] = 4 WHERE [MinLevel] = 3;');");

            // RequiredLevel wasn't nullable, so "not set" was stored as 0. Null = no minimum level.
            migrationBuilder.Sql("EXEC(N'UPDATE [ProjectSkills] SET [MinLevel] = NULL WHERE [MinLevel] = 0;');");

            migrationBuilder.CreateTable(
                name: "Occupations",
                columns: table => new
                {
                    OccupationId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    EscoUri = table.Column<string>(type: "nvarchar(512)", maxLength: 512, nullable: false),
                    Name = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    NameNl = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    LastSyncedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Occupations", x => x.OccupationId);
                });

            migrationBuilder.CreateTable(
                name: "SkillCollections",
                columns: table => new
                {
                    SkillId = table.Column<int>(type: "int", nullable: false),
                    Collection = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillCollections", x => new { x.SkillId, x.Collection });
                    table.ForeignKey(
                        name: "FK_SkillCollections_Skills_SkillId",
                        column: x => x.SkillId,
                        principalTable: "Skills",
                        principalColumn: "SkillId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SkillHierarchy",
                columns: table => new
                {
                    ParentSkillId = table.Column<int>(type: "int", nullable: false),
                    ChildSkillId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillHierarchy", x => new { x.ParentSkillId, x.ChildSkillId });
                    table.CheckConstraint("CK_SkillHierarchy_NotSelf", "[ParentSkillId] <> [ChildSkillId]");
                    table.ForeignKey(
                        name: "FK_SkillHierarchy_Skills_ChildSkillId",
                        column: x => x.ChildSkillId,
                        principalTable: "Skills",
                        principalColumn: "SkillId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SkillHierarchy_Skills_ParentSkillId",
                        column: x => x.ParentSkillId,
                        principalTable: "Skills",
                        principalColumn: "SkillId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SkillLabels",
                columns: table => new
                {
                    SkillLabelId = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    SkillId = table.Column<int>(type: "int", nullable: false),
                    Label = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    Language = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    IsPreferred = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillLabels", x => x.SkillLabelId);
                    table.ForeignKey(
                        name: "FK_SkillLabels_Skills_SkillId",
                        column: x => x.SkillId,
                        principalTable: "Skills",
                        principalColumn: "SkillId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "SkillRelations",
                columns: table => new
                {
                    FromSkillId = table.Column<int>(type: "int", nullable: false),
                    ToSkillId = table.Column<int>(type: "int", nullable: false),
                    Type = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SkillRelations", x => new { x.FromSkillId, x.ToSkillId });
                    table.CheckConstraint("CK_SkillRelations_NotSelf", "[FromSkillId] <> [ToSkillId]");
                    table.ForeignKey(
                        name: "FK_SkillRelations_Skills_FromSkillId",
                        column: x => x.FromSkillId,
                        principalTable: "Skills",
                        principalColumn: "SkillId",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SkillRelations_Skills_ToSkillId",
                        column: x => x.ToSkillId,
                        principalTable: "Skills",
                        principalColumn: "SkillId",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "OccupationSkills",
                columns: table => new
                {
                    OccupationId = table.Column<int>(type: "int", nullable: false),
                    SkillId = table.Column<int>(type: "int", nullable: false),
                    IsEssential = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OccupationSkills", x => new { x.OccupationId, x.SkillId });
                    table.ForeignKey(
                        name: "FK_OccupationSkills_Occupations_OccupationId",
                        column: x => x.OccupationId,
                        principalTable: "Occupations",
                        principalColumn: "OccupationId",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_OccupationSkills_Skills_SkillId",
                        column: x => x.SkillId,
                        principalTable: "Skills",
                        principalColumn: "SkillId",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserSkills_Level_Range",
                table: "UserSkills",
                sql: "[Level] IS NULL OR [Level] BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_UserSkills_Level_RequiredForOffered",
                table: "UserSkills",
                sql: "[Intent] <> 1 OR [Level] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Skills_EscoUri",
                table: "Skills",
                column: "EscoUri",
                unique: true,
                filter: "[EscoUri] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Skills_IsEnabled_Kind",
                table: "Skills",
                columns: new[] { "IsEnabled", "Kind" });

            migrationBuilder.CreateIndex(
                name: "IX_Skills_Name",
                table: "Skills",
                column: "Name");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Skills_EscoUri_RequiredForEsco",
                table: "Skills",
                sql: "[Source] <> 1 OR [EscoUri] IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProjectSkills_MinLevel_Range",
                table: "ProjectSkills",
                sql: "[MinLevel] IS NULL OR [MinLevel] BETWEEN 1 AND 4");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ProjectSkills_Weight_Positive",
                table: "ProjectSkills",
                sql: "[Weight] IS NULL OR [Weight] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Occupations_EscoUri",
                table: "Occupations",
                column: "EscoUri",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Occupations_Name",
                table: "Occupations",
                column: "Name");

            migrationBuilder.CreateIndex(
                name: "IX_OccupationSkills_SkillId",
                table: "OccupationSkills",
                column: "SkillId");

            migrationBuilder.CreateIndex(
                name: "IX_SkillCollections_Collection",
                table: "SkillCollections",
                column: "Collection");

            migrationBuilder.CreateIndex(
                name: "IX_SkillHierarchy_ChildSkillId",
                table: "SkillHierarchy",
                column: "ChildSkillId");

            migrationBuilder.CreateIndex(
                name: "IX_SkillLabels_Label",
                table: "SkillLabels",
                column: "Label");

            migrationBuilder.CreateIndex(
                name: "IX_SkillLabels_SkillId_Language_Label",
                table: "SkillLabels",
                columns: new[] { "SkillId", "Language", "Label" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SkillRelations_ToSkillId",
                table: "SkillRelations",
                column: "ToSkillId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OccupationSkills");

            migrationBuilder.DropTable(
                name: "SkillCollections");

            migrationBuilder.DropTable(
                name: "SkillHierarchy");

            migrationBuilder.DropTable(
                name: "SkillLabels");

            migrationBuilder.DropTable(
                name: "SkillRelations");

            migrationBuilder.DropTable(
                name: "Occupations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_UserSkills_Level_Range",
                table: "UserSkills");

            migrationBuilder.DropCheckConstraint(
                name: "CK_UserSkills_Level_RequiredForOffered",
                table: "UserSkills");

            migrationBuilder.DropIndex(
                name: "IX_Skills_EscoUri",
                table: "Skills");

            migrationBuilder.DropIndex(
                name: "IX_Skills_IsEnabled_Kind",
                table: "Skills");

            migrationBuilder.DropIndex(
                name: "IX_Skills_Name",
                table: "Skills");

            migrationBuilder.DropCheckConstraint(
                name: "CK_Skills_EscoUri_RequiredForEsco",
                table: "Skills");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ProjectSkills_MinLevel_Range",
                table: "ProjectSkills");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ProjectSkills_Weight_Positive",
                table: "ProjectSkills");

            // The old model has no LookingFor: without Intent these rows would claim a skill the
            // student doesn't have.
            migrationBuilder.Sql("EXEC(N'DELETE FROM [UserSkills] WHERE [Intent] = 2;');");

            // Back to three levels. Advanced (3) becomes Intermediate (2), then Expert goes from 4 to 3.
            migrationBuilder.Sql("EXEC(N'UPDATE [UserSkills] SET [Level] = 2 WHERE [Level] = 3;');");
            migrationBuilder.Sql("EXEC(N'UPDATE [UserSkills] SET [Level] = 3 WHERE [Level] = 4;');");
            migrationBuilder.Sql("EXEC(N'UPDATE [ProjectSkills] SET [MinLevel] = 2 WHERE [MinLevel] = 3;');");
            migrationBuilder.Sql("EXEC(N'UPDATE [ProjectSkills] SET [MinLevel] = 3 WHERE [MinLevel] = 4;');");

            migrationBuilder.DropColumn(
                name: "Intent",
                table: "UserSkills");

            migrationBuilder.DropColumn(
                name: "IsConfirmed",
                table: "UserSkills");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "UserSkills");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "EscoSkillType",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "EscoUri",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "IsEnabled",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "LastSyncedAt",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "NameNl",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "ReuseLevel",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "Skills");

            migrationBuilder.DropColumn(
                name: "IsRequired",
                table: "ProjectSkills");

            migrationBuilder.DropColumn(
                name: "Weight",
                table: "ProjectSkills");

            migrationBuilder.AlterColumn<byte>(
                name: "Level",
                table: "UserSkills",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0,
                oldClrType: typeof(byte),
                oldType: "tinyint",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "Skills",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(256)",
                oldMaxLength: 256);

            migrationBuilder.AddColumn<string>(
                name: "Category",
                table: "Skills",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AlterColumn<byte>(
                name: "MinLevel",
                table: "ProjectSkills",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)0,
                oldClrType: typeof(byte),
                oldType: "tinyint",
                oldNullable: true);

            migrationBuilder.RenameColumn(
                name: "MinLevel",
                table: "ProjectSkills",
                newName: "RequiredLevel");
        }
    }
}
