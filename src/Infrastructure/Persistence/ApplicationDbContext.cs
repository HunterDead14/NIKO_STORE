using System.Reflection;
using Domain.Categories;
using Domain.Orders;
using Domain.Products;
using Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products { get; init; } = null!;
    public DbSet<Category> Categories { get; init; } = null!;
    public DbSet<ProductCategory> ProductCategories { get; init; } = null!;
    public DbSet<ProductImage> ProductImages { get; init; } = null!;
    public DbSet<ProductReview> ProductReviews { get; init; } = null!;
    public DbSet<User> Users { get; init; } = null!;
    public DbSet<Order> Orders { get; init; } = null!;
    public DbSet<OrderItem> OrderItems { get; init; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(Assembly.GetExecutingAssembly());
    }
}
