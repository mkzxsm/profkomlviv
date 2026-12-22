using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class AddCreatedByAdminToNewsAndDocuments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "CreatedByAdminId",
                table: "News",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CreatedByAdminId",
                table: "Documents",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_News_CreatedByAdminId",
                table: "News",
                column: "CreatedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_Documents_CreatedByAdminId",
                table: "Documents",
                column: "CreatedByAdminId");

            migrationBuilder.AddForeignKey(
                name: "FK_Documents_Admins_CreatedByAdminId",
                table: "Documents",
                column: "CreatedByAdminId",
                principalTable: "Admins",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_News_Admins_CreatedByAdminId",
                table: "News",
                column: "CreatedByAdminId",
                principalTable: "Admins",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Documents_Admins_CreatedByAdminId",
                table: "Documents");

            migrationBuilder.DropForeignKey(
                name: "FK_News_Admins_CreatedByAdminId",
                table: "News");

            migrationBuilder.DropIndex(
                name: "IX_News_CreatedByAdminId",
                table: "News");

            migrationBuilder.DropIndex(
                name: "IX_Documents_CreatedByAdminId",
                table: "Documents");

            migrationBuilder.DropColumn(
                name: "CreatedByAdminId",
                table: "News");

            migrationBuilder.DropColumn(
                name: "CreatedByAdminId",
                table: "Documents");
        }
    }
}
