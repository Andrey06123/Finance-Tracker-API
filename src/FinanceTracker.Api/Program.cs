using System.Diagnostics;
using System.Text.Json.Serialization;
using FinanceTracker.Api.Services;
using FinanceTracker.Api.Setup;
using FinanceTracker.Application;
using FinanceTracker.Application.Abstractions;
using FinanceTracker.Infrastructure;
using FinanceTracker.Infrastructure.Persistence;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);

builder.Services
    .AddApplication()
    .AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUser, CurrentUser>();

builder.Services
    .AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.AddProblemDetails(options =>
    options.CustomizeProblemDetails = context =>
    {
        context.ProblemDetails.Instance ??= $"{context.HttpContext.Request.Method} {context.HttpContext.Request.Path}";
        context.ProblemDetails.Extensions["traceId"] = Activity.Current?.Id ?? context.HttpContext.TraceIdentifier;
    });
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

builder.Services.AddJwtAuthentication();
builder.Services.AddAuthRateLimiting(builder.Configuration);
builder.Services.AddSwaggerWithJwt();
builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database");

WebApplication app = builder.Build();

bool migrate = app.Configuration.GetValue<bool>("Database:MigrateOnStartup");
bool seed = app.Environment.IsDevelopment() && app.Configuration.GetValue<bool>("Database:SeedDemoData");
if (migrate || seed)
{
    await DatabaseInitializer.InitializeAsync(app.Services, migrate, seed);
}

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Finance Tracker API v1");
        options.DocumentTitle = "Finance Tracker API";
    });
}

app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapGet("/", () => Results.Redirect("/swagger")).AllowAnonymous().ExcludeFromDescription();

await app.RunAsync();

/// <summary>Entry point; public so integration tests can use WebApplicationFactory&lt;Program&gt;.</summary>
public partial class Program;
