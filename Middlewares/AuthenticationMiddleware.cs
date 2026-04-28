using System;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;

namespace UserManagementAPI.Middlewares;

public class AuthenticationMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<AuthenticationMiddleware> _logger;
    private readonly IConfiguration _config;
    private readonly IHostEnvironment _env;

    public AuthenticationMiddleware(RequestDelegate next, ILogger<AuthenticationMiddleware> logger, IConfiguration config, IHostEnvironment env)
    {
        _next = next;
        _logger = logger;
        _config = config;
        _env = env;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        // Skip authentication in Development to avoid breaking tests and dev flow
        //if (_env.IsDevelopment())
        //{
        //    await _next(context);
        //    return;
        //}

        var path = context.Request.Path.Value ?? string.Empty;
        // Allow anonymous for swagger and health/test endpoints
        if (path.StartsWith("/swagger", StringComparison.OrdinalIgnoreCase) || path.StartsWith("/__test", StringComparison.OrdinalIgnoreCase))
        {
            await _next(context);
            return;
        }

        var authHeader = context.Request.Headers["Authorization"].ToString();
        _logger.LogInformation("Authorization header: '{AuthHeader}' (empty={IsEmpty})", 
            string.IsNullOrWhiteSpace(authHeader) ? "<empty>" : authHeader, 
            string.IsNullOrWhiteSpace(authHeader));

        if (string.IsNullOrWhiteSpace(authHeader) || !authHeader.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
        {
            await RespondUnauthorized(context, "Missing or invalid Authorization header.");
            return;
        }

        var token = authHeader.Substring("Bearer ".Length).Trim();
        var key = _config["Jwt:Key"] ?? _config["JwtKey"];
        if (string.IsNullOrEmpty(key))
        {
            _logger.LogWarning("JWT key not configured. Rejecting request.");
            await RespondUnauthorized(context, "Authentication is not configured on the server.");
            return;
        }

        var tokenHandler = new JwtSecurityTokenHandler();
        var validationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
            ValidateIssuer = false,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        try
        {
            var principal = tokenHandler.ValidateToken(token, validationParameters, out var validatedToken);
            context.User = principal;
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "JWT validation failed");
            await RespondUnauthorized(context, "Invalid token.");
        }
    }

    private static async Task RespondUnauthorized(HttpContext context, string detail)
    {
        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
        context.Response.ContentType = "application/problem+json";
        var problem = new Microsoft.AspNetCore.Mvc.ProblemDetails
        {
            Title = "Unauthorized",
            Status = StatusCodes.Status401Unauthorized,
            Detail = detail,
            Instance = context.Request.Path
        };
        await context.Response.WriteAsJsonAsync(problem);
    }
}
