using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace RigRescue.Migrations
{
    /// <inheritdoc />
    public partial class AddAttachmentsAndPriceQuote : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AttachmentName",
                table: "TicketMessages",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttachmentPath",
                table: "TicketMessages",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttachmentName",
                table: "ServiceRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AttachmentPath",
                table: "ServiceRequests",
                type: "TEXT",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "EstimatedPrice",
                table: "ServiceRequests",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AttachmentName",
                table: "TicketMessages");

            migrationBuilder.DropColumn(
                name: "AttachmentPath",
                table: "TicketMessages");

            migrationBuilder.DropColumn(
                name: "AttachmentName",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "AttachmentPath",
                table: "ServiceRequests");

            migrationBuilder.DropColumn(
                name: "EstimatedPrice",
                table: "ServiceRequests");
        }
    }
}
