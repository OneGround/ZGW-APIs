using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OneGround.ZGW.Catalogi.DataModel.Migrations
{
    /// <inheritdoc />
    public partial class add_table_resultaattypeinformatieobjecttypen : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "resultaattypeinformatieobjecttypen",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    resultaattype_id = table.Column<Guid>(type: "uuid", nullable: false),
                    informatieobjecttype_omschrijving = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    owner = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: false),
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_resultaattypeinformatieobjecttypen", x => x.id);
                    table.ForeignKey(
                        name: "FK_resultaattypeinformatieobjecttypen_resultaattypen_resultaat~",
                        column: x => x.resultaattype_id,
                        principalTable: "resultaattypen",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade
                    );
                }
            );

            migrationBuilder.CreateIndex(
                name: "IX_resultaattypeinformatieobjecttypen_resultaattype_id",
                table: "resultaattypeinformatieobjecttypen",
                column: "resultaattype_id"
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(name: "resultaattypeinformatieobjecttypen");
        }
    }
}
