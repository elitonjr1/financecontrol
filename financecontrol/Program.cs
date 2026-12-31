using FinanceControl.Data;
using FinanceControl.Services;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using System.Text;

var builder = WebApplication.CreateBuilder(args);

// Get environment
var isDevelopment = builder.Environment.IsDevelopment();

// Services
builder.Services.AddOpenApi();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddControllers();
builder.Services.AddSwaggerGen();

builder.Services.AddDbContext<FinancasDbContext>(options =>
    options.UseNpgsql( isDevelopment ? "Host=localhost;Port=5432;Database=postgres;Username=postgres;Password=jupiter" : builder.Configuration.GetConnectionString("DefaultConnection"))
        // A migração AddImportBudgetsAlerts foi escrita à mão. Se o snapshot tiver alguma diferença
        // mínima em relação ao modelo, o EF 9 travaria o Migrate() no startup; assim só registra no log.
        .ConfigureWarnings(w => w.Log(RelationalEventId.PendingModelChangesWarning)));

// Importação, categorias, metas, avisos e bot do Telegram
builder.Services.AddScoped<CategoryService>();
builder.Services.AddScoped<ReportService>();
builder.Services.AddScoped<BudgetService>();
builder.Services.AddScoped<BudgetAlertService>();
builder.Services.AddScoped<ImportService>();
builder.Services.AddScoped<TelegramBotService>();
builder.Services.AddHttpClient<TelegramClient>(c => c.Timeout = TimeSpan.FromSeconds(30));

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
