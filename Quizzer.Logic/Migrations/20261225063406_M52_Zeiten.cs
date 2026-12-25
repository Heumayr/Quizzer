using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Quizzer.Logic.Migrations
{
    /// <inheritdoc />
    public partial class M52_Zeiten : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MediaEndMs",
                schema: "question",
                table: "QuestionStepResource",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "MediaStartMs",
                schema: "question",
                table: "QuestionStepResource",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "AnswerSeconds",
                schema: "question",
                table: "QuestionBase",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AnswerSeconds",
                schema: "base",
                table: "Game",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MediaEndMs",
                schema: "question",
                table: "QuestionStepResource");

            migrationBuilder.DropColumn(
                name: "MediaStartMs",
                schema: "question",
                table: "QuestionStepResource");

            migrationBuilder.DropColumn(
                name: "AnswerSeconds",
                schema: "question",
                table: "QuestionBase");

            migrationBuilder.DropColumn(
                name: "AnswerSeconds",
                schema: "base",
                table: "Game");
        }
    }
}
