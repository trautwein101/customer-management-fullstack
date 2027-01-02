using CustomerManagement.Api.Data;
using CustomerManagement.Api.Repositories;
using CustomerManagement.Api.Repositories.Interfaces;
using CustomerManagement.Api.Services;
using CustomerManagement.Api.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using CustomerManagement.Api.Middleware;
using CustomerManagement.Api.Extensions;
using CustomerManagement.Api.Options;

var builder = WebApplication.CreateBuilder(args);

//Register controllers
builder.Services.AddControllers();

//Regiser EF Core with PostgreSQL
builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"));

});

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ITenantService, TenantService>();

builder.Services.AddScoped<ICustomerRepository, CustomerRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();

builder.Services.AddScoped<ICustomerService, CustomerService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<ITokenService, TokenService>();

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

//Register OpenAPI with JWT
builder.Services.AddOpenApiWithJwt();

//Authentication & Authorization
builder.Services.AddOptions<JwtOptions>()
    .Bind(builder.Configuration.GetSection(JwtOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(
        options => System.Text.Encoding.UTF8.GetByteCount(options.Key) >= 32,
        "JWT signing key must be at least 32 bytes.")
    .ValidateOnStart();

builder.Services.AddJwtAuthentication(builder.Configuration);

//CORS
builder.Services.AddFrontendCors(builder.Configuration);

//AI Customer Assistant (IChatClient pipeline; provider chosen in configuration)
builder.Services.AddAiAssistant(builder.Configuration, builder.Environment);

var app = builder.Build();

//Seed development database
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

    await DatabaseSeeder.SeedAsync(
        context,
        app.Configuration);
}


//Cath unhandled exceptions from later middleware/endpoints
app.UseExceptionHandler();

//Configure the HTTP request pipeline
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();

    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint(
            "/openapi/v1.json",
            "Customer Management API v1");
    });
}


app.UseHttpsRedirection();

app.UseRouting();

app.UseCors(CorsExtensions.FrontendCorsPolicy);

app.UseAuthentication();
app.UseAuthorization();

//Rate limiting for the AI Customer Assistant (after auth, so limits are per signed-in user)
app.UseRateLimiter();

app.MapControllers();

app.Run();
