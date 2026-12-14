using Microsoft.EntityFrameworkCore;
using OneGround.ZGW.DataAccess;
using OneGround.ZGW.DataAccess.AuditTrail;
using OneGround.ZGW.DataAccess.Migrations;
using OneGround.ZGW.DataAccess.NumberGenerator;
using OneGround.ZGW.Documenten.DataModel.Authorization;

namespace OneGround.ZGW.Documenten.DataModel;

public class DrcDbContext : BaseDbContext, IDbContextWithAuditTrail, IDataMigrationsDbContext, IDbContextWithNummerGenerator
{
    public DrcDbContext(DbContextOptions<DrcDbContext> options, IDbUserContext dbUserContext = null)
        : base(options, dbUserContext) { }

    public DbSet<FinishedDataMigration> FinishedDataMigrations { get; set; }

    public DbSet<EnkelvoudigInformatieObject> EnkelvoudigInformatieObjecten { get; set; }
    public DbSet<AuditTrailRegel> AuditTrailRegels { get; set; }
    public DbSet<AuditTrailDelta> AuditTrailDeltas { get; set; }
    public DbSet<EnkelvoudigInformatieObjectVersie> EnkelvoudigInformatieObjectVersies { get; set; }
    public DbSet<BestandsDeel> BestandsDelen { get; set; }
    public DbSet<ObjectInformatieObject> ObjectInformatieObjecten { get; set; }
    public DbSet<GebruiksRecht> GebruiksRechten { get; set; }
    public DbSet<Verzending> Verzendingen { get; set; }
    public DbSet<OrganisatieNummer> OrganisatieNummers { get; set; }
    public DbSet<TempInformatieObjectAuthorization> TempInformatieObjectAuthorization { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasPostgresExtension("pgcrypto");
        modelBuilder.HasPostgresExtension("postgis");

        modelBuilder
            .Entity<TempInformatieObjectAuthorization>()
            .ToTable(nameof(TempInformatieObjectAuthorization), t => t.ExcludeFromMigrations())
            .ToView(nameof(TempInformatieObjectAuthorization))
            .HasKey(t => t.InformatieObjectType);

        modelBuilder.Entity<EnkelvoudigInformatieObjectVersie>().HasIndex(e => e.Bronorganisatie);

        modelBuilder.Entity<EnkelvoudigInformatieObjectVersie>().HasIndex(e => e.Identificatie);

        modelBuilder
            .Entity<EnkelvoudigInformatieObjectVersie>()
            .HasIndex(e => new
            {
                e.Owner,
                e.Identificatie,
                e.Versie,
            })
            .IsUnique()
            .HasDatabaseName("IX_eiov_owner_identificatie_versie");
        //.HasFilter($"creationtime > '{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}'"); // Note: Removed filter here. Stored in database once; not here at startup, otherwise the index will not be used for queries with creationtime filter in the past. The creationtime filter is needed to prevent unique constraint violation when creating a new version of an existing information object with the same identificatie and versie, but with a different creationtime. By filtering out old versions, we can ensure that the unique constraint is only applied to the latest version of each information object.

        modelBuilder.Entity<EnkelvoudigInformatieObjectVersie>().HasIndex(e => e.Inhoud); // Note: In Inhoud the DMS urn's are stored to the underlying documentservice providers (Ceph, MongoDB, etc). To count the organisation total storage size efficient an index is added therefore

        modelBuilder
            .Entity<EnkelvoudigInformatieObjectVersie>()
            .HasIndex(e => new
            {
                e.Owner,
                e.Inhoud,
                e.Vertrouwelijkheidaanduiding,
            })
            .IsDescending(false, false, true);

        modelBuilder
            .Entity<EnkelvoudigInformatieObjectVersie>()
            .HasIndex(e => new
            {
                e.Owner,
                e.Inhoud,
                e.Vertrouwelijkheidaanduiding,
                e.EnkelvoudigInformatieObjectId,
            })
            .IsDescending(false, false, true, false)
            .IncludeProperties(e => e.Bestandsomvang)
            .HasFilter($"{nameof(EnkelvoudigInformatieObjectVersie.Bestandsomvang)} IS NOT NULL");

        modelBuilder.Entity<EnkelvoudigInformatieObjectVersie>().HasIndex(b => b.EnkelvoudigInformatieObjectId);

        // Note: We sould have versie DESC in the index but it is not possible in EF right now
        modelBuilder
            .Entity<EnkelvoudigInformatieObjectVersie>()
            .HasIndex(b => new
            {
                b.Owner,
                b.EnkelvoudigInformatieObjectId,
                b.Versie,
                b.Vertrouwelijkheidaanduiding,
            })
            .IsDescending(false, false, true, false);

        modelBuilder.Entity<ObjectInformatieObject>().HasIndex(e => e.InformatieObjectId);

        modelBuilder.Entity<ObjectInformatieObject>().HasIndex(e => e.Object);

        modelBuilder.Entity<ObjectInformatieObject>().HasIndex("Object", "InformatieObjectId", "ObjectType").IsUnique();

        modelBuilder.Entity<AuditTrailRegel>().HasIndex(p => p.HoofdObjectId);

        modelBuilder
            .Entity<AuditTrailDelta>()
            .HasIndex(a => new
            {
                a.HoofdObjectId,
                a.ResourceId,
                a.Versie,
            })
            .IsDescending(false, false, true);

        modelBuilder.Entity<AuditTrailDelta>().HasIndex(p => p.AanmaakDatum);

        modelBuilder.Entity<AuditTrailDelta>().HasIndex(a => new { a.HoofdObjectId, a.AanmaakDatum }).IsDescending(false, true);

        modelBuilder.Entity<Verzending>().HasIndex(e => e.AardRelatie);

        modelBuilder.Entity<Verzending>().HasIndex(e => e.Betrokkene);

        // Supports the auth COUNT query: JOIN on InformatieObjectType + WHERE LatestVertrouwelijkheidAanduiding <= MaxVha
        modelBuilder
            .Entity<EnkelvoudigInformatieObject>()
            .HasIndex(e => new
            {
                e.Owner,
                e.LatestInformatieObjectType,
                e.LatestVertrouwelijkheidAanduiding,
            })
            .HasDatabaseName("t3b_IX_eio_owner_iot_latest_vha");

        modelBuilder
            .Entity<EnkelvoudigInformatieObjectVersie>()
            .HasIndex(e => new
            {
                e.Owner,
                e.Id,
                e.Vertrouwelijkheidaanduiding,
            });

        modelBuilder
            .Entity<EnkelvoudigInformatieObjectVersie>()
            .HasIndex(e => e.Id)
            .HasDatabaseName("idx_e0_light_covering")
            .IncludeProperties(e => new
            {
                e.Owner,
                e.Vertrouwelijkheidaanduiding,
                e.EnkelvoudigInformatieObjectId,
                e.Bronorganisatie,
                e.Identificatie,
            });

        // GIN index on Trefwoorden array column for efficient overlap queries (trefwoorden filter)
        modelBuilder.Entity<EnkelvoudigInformatieObjectVersie>().HasIndex(e => e.Trefwoorden).HasMethod("gin");

        // Covering index for the paginated list query: index scan on (Owner, Id) with inline auth predicate.
        // IncludeProperties allows Index Only Scan — no heap access needed to evaluate the inline
        // OR conditions on InformatieObjectType and LatestVertrouwelijkheidAanduiding.
        modelBuilder
            .Entity<EnkelvoudigInformatieObject>()
            .HasIndex(e => new { e.Owner, e.Id })
            .IncludeProperties(e => new { e.LatestInformatieObjectType, e.LatestVertrouwelijkheidAanduiding })
            .HasDatabaseName("t3b_IX_eio_owner_id_incl_type_latest_vha");

        // Covering index for cursor-based pagination on (CreationTime DESC, Id ASC).
        // Allows Index Only Scan with inline auth predicate — no heap access needed to evaluate
        // InformatieObjectType and LatestVertrouwelijkheidAanduiding from the INCLUDE columns.
        modelBuilder
            .Entity<EnkelvoudigInformatieObject>()
            .HasIndex(e => new
            {
                e.Owner,
                e.CreationTime,
                e.Id,
            })
            .IsDescending(false, true, false)
            .IncludeProperties(e => new { e.LatestInformatieObjectType, e.LatestVertrouwelijkheidAanduiding })
            .HasDatabaseName("t3b_IX_eio_owner_creationtime_id_incl_type_vha");

        // Define 1:N relation between EnkelvoudigInformatieObject and EnkelvoudigInformatieObjectVersie
        modelBuilder
            .Entity<EnkelvoudigInformatieObjectVersie>()
            .HasOne(e => e.InformatieObject)
            .WithMany(e => e.EnkelvoudigInformatieObjectVersies)
            .HasForeignKey(e => e.EnkelvoudigInformatieObjectId)
            .IsRequired();

        // Define 1:1 relation between LatestEnkelvoudigInformatieObjectVersie and EnkelvoudigInformatieObject
        modelBuilder
            .Entity<EnkelvoudigInformatieObjectVersie>()
            .HasOne(e => e.LatestInformatieObject)
            .WithOne(e => e.LatestEnkelvoudigInformatieObjectVersie)
            .HasForeignKey<EnkelvoudigInformatieObject>(e => e.LatestEnkelvoudigInformatieObjectVersieId);

        // Source: https://www.npgsql.org/efcore/misc/collations-and-case-sensitivity.html?tabs=data-annotations
        // And:    https://dba.stackexchange.com/questions/255780/case-insensitive-collation-still-comparing-case-sensitive
        // And:    https://stackoverflow.com/questions/70739480/change-postgres-to-case-insensitive
        modelBuilder.HasCollation("ci_collation", locale: "@colStrength=secondary", provider: "icu", deterministic: false);

        modelBuilder.Entity<ObjectInformatieObject>().Property(c => c.Object).UseCollation("ci_collation");

        modelBuilder.Entity<Verzending>().Property(c => c.Betrokkene).UseCollation("ci_collation");

        // Configure optimistic concurrency. Declare PostgreSQL xmin. PostgreSQL automatically maintains an xmin system column for every row, which is updated on every modification. This serves as a natural concurrency token.
        modelBuilder.Entity<EnkelvoudigInformatieObject>(builder =>
        {
            builder.Property(p => p.RowVersion).HasColumnName("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
        });

        modelBuilder.Entity<EnkelvoudigInformatieObjectVersie>(builder =>
        {
            builder.Property(p => p.RowVersion).HasColumnName("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
        });

        modelBuilder.Entity<ObjectInformatieObject>(builder =>
        {
            builder.Property(p => p.RowVersion).HasColumnName("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
        });

        modelBuilder.Entity<Verzending>(builder =>
        {
            builder.Property(p => p.RowVersion).HasColumnName("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
        });

        modelBuilder.Entity<GebruiksRecht>(builder =>
        {
            builder.Property(p => p.RowVersion).HasColumnName("xmin").IsConcurrencyToken().ValueGeneratedOnAddOrUpdate();
        });
    }
}
