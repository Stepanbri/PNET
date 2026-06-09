namespace Axiom.Infrastructure.Data;

using Axiom.Domain.Entities;
using Microsoft.EntityFrameworkCore;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<QuestionPack> QuestionPacks => Set<QuestionPack>();
    public DbSet<Question> Questions => Set<Question>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure User -> QuestionPack relation
        modelBuilder.Entity<QuestionPack>()
            .HasOne(qp => qp.Creator)
            .WithMany(u => u.QuestionPacks)
            .HasForeignKey(qp => qp.CreatorId)
            .OnDelete(DeleteBehavior.Cascade);

        // Configure QuestionPack -> Question relation
        modelBuilder.Entity<Question>()
            .HasOne(q => q.QuestionPack)
            .WithMany(qp => qp.Questions)
            .HasForeignKey(q => q.QuestionPackId)
            .OnDelete(DeleteBehavior.Cascade);
            
        // Username unique
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Username)
            .IsUnique();
    }
}
