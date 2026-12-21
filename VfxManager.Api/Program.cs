using Microsoft.EntityFrameworkCore;
using Serilog;
using VfxManager.Api.Data;
using VfxManager.Api.Middleware;
using VfxManager.Core.Interfaces;
using VfxManager.Core.Patterns;
using VfxManager.Core.Services;

Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .WriteTo.Console()
    .WriteTo.File(Path.Combine(AppContext.BaseDirectory, "logs", "api-.log"), rollingInterval: RollingInterval.Day)
    .CreateLogger();

try
{
    var builder = WebApplication.CreateBuilder(args);
    builder.Host.UseSerilog();

    string dbPath = Path.Combine(AppContext.BaseDirectory, "vfx_presets.db");
    string connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                              ?? $"Data Source={dbPath}";

    builder.Services.AddDbContext<VfxDbContext>(options => options.UseSqlite(connectionString));
    builder.Services.AddScoped<IPresetRepository, SqlitePresetRepository>();
    builder.Services.AddSingleton<IPresetValidator, VfxPresetValidator>();
    builder.Services.AddSingleton<IPerformanceEvaluator, VfxPerformanceEvaluator>();
    builder.Services.AddSingleton<ICatalogHistory, CatalogHistory>();
    builder.Services.AddScoped<IVfxCatalogFacade, VfxCatalogFacade>();

    builder.Services.AddControllers();
    builder.Services.AddEndpointsApiExplorer();
    builder.Services.AddSwaggerGen();

    var app = builder.Build();

    using (var scope = app.Services.CreateScope())
    {
        var db = scope.ServiceProvider.GetRequiredService<VfxDbContext>();
        DatabaseSeeder.EnsureSeeded(db);
    }

    app.UseMiddleware<GlobalExceptionMiddleware>();
    app.UseSwagger();
    app.UseSwaggerUI();
    app.MapControllers();

    Log.Information("VfxManager.Api запущен на http://localhost:5178");
    app.Run("http://localhost:5178");
}
catch (Exception ex)
{
    Log.Fatal(ex, "Критическая ошибка запуска VfxManager.Api");
    throw;
}
finally
{
    Log.CloseAndFlush();
}
