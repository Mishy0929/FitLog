using FitLog.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews(options =>
{
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());   // every POST form needs its anti-forgery token
});

builder.Services.AddSingleton<FirebaseService>();

builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/Auth/Login";
        options.AccessDeniedPath = "/Auth/AccessDenied";
        options.ExpireTimeSpan = TimeSpan.FromMinutes(30);   // session ends after 30 minutes of inactivity
        options.SlidingExpiration = true;
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = builder.Environment.IsDevelopment()
            ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;   // HTTPS-only cookie outside development
    });

var app = builder.Build();

var firebase = app.Services.GetRequiredService<FirebaseService>();
await firebase.SeedExercisesAsync();
if (app.Environment.IsDevelopment())
    await firebase.SeedUsersAsync();   // test Admin, Trainer and Member accounts (development only)

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();

// accounts created with a temporary password must change it before using anything else
app.Use(async (context, next) =>
{
    if (context.User.Identity?.IsAuthenticated == true && context.User.FindFirst("MustChange")?.Value == "1")
    {
        var path = context.Request.Path;
        bool allowed = path.StartsWithSegments("/Auth") || path.StartsWithSegments("/css")
                    || path.StartsWithSegments("/js") || path.StartsWithSegments("/lib") || path == "/favicon.ico";
        if (!allowed) { context.Response.Redirect("/Auth/ChangePassword"); return; }
    }
    await next();
});

app.UseAuthorization();

app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.Run();