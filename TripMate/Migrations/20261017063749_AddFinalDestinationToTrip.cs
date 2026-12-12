using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TripMate.Migrations
{
    /// <inheritdoc />
    public partial class AddFinalDestinationToTrip : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "FinalDestinationOptionId",
                table: "Trips",
                type: "int",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "FinalDestinationOptionId",
                table: "Trips");
        }
    }
}
