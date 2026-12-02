using Microsoft.OpenApi;

namespace FinanceTracker.Api.Setup;

internal static class SwaggerSetup
{
    private const string SchemeName = "Bearer";

    public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Personal Finance Tracker API",
                Version = "v1",
                Description = "Accounts, categories, transactions, budgets and reports. " +
                              "Register or log in, then click Authorize and paste the access token.",
            });

            options.AddSecurityDefinition(SchemeName, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "JWT access token from /api/auth/login or /api/auth/register.",
            });

            options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(SchemeName, document)] = [],
            });

            string xml = Path.Combine(AppContext.BaseDirectory, "FinanceTracker.Api.xml");
            if (File.Exists(xml))
            {
                options.IncludeXmlComments(xml);
            }
        });

        return services;
    }
}
