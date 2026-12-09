using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TaleGraph.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SceneParent : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ParentId",
                table: "Scenes",
                type: "INTEGER",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Scenes_ParentId",
                table: "Scenes",
                column: "ParentId");

            migrationBuilder.AddForeignKey(
                name: "FK_Scenes_Scenes_ParentId",
                table: "Scenes",
                column: "ParentId",
                principalTable: "Scenes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Scenes_Scenes_ParentId",
                table: "Scenes");

            migrationBuilder.DropIndex(
                name: "IX_Scenes_ParentId",
                table: "Scenes");

            migrationBuilder.DropColumn(
                name: "ParentId",
                table: "Scenes");
        }
    }
}
