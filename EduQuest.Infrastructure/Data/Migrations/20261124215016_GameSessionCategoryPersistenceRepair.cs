using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EduQuest.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class GameSessionCategoryPersistenceRepair : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
            UPDATE GameSessions gs
            SET CategoryId = COALESCE(
                (SELECT q.CategoryId
                 FROM SessionAnswers sa
                 INNER JOIN Questions q ON q.Id = sa.QuestionId
                 WHERE sa.GameSessionId = gs.Id
                 LIMIT 1),
                (SELECT Id FROM Categories WHERE IsActive = 1 ORDER BY Id LIMIT 1),
                0
            )
            WHERE CategoryId = 0;
            ");

            migrationBuilder.AddForeignKey(
                name: "FK_GameSessions_Categories_CategoryId",
                table: "GameSessions",
                column: "CategoryId",
                principalTable: "Categories",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_GameSessions_Categories_CategoryId",
                table: "GameSessions");

            migrationBuilder.DropIndex(
                name: "IX_GameSessions_CategoryId",
                table: "GameSessions");

            migrationBuilder.DropIndex(
                name: "IX_GameSessions_PlayerId_StartedAt",
                table: "GameSessions");

            migrationBuilder.DropColumn(
                name: "CategoryId",
                table: "GameSessions");
        }
    }
}
