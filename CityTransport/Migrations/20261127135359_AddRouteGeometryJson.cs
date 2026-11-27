using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CityTransport.Migrations
{
    /// <inheritdoc />
    public partial class AddRouteGeometryJson : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RouteGeometryJson",
                table: "Routes",
                type: "text",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Routes",
                keyColumn: "Id",
                keyValue: new Guid("33333333-3333-3333-3333-333333333333"),
                column: "RouteGeometryJson",
                value: null);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RouteGeometryJson",
                table: "Routes");
        }
    }
}
