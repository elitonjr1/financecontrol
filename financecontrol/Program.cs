using FinanceControl.Data;
using FinanceControl.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;

// Gera as chaves das notificações: dotnet financecontrol.dll generate-vapid-keys
if (args.Contains("generate-vapid-keys"))
{
    var keys = FinanceControl.Domain.Push.WebPushCrypto.GenerateVapidKeys();
    Console.WriteLine($"Push__VapidPublicKey={keys.PublicKey}");
    Console.WriteLine($"Push__VapidPrivateKey={keys.PrivateKey}");
    return;
}

var builder = WebApplication.CreateBuilder(args);

// Get environment
var isDevelopment = builder.Environment.IsDevelopment();

// Services
builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddControllers();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<FinancasDbContext>(options =>
    options.UseNpgsql( isDevelopment ? "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=jupiter" : builder.Configuration.GetConnectionString("DefaultConnection")));

// Importação, categorias, metas e avisos
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<BudgetService>();
builder.Services.AddScoped<BudgetAlertService>();
builder.Services.AddScoped<ImportService>();
builder.Services.AddHttpClient<PushService>(c => c.Timeout = TimeSpan.FromSeconds(15));

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        policy.WithOrigins(
            "http://localhost:5173",
            "https://myfinancecontrol.vercel.app"
        )
        .AllowAnyHeader()
        .AllowAnyMethod();
    });
});

var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrEmpty(jwtKey))
    throw new Exception("JWT Key not configured.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

var app = builder.Build();

// Aplica migrações
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FinancasDbContext>();
    db.Database.Migrate();
}

// Swagger sempre ativo
app.MapOpenApi();
app.UseSwagger();
app.UseSwaggerUI();

app.UseCors("AllowFrontend");
// app.UseHttpsRedirection();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

// Porta obrigatória no Render
var port = Environment.GetEnvironmentVariable("PORT") ?? "5000";
app.Urls.Add($"http://*:{port}");

app.Run();
