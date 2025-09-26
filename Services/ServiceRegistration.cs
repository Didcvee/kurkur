using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace kurkur.Services;

public static class ServiceRegistration
{
    public static void AddDatabase(this IServiceCollection services, string connectionString)
    {
        var builder = new NpgsqlDataSourceBuilder(connectionString);
        builder.UseNetTopologySuite(); 
        var dataSource = builder.Build();

        services.AddSingleton(dataSource);
    }
}