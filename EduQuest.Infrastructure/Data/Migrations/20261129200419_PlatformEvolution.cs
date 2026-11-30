using System;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduQuest.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class PlatformEvolution : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // The old badge requirement becomes the generic criteria threshold.
            migrationBuilder.RenameColumn(
                name: "RequiredScore",
                table: "Badges",
                newName: "Threshold");

            migrationBuilder.AddColumn<int>(
                name: "XpReward",
                table: "Badges",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "OptionOrder",
                table: "SessionQuestions",
                type: "varchar(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "ImageUrl",
                table: "Questions",
                type: "varchar(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "longtext",
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "Questions",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "CreatedAt",
                table: "QuestionReviews",
                type: "datetime(6)",
                nullable: false,
                defaultValue: new DateTime(1, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified));

            migrationBuilder.AddColumn<DateTime>(
                name: "LastAttemptAt",
                table: "QuestionReviews",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "MistakeCount",
                table: "QuestionReviews",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "LongestStreak",
                table: "PlayerProgresses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "TopicId",
                table: "GameSessions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Icon",
                table: "Categories",
                type: "varchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "Icon",
                table: "Badges",
                type: "varchar(16)",
                maxLength: 16,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "longtext")
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "CategoryId",
                table: "Badges",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "Badges",
                type: "varchar(50)",
                maxLength: 50,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "Criteria",
                table: "Badges",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Existing rows get a real timestamp instead of 0001-01-01.
            migrationBuilder.Sql("UPDATE `Questions` SET `CreatedAt` = UTC_TIMESTAMP(6) WHERE `CreatedAt` < '1900-01-01';");
            migrationBuilder.Sql("UPDATE `QuestionReviews` SET `CreatedAt` = `UpdatedAt` WHERE `CreatedAt` < '1900-01-01';");
            migrationBuilder.Sql("UPDATE `QuestionReviews` SET `LastAttemptAt` = `UpdatedAt`, `MistakeCount` = 1 WHERE `LastAttemptAt` IS NULL;");

            migrationBuilder.CreateTable(
                name: "RevisionAttempts",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PlayerId = table.Column<string>(type: "varchar(450)", maxLength: 450, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    QuestionId = table.Column<int>(type: "int", nullable: false),
                    SelectedOptionId = table.Column<int>(type: "int", nullable: false),
                    IsCorrect = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    WasDue = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    AttemptedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RevisionAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_RevisionAttempts_Questions_QuestionId",
                        column: x => x.QuestionId,
                        principalTable: "Questions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SeedHistory",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    Key = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    AppliedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SeedHistory", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "XpTransactions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("MySql:ValueGenerationStrategy", MySqlValueGenerationStrategy.IdentityColumn),
                    PlayerId = table.Column<string>(type: "varchar(450)", maxLength: 450, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Amount = table.Column<int>(type: "int", nullable: false),
                    Reason = table.Column<string>(type: "varchar(200)", maxLength: 200, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SourceKey = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_XpTransactions", x => x.Id);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_CategoryId_LevelId_IsActive",
                table: "Questions",
                columns: new[] { "CategoryId", "LevelId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TopicId_LevelId",
                table: "Questions",
                columns: new[] { "TopicId", "LevelId" });

            // Dropped only now: MariaDB requires an index on each foreign key column, which the
            // composite indexes above now provide.
            migrationBuilder.DropIndex(
                name: "IX_Questions_CategoryId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TopicId",
                table: "Questions");

            migrationBuilder.CreateIndex(
                name: "IX_GameSessions_PlayerId_CompletedAt",
                table: "GameSessions",
                columns: new[] { "PlayerId", "CompletedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_GameSessions_TopicId",
                table: "GameSessions",
                column: "TopicId");

            migrationBuilder.CreateIndex(
                name: "IX_Badges_CategoryId",
                table: "Badges",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Badges_Code",
                table: "Badges",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RevisionAttempts_PlayerId_AttemptedAt",
                table: "RevisionAttempts",
                columns: new[] { "PlayerId", "AttemptedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_RevisionAttempts_PlayerId_QuestionId",
                table: "RevisionAttempts",
                columns: new[] { "PlayerId", "QuestionId" });

            migrationBuilder.CreateIndex(
                name: "IX_RevisionAttempts_QuestionId",
                table: "RevisionAttempts",
                column: "QuestionId");

            migrationBuilder.CreateIndex(
                name: "IX_SeedHistory_Key",
                table: "SeedHistory",
                column: "Key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_XpTransactions_PlayerId_CreatedAt",
                table: "XpTransactions",
                columns: new[] { "PlayerId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_XpTransactions_PlayerId_SourceKey",
                table: "XpTransactions",
                columns: new[] { "PlayerId", "SourceKey" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Badges_Categories_CategoryId",
                table: "Badges",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_GameSessions_Topics_TopicId",
                table: "GameSessions",
                column: "TopicId",
                principalTable: "Topics",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Badges_Categories_CategoryId",
                table: "Badges");

            migrationBuilder.DropForeignKey(
                name: "FK_GameSessions_Topics_TopicId",
                table: "GameSessions");

            migrationBuilder.DropTable(
                name: "RevisionAttempts");

            migrationBuilder.DropTable(
                name: "SeedHistory");

            migrationBuilder.DropTable(
                name: "XpTransactions");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_CategoryId",
                table: "Questions",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_Questions_TopicId",
                table: "Questions",
                column: "TopicId");

            migrationBuilder.DropIndex(
                name: "IX_Questions_CategoryId_LevelId_IsActive",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_Questions_TopicId_LevelId",
                table: "Questions");

            migrationBuilder.DropIndex(
                name: "IX_GameSessions_PlayerId_CompletedAt",
                table: "GameSessions");

            migrationBuilder.DropIndex(
                name: "IX_GameSessions_TopicId",
                table: "GameSessions");

            migrationBuilder.DropIndex(
                name: "IX_Badges_CategoryId",
                table: "Badges");

            migrationBuilder.DropIndex(
                name: "IX_Badges_Code",
                table: "Badges");

            migrationBuilder.DropColumn(
                name: "OptionOrder",
                table: "SessionQuestions");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "Questions");

            migrationBuilder.DropColumn(
                name: "CreatedAt",
                table: "QuestionReviews");

            migrationBuilder.DropColumn(
                name: "LastAttemptAt",
                table: "QuestionReviews");

            migrationBuilder.DropColumn(
                name: "MistakeCount",
                table: "QuestionReviews");

            migrationBuilder.DropColumn(
                name: "LongestStreak",
                table: "PlayerProgresses");

            migrationBuilder.DropColumn(
                name: "TopicId",
                table: "GameSessions");

            migrationBuilder.DropColumn(
                name: "Icon",
                table: "Categories");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "Badges");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "Badges");

            migrationBuilder.DropColumn(
                name: "Criteria",
                table: "Badges");

            migrationBuilder.DropColumn(
                name: "XpReward",
                table: "Badges");

            migrationBuilder.RenameColumn(
                name: "Threshold",
                table: "Badges",
                newName: "RequiredScore");

            migrationBuilder.AlterColumn<string>(
                name: "ImageUrl",
                table: "Questions",
                type: "longtext",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "varchar(500)",
                oldMaxLength: 500,
                oldNullable: true)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AlterColumn<string>(
                name: "Icon",
                table: "Badges",
                type: "longtext",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "varchar(16)",
                oldMaxLength: 16)
                .Annotation("MySql:CharSet", "utf8mb4")
                .OldAnnotation("MySql:CharSet", "utf8mb4");
        }
    }
}
