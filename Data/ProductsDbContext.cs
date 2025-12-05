using Microsoft.EntityFrameworkCore;
using ProductsApiEf.Models;

namespace ProductsApiEf.Data;

public class ProductsDbContext : DbContext
{
    public ProductsDbContext(DbContextOptions<ProductsDbContext> options)
        : base(options)
    {
    }

    public DbSet<Product> Products => Set<Product>();
    public DbSet<User> Users => Set<User>();
}
