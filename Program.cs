using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using ProductsApiEf.Data;
using ProductsApiEf.Helpers;
using ProductsApiEf.Models;

var builder = WebApplication.CreateBuilder(args);

// ===== JWT KEY (DEV ONLY) =====
var jwtKey = "THIS_IS_A_DEVELOPMENT_SECRET_KEY_CHANGE_LATER_123!";
var keyBytes = Encoding.UTF8.GetBytes(jwtKey);

// ===== EF Core + SQLite =====
builder.Services.AddDbContext<ProductsDbContext>(options =>
    options.UseSqlite("Data Source=products.db"));

// ===== AUTH / JWT =====
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(keyBytes),
            ClockSkew = TimeSpan.Zero
        };
    });

builder.Services.AddAuthorization();

// ===== Swagger / OpenAPI =====
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "ProductsApiEf", Version = "v1" });

    var securityScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Enter 'Bearer {token}'",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference
        {
            Type = ReferenceType.SecurityScheme,
            Id = "Bearer"
        }
    };

    c.AddSecurityDefinition("Bearer", securityScheme);

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            securityScheme,
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// ===== Ensure DB exists =====
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProductsDbContext>();
    db.Database.EnsureCreated();
}

// ===== Middleware =====
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

// ========== AUTH ENDPOINTS ==========

// Register
app.MapPost("/auth/register", async (UserCredentials request, ProductsDbContext db) =>
{
    if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrWhiteSpace(request.Password))
        return Results.BadRequest("Username and password are required.");

    var existing = await db.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
    if (existing is not null)
        return Results.BadRequest("Username is already taken.");

    var user = new User
    {
        Username = request.Username,
        PasswordHash = HashPassword(request.Password)
    };

    db.Users.Add(user);
    await db.SaveChangesAsync();

    return Results.Created($"/users/{user.Id}", new { user.Id, user.Username });
})
.WithName("Register")
.WithOpenApi();

// Login
app.MapPost("/auth/login", async (UserCredentials request, ProductsDbContext db) =>
{
    var user = await db.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
    if (user is null)
        return Results.Unauthorized();

    var incomingHash = HashPassword(request.Password);
    if (!SlowEquals(user.PasswordHash, incomingHash))
        return Results.Unauthorized();

    var token = GenerateJwtToken(user, keyBytes);

    return Results.Ok(new { token });
})
.WithName("Login")
.WithOpenApi();

// ========== PRODUCT ENDPOINTS ==========

// Public: list products
app.MapGet("/api/products", async (ProductsDbContext db) =>
    await db.Products.ToListAsync())
   .WithName("GetAllProducts")
   .WithOpenApi();

// Public: get by id
app.MapGet("/api/products/{id:int}", async (int id, ProductsDbContext db) =>
{
    var product = await db.Products.FindAsync(id);
    return product is null ? Results.NotFound() : Results.Ok(product);
})
.WithName("GetProductById")
.WithOpenApi();

// Protected: create
app.MapPost("/api/products", async (Product product, ProductsDbContext db) =>
{
    var validationResult = ValidationHelpers.ValidateProduct(product);
    if (validationResult is not null)
        return validationResult;

    db.Products.Add(product);
    await db.SaveChangesAsync();
    return Results.Created($"/api/products/{product.Id}", product);
})
.RequireAuthorization()
.WithName("CreateProduct")
.WithOpenApi();

// Protected: update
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
})
.RequireAuthorization()
.WithName("UpdateProduct")
.WithOpenApi();

// Protected: delete
app.MapDelete("/api/products/{id:int}", async (int id, ProductsDbContext db) =>
{
    var existing = await db.Products.FindAsync(id);
    if (existing is null)
        return Results.NotFound();

    db.Products.Remove(existing);
    await db.SaveChangesAsync();
    return Results.NoContent();
})
.RequireAuthorization()
.WithName("DeleteProduct")
.WithOpenApi();

app.Run();

// ========== HELPER METHODS ==========

static string HashPassword(string password)
{
    using var sha = SHA256.Create();
    var bytes = Encoding.UTF8.GetBytes(password);
    var hash = sha.ComputeHash(bytes);
    return Convert.ToBase64String(hash);
}

static bool SlowEquals(string a, string b)
{
    var aBytes = Encoding.UTF8.GetBytes(a);
    var bBytes = Encoding.UTF8.GetBytes(b);

    uint diff = (uint)aBytes.Length ^ (uint)bBytes.Length;
    for (int i = 0; i < aBytes.Length && i < bBytes.Length; i++)
    {
        diff |= (uint)(aBytes[i] ^ bBytes[i]); // ✅ compare a vs b
    }
    return diff == 0;
}

static string GenerateJwtToken(User user, byte[] keyBytes)
{
    var tokenHandler = new JwtSecurityTokenHandler();
    var key = new SymmetricSecurityKey(keyBytes);

    var claims = new[]
    {
        new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
        new Claim(ClaimTypes.Name, user.Username)
    };

    var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

    var tokenDescriptor = new SecurityTokenDescriptor
    {
        Subject = new ClaimsIdentity(claims),
        Expires = DateTime.UtcNow.AddHours(2),
        SigningCredentials = credentials
    };

    var token = tokenHandler.CreateToken(tokenDescriptor);
    return tokenHandler.WriteToken(token);
}
