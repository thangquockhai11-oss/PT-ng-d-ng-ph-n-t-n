using FileProcessing.Shared.Models;
using Microsoft.EntityFrameworkCore;

namespace FileProcessing.Infrastructure.Data;

public sealed class ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) : DbContext(options)
{
    public DbSet<FileRecord> Files => Set<FileRecord>();
    public DbSet<ProcessingJob> ProcessingJobs => Set<ProcessingJob>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<FileRecord>(entity =>
        {
            entity.ToTable("Files");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.OriginalFileName).HasMaxLength(255).IsRequired();
            entity.Property(x => x.StoredFileName).HasMaxLength(255).IsRequired();
            entity.Property(x => x.FilePath).HasMaxLength(1024).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(255).IsRequired();
            entity.Property(x => x.UploadedAt).IsRequired();
            entity.HasIndex(x => x.UploadedAt);
        });

        modelBuilder.Entity<ProcessingJob>(entity =>
        {
            entity.ToTable("ProcessingJobs");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ProcessingType).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.Status).HasConversion<string>().HasMaxLength(24).IsRequired();
            entity.Property(x => x.ResultFilePath).HasMaxLength(1024);
            entity.Property(x => x.ErrorMessage).HasMaxLength(2000);
            entity.Property(x => x.Parameters).HasColumnType("nvarchar(max)");
            entity.HasOne(x => x.File)
                .WithMany(x => x.Jobs)
                .HasForeignKey(x => x.FileId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(x => x.Status);
            entity.HasIndex(x => x.CreatedAt);
            entity.HasIndex(x => x.FileId);
        });
    }
}
