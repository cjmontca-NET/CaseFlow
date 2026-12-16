using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Extensions.Hosting;

/// <summary>The roles of CaseFlow, and the policies with the same names (ADR 0010).</summary>
public static class Roles
{
    public const string Citizen = "citizen";
    public const string CivilServant = "civil-servant";
}

public static class AuthenticationExtensions
{
    /// <summary>
    /// Validates OpenID Connect access tokens from <c>Auth:Authority</c>. Nothing here is specific to a provider:
    /// Keycloak locally, Entra ID in Azure. Roles are read from the flat <c>roles</c> claim.
    /// </summary>
    public static TBuilder AddCaseFlowAuthentication<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = builder.Configuration["Auth:Authority"];
                options.Audience = builder.Configuration["Auth:Audience"] ?? "caseflow-api";
                options.RequireHttpsMetadata = !builder.Environment.IsDevelopment();
                options.MapInboundClaims = false;
                options.TokenValidationParameters.RoleClaimType = "roles";
                options.TokenValidationParameters.NameClaimType = "preferred_username";
            });

        builder.Services.AddAuthorizationBuilder()
            .AddPolicy(Roles.Citizen, policy => policy.RequireRole(Roles.Citizen))
            .AddPolicy(Roles.CivilServant, policy => policy.RequireRole(Roles.CivilServant));

        return builder;
    }

    /// <summary>The stable identifier of the signed-in user.</summary>
    public static string Subject(this ClaimsPrincipal user) =>
        user.FindFirstValue("sub") ?? throw new InvalidOperationException("The token has no 'sub' claim.");

    /// <summary>
    /// Only this service's Dapr sidecar may call an event endpoint: it sends the token in <c>APP_API_TOKEN</c>.
    /// Without a token configured every call is refused, so the endpoint is never left open by mistake.
    /// </summary>
    public static TBuilder RequireDaprApiToken<TBuilder>(this TBuilder endpoint) where TBuilder : IEndpointConventionBuilder =>
        endpoint.AddEndpointFilter(async (context, next) =>
        {
            var expected = context.HttpContext.RequestServices.GetRequiredService<IConfiguration>()["APP_API_TOKEN"];
            var received = context.HttpContext.Request.Headers["dapr-api-token"].ToString();
            return !string.IsNullOrEmpty(expected)
                && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected), Encoding.UTF8.GetBytes(received))
                    ? await next(context)
                    : Results.Unauthorized();
        });
}
