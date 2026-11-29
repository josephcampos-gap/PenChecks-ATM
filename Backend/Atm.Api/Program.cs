using Atm.Api.Data;
using Atm.Api.Errors;
using Atm.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    // Malformed JSON gets a generic 400 message instead of parser text that names internal types.
    .AddJsonOptions(options => options.AllowInputFormatterExceptionMessages = false);
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<BankingExceptionHandler>();
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlite(builder.Configuration.GetConnectionString("Atm")));
builder.Services.AddScoped<BankingService>();

var app = builder.Build();

// Create or upgrade the SQLite file on startup so `dotnet run` is the only setup step.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

app.UseExceptionHandler();
// Errors that are not exceptions (unknown route, wrong method) also come back as ProblemDetails.
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "ATM API v1"));
}

app.UseHttpsRedirection();
app.MapControllers();

app.Run();
