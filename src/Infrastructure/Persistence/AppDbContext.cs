using Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<BookRow> Books => Set<BookRow>();
    public DbSet<CopyRow> Copies => Set<CopyRow>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<BookRow>(book =>
        {
            book.ToTable("Books");
            book.HasKey(b => b.Id);
            book.Property(b => b.Id).HasMaxLength(32);
            book.Property(b => b.Isbn).IsRequired().HasMaxLength(20);
            book.Property(b => b.Title).IsRequired().HasMaxLength(Book.MaxTitleLength);
            book.Property(b => b.Author).IsRequired().HasMaxLength(Book.MaxAuthorLength);
            book.Property(b => b.Year).IsRequired();
            book.Property(b => b.Copies).IsRequired();
            book.HasIndex(b => b.Isbn).IsUnique();
            book.HasIndex(b => b.Author);

            book.HasMany(b => b.CopyItems)
                .WithOne(c => c.Book)
                .HasForeignKey(c => c.BookId)
                .IsRequired()
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<CopyRow>(copy =>
        {
            copy.ToTable("Copies");
            copy.HasKey(c => c.Id);
            copy.Property(c => c.BookId).HasMaxLength(32);
            copy.Property(c => c.InventoryNumber).IsRequired().HasMaxLength(40);
            copy.Property(c => c.Condition).IsRequired().HasConversion<string>().HasMaxLength(16);
            copy.Property(c => c.IsIssued).IsRequired();
            copy.HasIndex(c => c.InventoryNumber).IsUnique();
        });
    }
}
