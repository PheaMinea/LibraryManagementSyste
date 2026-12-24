using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LibraryManagementSystem.Data.Migrations
{
    /// <inheritdoc />
    public partial class DigitalLibrary : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "DigitalFileName",
                table: "Books",
                type: "varchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "DigitalFileSizeBytes",
                table: "Books",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "MemberBookReadingProgress",
                columns: table => new
                {
                    MemberId = table.Column<int>(type: "int", nullable: false),
                    BookId = table.Column<int>(type: "int", nullable: false),
                    PageNumber = table.Column<int>(type: "int", nullable: false),
                    LastReadAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MemberBookReadingProgress", x => new { x.MemberId, x.BookId });
                    table.ForeignKey(
                        name: "FK_MemberBookReadingProgress_Books_BookId",
                        column: x => x.BookId,
                        principalTable: "Books",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_MemberBookReadingProgress_Members_MemberId",
                        column: x => x.MemberId,
                        principalTable: "Members",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_MemberBookReadingProgress_BookId",
                table: "MemberBookReadingProgress",
                column: "BookId");

            migrationBuilder.CreateIndex(
                name: "IX_MemberBookReadingProgress_MemberId_LastReadAtUtc",
                table: "MemberBookReadingProgress",
                columns: new[] { "MemberId", "LastReadAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MemberBookReadingProgress");

            migrationBuilder.DropColumn(
                name: "DigitalFileName",
                table: "Books");

            migrationBuilder.DropColumn(
                name: "DigitalFileSizeBytes",
                table: "Books");
        }
    }
}
