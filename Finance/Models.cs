using System.Collections.ObjectModel;
using Microsoft.EntityFrameworkCore;

namespace Finance;

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public bool IsExpense { get; set; }
    public ObservableCollection<Section> Sections { get; set; } = new();
}

public class Section
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
}

public class Transaction
{
    public int Id { get; set; }
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public string Comment { get; set; } = string.Empty;
    public bool IsExpense { get; set; }
    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public int? SectionId { get; set; }
    public Section? Section { get; set; }
}

public class AppDb : DbContext
{
    public DbSet<Transaction> Transactions => Set<Transaction>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Section> Sections => Set<Section>();

    protected override void OnConfiguring(DbContextOptionsBuilder o)
        => o.UseSqlite("Data Source=finance.db");

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.Entity<Transaction>().Property(t => t.Amount).HasConversion<double>();
        mb.Entity<Category>()
          .HasMany(c => c.Sections).WithOne(s => s.Category)
          .HasForeignKey(s => s.CategoryId).OnDelete(DeleteBehavior.Cascade);
    }
}