using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sps.Apim.SelfServe.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddOnboardingRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "OnboardingRequests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ApiName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ApiDisplayName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    ApiVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    BaseBackendUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    BackendScopeIdKeyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    FrontendClientIdKeyName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    TenantId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    RateLimitCalls = table.Column<int>(type: "int", nullable: false),
                    RateLimitPeriodSeconds = table.Column<int>(type: "int", nullable: false),
                    DevelopmentBackendUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    TestBackendUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    PreProductionBackendUrl = table.Column<string>(type: "nvarchar(2048)", maxLength: 2048, nullable: false),
                    Status = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false),
                    OpenApiFileName = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: true),
                    OpenApiDocument = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    OpenApiFormatVersion = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    OpenApiTitle = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    OpenApiApiVersion = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    OpenApiPathCount = table.Column<int>(type: "int", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    OpenApiValidatedAtUtc = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OnboardingRequests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OnboardingRequests_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingRequests_CreatedAtUtc",
                table: "OnboardingRequests",
                column: "CreatedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_OnboardingRequests_UserId_Status",
                table: "OnboardingRequests",
                columns: new[] { "UserId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "OnboardingRequests");
        }
    }
}
