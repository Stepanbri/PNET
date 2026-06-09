using Axiom.Domain.Interfaces;
using Axiom.Infrastructure.Data;
using Axiom.Infrastructure.Repositories;
using Axiom.GameEngine.Core;
using Axiom.GameEngine.Validation;
using Axiom.Server.Hubs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Logging.ClearProviders();
builder.Logging.AddConsole();
builder.Logging.AddDebug();

builder.Services.AddControllers();
builder.Services.AddSignalR();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

// Configure SQLite DbContext
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("DefaultConnection") ?? "Data Source=axiom.db"));

// Register Data Access
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();

// Register Game Engine
builder.Services.AddSingleton<IGameManager, GameManager>();
builder.Services.AddSingleton<IGameStateMachine, GameStateMachine>();
builder.Services.AddSingleton<IChoiceValidator, ChoiceValidator>();
builder.Services.AddSingleton<INumericDistanceCalculator, NumericDistanceCalculator>();
builder.Services.AddSingleton<IQuestionService, MockQuestionService>();
builder.Services.AddSingleton<IGameNotifier, SignalRGameNotifier>();

var app = builder.Build();

// Vytvoř/aktualizuj databázové schéma při startu (SQLite).
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    db.Database.Migrate();
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseBlazorFrameworkFiles();
app.UseStaticFiles(); // For serving uploaded photos
app.UseRouting();
app.UseAuthorization();

app.MapControllers();
app.MapHub<GameHub>("/gamehub");
app.MapFallbackToFile("index.html");

app.Run();
