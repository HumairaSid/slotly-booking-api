using Microsoft.EntityFrameworkCore;

namespace Slotly.Api.Persistence;

public static class PersistenceExtensions
{
    public static WebApplicationBuilder AddPersistence(this WebApplicationBuilder builder)
    {
        // The connection string is read when the context is first resolved, not here,
        // so WebApplicationFactory (and Testcontainers) can override it in tests.
        builder.Services.AddDbContext<SlotlyDbContext>((serviceProvider, options) =>
        {
            string connectionString = serviceProvider
                .GetRequiredService<IConfiguration>()
                .GetConnectionString("Slotly")
                ?? throw new InvalidOperationException(
                    "Connection string 'Slotly' is required to use the database.");

            options.UseNpgsql(connectionString);
        });

        return builder;
    }
}