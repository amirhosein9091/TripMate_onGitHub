using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TripMate.Migrations
{
    public partial class AddUniquePendingTripInvitation : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Keep the oldest pending invitation and close historical duplicates.
            migrationBuilder.Sql(@"
                WITH RankedPendingInvitations AS
                (
                    SELECT
                        Id,
                        ROW_NUMBER() OVER (
                            PARTITION BY TripId, InvitedUserId
                            ORDER BY CreatedAt, Id
                        ) AS RowNumber
                    FROM TripInvitations
                    WHERE Status = N'Pending'
                )
                UPDATE invitations
                SET
                    Status = N'Cancelled',
                    RespondedAt = COALESCE(invitations.RespondedAt, SYSUTCDATETIME())
                FROM TripInvitations AS invitations
                INNER JOIN RankedPendingInvitations AS ranked
                    ON invitations.Id = ranked.Id
                WHERE ranked.RowNumber > 1;
            ");

            migrationBuilder.CreateIndex(
                name: "IX_TripInvitations_TripId_InvitedUserId",
                table: "TripInvitations",
                columns: new[] { "TripId", "InvitedUserId" },
                unique: true,
                filter: "[Status] = N'Pending'");
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_TripInvitations_TripId_InvitedUserId",
                table: "TripInvitations");
        }
    }
}