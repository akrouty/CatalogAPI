
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using ProductCatalog.Api.Data;
using ProductCatalog.Api.Models;
using Xunit;

namespace ProductCatalog.Tests;

public class ProductIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ProductIntegrationTests(WebApplicationFactory<Program> factory)
    {
        // Connexion à la vraie base SQL Server
        var connectionString = Environment.GetEnvironmentVariable(
            "ConnectionStrings__CatalogDbConnection");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "La chaine de connexion de test SQL Server est manquante.");
        }

        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<AppDbContext>();
                services.RemoveAll<DbContextOptions<AppDbContext>>();

                services.AddDbContext<AppDbContext>(options =>
                    options.UseSqlServer(connectionString));
            });
        });
    }

    // Test d'intégration : vérifier la persistance réelle
    [Fact]
    public async Task AddProduct_And_VerifyPersistenceInRealDatabase()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Database.EnsureCreated();
        }

        var client = _factory.CreateClient();

        var uniqueName = "Serveur-Rack-" +
            Guid.NewGuid().ToString().Substring(0, 6);

        var product = new Product
        {
            Name = uniqueName,
            Price = 1299.99m
        };

        // Insertion via l'API
        var postResponse =
            await client.PostAsJsonAsync("/api/products", product);

        Assert.Equal(HttpStatusCode.Created, postResponse.StatusCode);

        // Vérification directe dans SQL Server
        using var verifyScope = _factory.Services.CreateScope();

        var database = verifyScope.ServiceProvider
            .GetRequiredService<AppDbContext>();

        var persistedProduct = await database.Products
            .FirstOrDefaultAsync(p => p.Name == uniqueName);

        Assert.NotNull(persistedProduct);
        Assert.Equal(1299.99m, persistedProduct.Price);
    }
}
