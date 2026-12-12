using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TripMate.Migrations
{
    /// <inheritdoc />
    public partial class AddTripMemberUser : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "TripMembers",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TripMembers_UserId",
                table: "TripMembers",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_TripMembers_AspNetUsers_UserId",
                table: "TripMembers",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TripMembers_AspNetUsers_UserId",
                table: "TripMembers");

            migrationBuilder.DropIndex(
                name: "IX_TripMembers_UserId",
                table: "TripMembers");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "TripMembers");
        }
    }
}
