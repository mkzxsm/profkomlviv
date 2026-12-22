using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Backend.Migrations
{
    /// <inheritdoc />
    public partial class MergeDuplicateSignatureTables : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SignatureSessions");

            migrationBuilder.DropTable(
                name: "SignedDocumentsRegistry");

            migrationBuilder.AddColumn<Guid>(
                name: "TemplateId",
                table: "SignatureRecords",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<Guid>(
                name: "TemporaryInstanceId",
                table: "SignatureRecords",
                type: "char(36)",
                nullable: true,
                collation: "ascii_general_ci");

            migrationBuilder.CreateIndex(
                name: "IX_SignatureRecords_TemplateId",
                table: "SignatureRecords",
                column: "TemplateId");

            migrationBuilder.CreateIndex(
                name: "IX_SignatureRecords_TemporaryInstanceId",
                table: "SignatureRecords",
                column: "TemporaryInstanceId");

            migrationBuilder.AddForeignKey(
                name: "FK_SignatureRecords_DocumentTemplates_TemplateId",
                table: "SignatureRecords",
                column: "TemplateId",
                principalTable: "DocumentTemplates",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_SignatureRecords_TemporaryDocumentInstances_TemporaryInstanc~",
                table: "SignatureRecords",
                column: "TemporaryInstanceId",
                principalTable: "TemporaryDocumentInstances",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SignatureRecords_DocumentTemplates_TemplateId",
                table: "SignatureRecords");

            migrationBuilder.DropForeignKey(
                name: "FK_SignatureRecords_TemporaryDocumentInstances_TemporaryInstanc~",
                table: "SignatureRecords");

            migrationBuilder.DropIndex(
                name: "IX_SignatureRecords_TemplateId",
                table: "SignatureRecords");

            migrationBuilder.DropIndex(
                name: "IX_SignatureRecords_TemporaryInstanceId",
                table: "SignatureRecords");

            migrationBuilder.DropColumn(
                name: "TemplateId",
                table: "SignatureRecords");

            migrationBuilder.DropColumn(
                name: "TemporaryInstanceId",
                table: "SignatureRecords");

            migrationBuilder.CreateTable(
                name: "SignatureSessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    DocumentInstanceId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    DeeplinkRequestId = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ExternalSessionId = table.Column<string>(type: "varchar(128)", maxLength: 128, nullable: true)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SignatureProvider = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(32)", maxLength: 32, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignatureSessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SignatureSessions_TemporaryDocumentInstances_DocumentInstanc~",
                        column: x => x.DocumentInstanceId,
                        principalTable: "TemporaryDocumentInstances",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SignedDocumentsRegistry",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    TemplateId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    DocumentInstanceId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Sha256Hash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SignedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    SignedFilePath = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SignerFullName = table.Column<string>(type: "varchar(100)", maxLength: 100, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    Status = table.Column<string>(type: "varchar(16)", maxLength: 16, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SignedDocumentsRegistry", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SignedDocumentsRegistry_DocumentTemplates_TemplateId",
                        column: x => x.TemplateId,
                        principalTable: "DocumentTemplates",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_SignatureSessions_DeeplinkRequestId",
                table: "SignatureSessions",
                column: "DeeplinkRequestId");

            migrationBuilder.CreateIndex(
                name: "IX_SignatureSessions_DocumentInstanceId",
                table: "SignatureSessions",
                column: "DocumentInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_SignatureSessions_ExternalSessionId",
                table: "SignatureSessions",
                column: "ExternalSessionId");

            migrationBuilder.CreateIndex(
                name: "IX_SignedDocumentsRegistry_DocumentInstanceId",
                table: "SignedDocumentsRegistry",
                column: "DocumentInstanceId");

            migrationBuilder.CreateIndex(
                name: "IX_SignedDocumentsRegistry_SignedAt",
                table: "SignedDocumentsRegistry",
                column: "SignedAt");

            migrationBuilder.CreateIndex(
                name: "IX_SignedDocumentsRegistry_TemplateId",
                table: "SignedDocumentsRegistry",
                column: "TemplateId");
        }
    }
}
