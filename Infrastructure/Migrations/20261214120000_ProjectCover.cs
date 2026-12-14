using Microsoft.EntityFrameworkCore.Migrations;

namespace TaleGraph.Infrastructure.Migrations;

public partial class ProjectCover : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.AddColumn<byte[]>(name: "CoverImage", table: "Projects", type: "BLOB", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropColumn(name: "CoverImage", table: "Projects");
}
