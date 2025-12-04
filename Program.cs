using ProductsApiEf.Helpers;
using Microsoft.EntityFrameworkCore;
using ProductsApiEf.Data;
using ProductsApiEf.Models;

var builder = WebApplication.CreateBuilder(args);

// Configure EF Core SQLite
builder.Services.AddDbContext<ProductsDbContext>(options =>
    options.UseSqlite("Data Source=products.db"));

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// Enable Swagger
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Auto-create DB
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProductsDbContext>();
    db.Database.EnsureCreated();
}

// ==================== ENDPOINTS ====================

// GET ALL
app.MapGet("/api/products", async (ProductsDbContext db) =>
    await db.Products.ToListAsync());

// GET BY ID
app.MapGet("/api/products/{id:int}", async (int id, ProductsDbContext db) =>
{
    var product = await db.Products.FindAsync(id);
    return product is null ? Results.NotFound() : Results.Ok(product);
});

// CREATE
app.MapPost("/api/products", async (Product product, ProductsDbContext db) =>
{
    var validationResult = ValidationHelpers.ValidateProduct(product);
    if (validationResult is not null)
        return validationResult;

    db.Products.Add(product);
    await db.SaveChangesAsync();
    return Results.Created($"/api/products/{product.Id}", product);
});

// UPDATE
app.MapPut("/api/products/{id:int}", async (int id, Product updated, ProductsDbContext db) =>
{
    var validationResult = ValidationHelpers.ValidateProduct(updated);
    if (validationResult is not null)
        return validationResult;

    var existing = await db.Products.FindAsync(id);
    if (existing is null)
        return Results.NotFound();

    existing.Name = updated.Name;
    existing.Price = updated.Price;
    existing.Description = updated.Description;

    await db.SaveChangesAsync();
    return Results.NoContent();
});


// DELETE
app.MapDelete("/api/products/{id:int}", async (int id, ProductsDbContext db) =>
{
    var existing = await db.Products.FindAsync(id);
    if (existing is null)
        return Results.NotFound();

    db.Products.Remove(existing);
    await db.SaveChangesAsync();
    return Results.NoContent();
});

app.Run();
