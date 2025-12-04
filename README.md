# Products API (ASP.NET Core + EF Core + SQLite)

A simple, clean, professional REST API built with:

- ASP.NET Core 8
- Entity Framework Core
- SQLite
- Swagger / OpenAPI

## Features
- Full CRUD for Products
- Database-powered (SQLite)
- Input validation
- Clean project structure
- Auto-creates database on first run

## Endpoints
GET /api/products  
GET /api/products/{id}  
POST /api/products  
PUT /api/products/{id}  
DELETE /api/products/{id}

## How to Run
```bash
dotnet restore
dotnet run
