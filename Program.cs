using System.Text;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SharvayaPetPooja.Extensions;
using SharvayaPetPooja.Services.Interfaces;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddHttpClient();
builder.Services.AddHttpContextAccessor();
builder.Services.AddDataProtection()
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "dp-keys")))
    .SetApplicationName("SharvyaKhanaPina");
builder.Services.AddApplicationServices();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Sharvya Khana Pina POS & ERP API",
        Version = "v1",
        Description = "REST API for Orders, KOTs, Purchases, Inventory, Menu, Tables, and Kitchen Display."
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Enter JWT token from POST /api/v1/auth/login"
    });
});

builder.Services.AddCors(options =>
{
    options.AddPolicy("ApiCors", policy =>
        policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
});

var jwtKey = builder.Configuration["Jwt:Key"] ?? "SharvayaPetPooja_SuperSecret_JWT_Key_2026_ChangeInProd!";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "SharvyaKhanaPina";
var jwtAudience = builder.Configuration["Jwt:Audience"] ?? "SharvyaKhanaPinaClients";

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Account/Login";
        options.LogoutPath = "/Account/Logout";
        options.AccessDeniedPath = "/Account/Login";
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Events.OnRedirectToLogin = ctx =>
        {
            if (ctx.Request.Path.StartsWithSegments("/api"))
            {
                ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                return Task.CompletedTask;
            }
            ctx.Response.Redirect(ctx.RedirectUri);
            return Task.CompletedTask;
        };
    })
    .AddJwtBearer(JwtBearerDefaults.AuthenticationScheme, options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = jwtIssuer,
            ValidAudience = jwtAudience,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey))
        };
    });

builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var inventoryService = scope.ServiceProvider.GetRequiredService<IInventoryService>();
    await inventoryService.EnsureSchemaAsync();
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

if (!app.Environment.IsDevelopment())
{
    // Never redirect guest QR menu routes or their static assets to HTTPS,
    // because LAN phones scan plain HTTP (port 5250) and dev HTTPS (port 7042) is loopback-only.
    app.UseWhen(
        ctx => !ctx.Request.Path.StartsWithSegments("/qr")
               && !ctx.Request.Path.StartsWithSegments("/images")
               && !ctx.Request.Path.StartsWithSegments("/lib")
               && !ctx.Request.Path.StartsWithSegments("/css")
               && !ctx.Request.Path.StartsWithSegments("/js"),
        branch => branch.UseHttpsRedirection());
}
app.UseRouting();
app.UseCors("ApiCors");
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Sharvya Khana Pina API v1");
    c.RoutePrefix = "swagger";
});
app.UseAuthentication();
app.UseSession();
app.UseAuthorization();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx =>
    {
        // Cache static CSS/JS/fonts/images in browser memory so module switching never re-validates or flickers
        ctx.Context.Response.Headers["Cache-Control"] = "public, max-age=604800";
    }
});
app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();
