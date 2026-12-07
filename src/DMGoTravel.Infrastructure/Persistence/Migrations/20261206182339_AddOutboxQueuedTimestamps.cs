using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DMGoTravel.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddOutboxQueuedTimestamps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "QueuedAtUtc",
                table: "pending_audit_record",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "QueuedAtUtc",
                table: "notification_delivery",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "QueuedAtUtc",
                table: "pending_audit_record");

            migrationBuilder.DropColumn(
                name: "QueuedAtUtc",
                table: "notification_delivery");
        }
    }
}
