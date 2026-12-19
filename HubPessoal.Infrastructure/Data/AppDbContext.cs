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
