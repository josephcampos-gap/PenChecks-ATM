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

// Only the SPA's origin may call the API from a browser.
const string FrontendCorsPolicy = "Frontend";
builder.Services.AddCors(options => options.AddPolicy(FrontendCorsPolicy, policy => policy
    .WithOrigins(builder.Configuration["Cors:FrontendOrigin"]!)
    .WithMethods("GET", "POST")
    .WithHeaders("Content-Type")));

var app = builder.Build();

// Create or upgrade the SQLite file on startup so `dotnet run` is the only setup step.
using (var scope = app.Services.CreateScope())
{
    scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.Migrate();
}

// Security headers on every response. Added in OnStarting because the exception handler
// clears headers when it rewrites an error response; this runs just before the response is sent.
app.Use(async (context, next) =>
{
    context.Response.OnStarting(() =>
    {
        var headers = context.Response.Headers;
        headers.XContentTypeOptions = "nosniff";
        headers.XFrameOptions = "DENY";
        headers["Referrer-Policy"] = "no-referrer";
        // The API serves JSON only, so nothing may load. Swagger UI (Development only) is an HTML page and is exempt.
        if (!context.Request.Path.StartsWithSegments("/swagger"))
            headers.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
        return Task.CompletedTask;
    });
    await next();
});

if (!app.Environment.IsDevelopment())
{
    // Tells browsers to use HTTPS only for this host. Skipped locally so it does not stick to localhost.
    app.UseHsts();
}

app.UseExceptionHandler();
// Errors that are not exceptions (unknown route, wrong method) also come back as ProblemDetails.
app.UseStatusCodePages();

// Before Swagger UI so that every route, including the Development docs, is HTTPS-only.
app.UseHttpsRedirection();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.UseSwaggerUI(options => options.SwaggerEndpoint("/openapi/v1.json", "ATM API v1"));
}

app.UseCors(FrontendCorsPolicy);
app.MapControllers();

app.Run();
