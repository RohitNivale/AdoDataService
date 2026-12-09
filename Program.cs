using AdoDataService.Data;
using AdoDataService.Services;

var builder = WebApplication.CreateBuilder(args);

// ---- Configuration -------------------------------------------------------
builder.Services.Configure<CacheSettings>(builder.Configuration.GetSection("CacheSettings"));

// ---- Services ------------------------------------------------------------
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddMemoryCache();

builder.Services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
builder.Services.AddSingleton<IDataCache, DataCache>();
builder.Services.AddScoped<IProductRepository, ProductRepository>();   // connected model
builder.Services.AddScoped<ICatalogReader, CatalogReader>();            // disconnected model
builder.Services.AddScoped<IOrderRepository, OrderRepository>();       // transactions

var app = builder.Build();

// Create database + tables + seed data on startup (idempotent).
await DbInitializer.InitializeAsync(
    builder.Configuration.GetConnectionString("DefaultConnection")!,
    app.Logger);

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
app.MapGet("/", () => Results.Redirect("/swagger"));
app.MapControllers();
app.Run();
