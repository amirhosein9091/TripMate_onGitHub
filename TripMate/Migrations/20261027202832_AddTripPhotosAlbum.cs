using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TripMate.Migrations
{
    /// <inheritdoc />
    public partial class AddTripPhotosAlbum : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TripPhotos_AspNetUsers_UploadedById",
                table: "TripPhotos");

            migrationBuilder.DropIndex(
                name: "IX_TripPhotos_UploadedById",
                table: "TripPhotos");

            migrationBuilder.DropColumn(
                name: "UploadedById",
                table: "TripPhotos");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "TripPhotos",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_TripPhotos_UserId",
                table: "TripPhotos",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_TripPhotos_AspNetUsers_UserId",
                table: "TripPhotos",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_TripPhotos_AspNetUsers_UserId",
                table: "TripPhotos");

            migrationBuilder.DropIndex(
                name: "IX_TripPhotos_UserId",
                table: "TripPhotos");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "TripPhotos",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AddColumn<string>(
                name: "UploadedById",
                table: "TripPhotos",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TripPhotos_UploadedById",
                table: "TripPhotos",
                column: "UploadedById");

            migrationBuilder.AddForeignKey(
                name: "FK_TripPhotos_AspNetUsers_UploadedById",
                table: "TripPhotos",
                column: "UploadedById",
                principalTable: "AspNetUsers",
                principalColumn: "Id");
        }
    }
}
