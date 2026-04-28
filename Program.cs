using Serilog;
using UserManagementAPI.Middlewares;
using UserManagementAPI.Endpoints;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// Configure Serilog file sink
Log.Logger = new LoggerConfiguration()
    .WriteTo.File("logs/log-.txt", rollingInterval: Serilog.RollingInterval.Day)
    .CreateLogger();

builder.Host.UseSerilog();

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
//builder.Services.AddOpenApi();
// Swagger (Swashbuckle) for development
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Inserisci 'Bearer {token}'"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new List<string>()
        }
    });
});

// Configure CORS for development
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowLocal", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

// Add authentication and authorization services
builder.Services.AddAuthentication();
builder.Services.AddAuthorization();

var app = builder.Build();
var logger = app.Logger;

// Enable CORS
app.UseCors("AllowLocal");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    // Enable Swagger UI in development
    app.UseSwagger();
    app.UseSwaggerUI();

    // Test endpoint used by automated tests to trigger an unhandled exception
    app.MapGet("/__test/throw", () => { throw new InvalidOperationException("Test exception from test endpoint"); });
}

// Use dedicated exception handling middleware (must be first)
app.UseMiddleware<ExceptionHandlingMiddleware>();

// Use native authentication pipeline (required for JWT Bearer)
app.UseAuthentication();
app.UseAuthorization();

// Authentication middleware (runs after error handling)
app.UseMiddleware<AuthenticationMiddleware>();

// Request logging middleware (runs after auth so it can log user identity)
app.UseMiddleware<RequestLoggingMiddleware>();

app.UseHttpsRedirection();

// Map user endpoints (moved to separate file)
app.MapUserEndpoints();

app.Run();

// Expose Program for functional tests
public partial class Program { }
