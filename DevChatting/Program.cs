using DevChatting.Data;
using DevChatting.Hubs;
using Microsoft.AspNetCore.Session;
using Microsoft.EntityFrameworkCore;

// Helper function to convert PostgreSQL connection string
static string ConvertPostgreSqlConnectionString(string databaseUrl)
{
    var uri = new Uri(databaseUrl);
    var host = uri.Host;
    var port = uri.Port;
    var database = uri.LocalPath.TrimStart('/');
    var userInfo = uri.UserInfo.Split(':');
    var username = userInfo[0];
    var password = userInfo.Length > 1 ? userInfo[1] : "";
    
    return $"Host={host};Port={port};Database={database};Username={username};Password={password};SSL Mode=Require;Trust Server Certificate=true";
}

var builder = WebApplication.CreateBuilder(args);

// Configure URLs for Railway deployment
var port = Environment.GetEnvironmentVariable("PORT") ?? "8080";
builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

// Add DB Context
var connectionString = Environment.GetEnvironmentVariable("DATABASE_URL") ?? 
    (builder.Environment.IsProduction() 
        ? builder.Configuration.GetConnectionString("ProductionConnection")
        : builder.Configuration.GetConnectionString("DefaultConnection"));

// Convert PostgreSQL connection string if needed
if (connectionString?.StartsWith("postgres://") == true)
{
    connectionString = ConvertPostgreSqlConnectionString(connectionString);
    builder.Services.AddDbContext<ChatDbContext>(options =>
        options.UseNpgsql(connectionString));
}
else
{
    builder.Services.AddDbContext<ChatDbContext>(options =>
        options.UseSqlite(connectionString));
}

// Add services
builder.Services.AddControllersWithViews();
builder.Services.AddSignalR();

// prevent camelCase
builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.PropertyNamingPolicy = null; 
});



// Add Session
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(1);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

// Initialize database
using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
    try
    {
        context.Database.EnsureCreated();
        Console.WriteLine("Database initialized successfully.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Database initialization error: {ex.Message}");
    }
}

// Middleware
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}
app.UseStaticFiles();

app.UseRouting();

app.UseSession();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Auth}/{action=Login}/{id?}");

app.MapHub<ChatHub>("/chatHub");

app.Run();
