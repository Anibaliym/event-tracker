using System.Net;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventTracking.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddEventIpAddress : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<IPAddress>(
                name: "ip_address",
                table: "events",
                type: "inet",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ip_address",
                table: "events");
        }
    }
}
