using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace OneGround.ZGW.Documenten.DataModel.Migrations
{
    /// <inheritdoc />
    public partial class move_informatieobjecttype_to_versie : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Note: PostgreSQL follows a column rename in every index that references it (key and INCLUDE columns), so the covering indexes
            // t3b_IX_eio_owner_creationtime_id_incl_type_vha, t3b_IX_eio_owner_id_incl_type_latest_vha and t3b_IX_eio_owner_iot_latest_vha
            // keep working on 'latest_informatieobjecttype' without being dropped/recreated (which would lock the large table).
            migrationBuilder.RenameColumn(
                name: "informatieobjecttype",
                table: "enkelvoudiginformatieobjecten",
                newName: "latest_informatieobjecttype"
            );

            // Nullable like latest_vertrouwelijkheidaanduiding: EIO and (latest) versie reference each other, so the EIO is inserted before the versie exists
            migrationBuilder.AlterColumn<string>(
                name: "latest_informatieobjecttype",
                table: "enkelvoudiginformatieobjecten",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200
            );

            // Nullable for now: the data (all versions get the informatieobjecttype of their parent) is NOT backfilled here, because updating this very large
            // table in one migration transaction is not feasible. It is backfilled in batches (a commit per batch) by a separate script that is run after this schema
            // migration: docs/drc/backfill_informatieobjecttype_versies.sql. Until then the code falls back on latest_informatieobjecttype of the document, and stamps the versions of a document when its type changes.
            migrationBuilder.AddColumn<string>(
                name: "informatieobjecttype",
                table: "enkelvoudiginformatieobjectversies",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true
            );
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(name: "informatieobjecttype", table: "enkelvoudiginformatieobjectversies");

            migrationBuilder.AlterColumn<string>(
                name: "latest_informatieobjecttype",
                table: "enkelvoudiginformatieobjecten",
                type: "character varying(200)",
                maxLength: 200,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(200)",
                oldMaxLength: 200,
                oldNullable: true
            );

            migrationBuilder.RenameColumn(
                name: "latest_informatieobjecttype",
                table: "enkelvoudiginformatieobjecten",
                newName: "informatieobjecttype"
            );
        }
    }
}
