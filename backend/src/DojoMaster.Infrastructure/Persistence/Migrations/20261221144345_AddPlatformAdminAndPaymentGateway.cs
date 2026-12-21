using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DojoMaster.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPlatformAdminAndPaymentGateway : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_AcademyId_Cpf",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_AcademyId_Email",
                table: "Users");

            migrationBuilder.AlterColumn<Guid>(
                name: "AcademyId",
                table: "Users",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "ExternalCustomerId",
                table: "Students",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsActive",
                table: "Academies",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.CreateTable(
                name: "AcademyPaymentConfigs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AcademyId = table.Column<Guid>(type: "uuid", nullable: false),
                    Provider = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Environment = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    EncryptedApiKey = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: false),
                    ApiKeyLast4 = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    EncryptedWebhookToken = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    WebhookTokenLast4 = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    ConnectedAccountName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    ConnectedAccountDocument = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    ConnectedWalletId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    LastTestedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedByUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AcademyPaymentConfigs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AcademyPaymentConfigs_Academies_AcademyId",
                        column: x => x.AcademyId,
                        principalTable: "Academies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "PaymentConfigAuditLogs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AcademyId = table.Column<Guid>(type: "uuid", nullable: false),
                    ChangedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Action = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    PreviousAccountSummary = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    NewAccountSummary = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PaymentConfigAuditLogs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PaymentConfigAuditLogs_Academies_AcademyId",
                        column: x => x.AcademyId,
                        principalTable: "Academies",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Users_AcademyId_Cpf",
                table: "Users",
                columns: new[] { "AcademyId", "Cpf" },
                unique: true,
                filter: "\"Cpf\" IS NOT NULL AND \"AcademyId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_AcademyId_Email",
                table: "Users",
                columns: new[] { "AcademyId", "Email" },
                unique: true,
                filter: "\"AcademyId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true,
                filter: "\"AcademyId\" IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_AcademyPaymentConfigs_AcademyId",
                table: "AcademyPaymentConfigs",
                column: "AcademyId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentConfigAuditLogs_AcademyId_CreatedAtUtc",
                table: "PaymentConfigAuditLogs",
                columns: new[] { "AcademyId", "CreatedAtUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AcademyPaymentConfigs");

            migrationBuilder.DropTable(
                name: "PaymentConfigAuditLogs");

            migrationBuilder.DropIndex(
                name: "IX_Users_AcademyId_Cpf",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_AcademyId_Email",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "IX_Users_Email",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ExternalCustomerId",
                table: "Students");

            migrationBuilder.DropColumn(
                name: "IsActive",
                table: "Academies");

            migrationBuilder.AlterColumn<Guid>(
                name: "AcademyId",
                table: "Users",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_AcademyId_Cpf",
                table: "Users",
                columns: new[] { "AcademyId", "Cpf" },
                unique: true,
                filter: "\"Cpf\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_AcademyId_Email",
                table: "Users",
                columns: new[] { "AcademyId", "Email" },
                unique: true);
        }
    }
}
