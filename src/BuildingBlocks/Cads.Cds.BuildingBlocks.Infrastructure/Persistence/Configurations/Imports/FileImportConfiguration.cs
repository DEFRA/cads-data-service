using Cads.Cds.BuildingBlocks.Application.Extensions;
using Cads.Cds.BuildingBlocks.Application.Schema;
using Cads.Cds.BuildingBlocks.Core.Domain.Imports;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Cads.Cds.BuildingBlocks.Infrastructure.Persistence.Configurations.Imports;

public class FileImportConfiguration : IEntityTypeConfiguration<FileImport>
{
    public void Configure(EntityTypeBuilder<FileImport> builder)
    {
        builder.ToTable(
            "cts_file_imports",
            SchemaName.Cads.GetDescription(),
            table =>
            {
                table.HasCheckConstraint(
                    "cts_file_imports_rows_found_check",
                    "rows_found >= 0");

                table.HasCheckConstraint(
                    "cts_file_imports_total_rows_to_process_check",
                    "total_rows_to_process >= 0");
            });

        // PK
        builder.HasKey(x => x.Id)
            .HasName("cts_file_imports_pkey");

        builder.Property(x => x.Id)
            .HasColumnName("cts_file_import_id")
            .UseIdentityAlwaysColumn();

        // Core fields
        builder.Property(x => x.DestinationTableName)
            .HasColumnName("destination_table_name")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.FileName)
            .HasColumnName("file_name")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.DestinationPrefix)
            .HasColumnName("destination_prefix")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.LastFilePartImported)
          .HasColumnName("last_file_part_imported")
          .HasColumnType("text");

        builder.Property(x => x.TotalRowsToProcess)
            .HasColumnName("total_rows_to_process")
            .HasColumnType("bigint")
            .IsRequired();

        builder.Property(x => x.RowsFound)
            .HasColumnName("rows_found")
            .HasColumnType("bigint")
            .HasDefaultValue(0)
            .IsRequired();

        builder.Property(x => x.RowsImported)
           .HasColumnName("rows_imported")
           .HasColumnType("bigint")
           .HasDefaultValue(0)
           .IsRequired();

        // Status fields
        builder.Property(x => x.ImportStatus)
            .HasColumnName("import_status_id")
            .HasColumnType("smallint")
            .IsRequired();

        builder.Property(x => x.ProcessingStatus)
            .HasColumnName("processing_status_id")
            .HasColumnType("smallint")
            .IsRequired();

        // Timestamps
        builder.Property(x => x.AddedAt)
            .HasColumnName("added_at")
            .HasColumnType("timestamptz")
            .HasDefaultValueSql("clock_timestamp()")
            .IsRequired();

        builder.Property(x => x.ImportStartAt)
            .HasColumnName("import_start_at")
            .HasColumnType("timestamptz");

        builder.Property(x => x.ImportEndAt)
            .HasColumnName("import_end_at")
            .HasColumnType("timestamptz");

        builder.Property(x => x.ProcessingStartAt)
            .HasColumnName("processing_start_at")
            .HasColumnType("timestamptz");

        builder.Property(x => x.ProcessingEndAt)
            .HasColumnName("processing_end_at")
            .HasColumnType("timestamptz");

        builder.Property(x => x.FailedAttempts)
            .HasColumnName("failed_attempts")
            .HasColumnType("smallint");

        builder.Property(x => x.LastErrorReason)
            .HasColumnName("last_error_reason")
            .HasColumnType("text");

        builder.Property(x => x.GroupKey)
            .HasColumnName("group_key")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.ImportType)
            .HasColumnName("import_type")
            .HasColumnType("text")
            .IsRequired();

        builder.Property(x => x.BatchDate)
            .HasColumnName("batch_date")
            .HasColumnType("timestamptz")
            .IsRequired();

        builder.Property(x => x.ImportAmendmentsMade)
            .HasColumnName("amendments_made_flag")
            .HasColumnType("boolean")
            .IsRequired();

        builder.HasIndex(x => x.FileName)
            .HasDatabaseName("cts_file_imports_file_name_idx")
            .IsUnique();

        builder.HasIndex(x => x.GroupKey)
            .HasDatabaseName("cts_file_imports_group_key_idx");
    }
}