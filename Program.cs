using ProductCatalogApi.Data;
using ProductCatalogApi.Options;
using ProductCatalogApi.Services;

var builder = WebApplication.CreateBuilder(args);

// Configuration
builder.Services.Configure<CacheSettings>(builder.Configuration.GetSection(CacheSettings.SectionName));

// Framework services
builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Our own services. The repositories hold no state (a new SqlConnection is opened
// per call), so singletons are safe. ProductService must be a singleton because it
// owns the cache-invalidation token.
builder.Services.AddSingleton<IProductRepository, ProductRepository>();
builder.Services.AddSingleton<IOrderRepository, OrderRepository>();
builder.Services.AddSingleton<ProductService>();

var app = builder.Build();

// Make sure the database and tables exist before the first request arrives.
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Connection string 'DefaultConnection' is missing.");
DbInitializer.Initialize(connectionString, app.Logger);

// Return a clean JSON error instead of a stack trace for unexpected failures.
app.UseExceptionHandler(errorApp => errorApp.Run(async context =>
{
    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
    await context.Response.WriteAsJsonAsync(new { error = "Something went wrong while processing the request." });
}));

app.UseSwagger();
app.UseSwaggerUI();

app.MapGet("/", () => Results.Redirect("/swagger"));
app.MapControllers();

app.Run();
