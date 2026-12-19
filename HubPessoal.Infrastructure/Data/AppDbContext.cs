using HubPessoal.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace HubPessoal.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<NoteFolder> NoteFolders => Set<NoteFolder>();
    public DbSet<Note> Notes => Set<Note>();
    public DbSet<HubTask> Tasks => Set<HubTask>();
    public DbSet<Routine> Routines => Set<Routine>();
    public DbSet<RoutineItem> RoutineItems => Set<RoutineItem>();
    public DbSet<ActivityTemplate> ActivityTemplates => Set<ActivityTemplate>();
    public DbSet<SyncCommit> SyncCommits => Set<SyncCommit>();
    public DbSet<SyncCommitFile> SyncCommitFiles => Set<SyncCommitFile>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>(entity =>
        {
            entity.HasIndex(u => u.Username).IsUnique();
        });

        modelBuilder.Entity<NoteFolder>(entity =>
        {
            entity.HasIndex(f => new { f.ParentFolderId, f.Name }).IsUnique();

            entity.HasOne<NoteFolder>()
                .WithMany()
                .HasForeignKey(f => f.ParentFolderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Note>(entity =>
        {
            entity.HasIndex(n => new { n.FolderId, n.Title }).IsUnique();

            entity.HasOne<NoteFolder>()
                .WithMany()
                .HasForeignKey(n => n.FolderId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<HubTask>(entity =>
        {
            entity.ToTable("Tasks");

            entity.Property(t => t.Title).HasMaxLength(200);
            entity.Property(t => t.Description).HasMaxLength(4000);
            entity.Property(t => t.Status).HasConversion<string>().HasMaxLength(20);

            entity.HasIndex(t => t.Status);

            entity.HasOne<Note>()
                .WithMany()
                .HasForeignKey(t => t.NoteId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<Routine>(entity =>
        {
            entity.Property(r => r.Id).ValueGeneratedNever();
            entity.Property(r => r.Name).HasMaxLength(80);

            entity.HasIndex(r => new { r.StartDate, r.EndDate });

            entity.ToTable(t => t.HasCheckConstraint(
                "CK_Routines_Period",
                "\"EndDate\" IS NULL OR \"EndDate\" >= \"StartDate\""));

            entity.HasMany(r => r.Items)
                .WithOne()
                .HasForeignKey(i => i.RoutineId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RoutineItem>(entity =>
        {
            entity.Property(i => i.Id).ValueGeneratedNever();
            entity.Property(i => i.Name).HasMaxLength(120);
            entity.Property(i => i.Kind).HasConversion<string>().HasMaxLength(20);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_RoutineItems_Times", "\"StartTime\" < \"EndTime\"");
                t.HasCheckConstraint("CK_RoutineItems_DaysOfWeek", "\"DaysOfWeek\" BETWEEN 1 AND 127");
            });

            entity.HasMany(i => i.Activities)
                .WithOne()
                .HasForeignKey(a => a.RoutineItemId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ActivityTemplate>(entity =>
        {
            entity.Property(a => a.Id).ValueGeneratedNever();
            entity.Property(a => a.Title).HasMaxLength(120);
        });

        modelBuilder.Entity<SyncCommit>(entity =>
        {
            entity.HasIndex(c => c.CommitHash).IsUnique();
            entity.HasIndex(c => c.CommittedAt);

            entity.HasMany(c => c.Files)
                .WithOne()
                .HasForeignKey(f => f.SyncCommitId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
