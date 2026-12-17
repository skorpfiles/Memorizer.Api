using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SkorpFiles.Memorizer.Api.DataAccess.Migrations
{
    /// <inheritdoc />
    public partial class AddImagesAndMarkdownFlags : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "QuestionTextIsMarkdown",
                schema: "memorizer",
                table: "rQuestion",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "QuestionUntypedAnswerIsMarkdown",
                schema: "memorizer",
                table: "rQuestion",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "rImage",
                schema: "memorizer",
                columns: table => new
                {
                    ImageId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    OwnerId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    QuestionId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    ImageBlobName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ImageContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ImageSizeBytes = table.Column<long>(type: "bigint", nullable: false),
                    ImageWidth = table.Column<int>(type: "int", nullable: false),
                    ImageHeight = table.Column<int>(type: "int", nullable: false),
                    ObjectCreationTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ObjectIsRemoved = table.Column<bool>(type: "bit", nullable: false),
                    ObjectRemovalTime = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_rImage", x => x.ImageId);
                    table.ForeignKey(
                        name: "FK_rImage_AspNetUsers_OwnerId",
                        column: x => x.OwnerId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_rImage_rQuestion_QuestionId",
                        column: x => x.QuestionId,
                        principalSchema: "memorizer",
                        principalTable: "rQuestion",
                        principalColumn: "QuestionId");
                });

            migrationBuilder.CreateIndex(
                name: "IX_rImage_ImageBlobName",
                schema: "memorizer",
                table: "rImage",
                column: "ImageBlobName",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_rImage_OwnerId",
                schema: "memorizer",
                table: "rImage",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_rImage_QuestionId",
                schema: "memorizer",
                table: "rImage",
                column: "QuestionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "rImage",
                schema: "memorizer");

            migrationBuilder.DropColumn(
                name: "QuestionTextIsMarkdown",
                schema: "memorizer",
                table: "rQuestion");

            migrationBuilder.DropColumn(
                name: "QuestionUntypedAnswerIsMarkdown",
                schema: "memorizer",
                table: "rQuestion");
        }
    }
}
