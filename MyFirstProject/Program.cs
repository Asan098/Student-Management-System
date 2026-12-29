using Microsoft.AspNetCore.Identity;
using QuestPDF.Infrastructure;
using Microsoft.EntityFrameworkCore;
using MyFirstProject.Data;
using System.Linq;

var builder = WebApplication.CreateBuilder(args);
QuestPDF.Settings.License = LicenseType.Community;

// 1. SQL Server database connection
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection")));

// 2. ASP.NET Core Identity setup
builder.Services
    .AddIdentity<IdentityUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// 3. MVC setup
builder.Services.AddControllersWithViews();

var app = builder.Build();

// 4. Admin account setup
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;

    var userManager =
        services.GetRequiredService<UserManager<IdentityUser>>();

    var roleManager =
        services.GetRequiredService<RoleManager<IdentityRole>>();

    var adminEmail = builder.Configuration["AdminAccount:Email"];
    var adminPassword = builder.Configuration["AdminAccount:Password"];

    if (string.IsNullOrWhiteSpace(adminEmail) ||
        string.IsNullOrWhiteSpace(adminPassword))
    {
        throw new InvalidOperationException(
            "AdminAccount Email and Password must be configured in User Secrets.");
    }

    // Admin role create karo
    if (!await roleManager.RoleExistsAsync("Admin"))
    {
        var roleResult =
            await roleManager.CreateAsync(new IdentityRole("Admin"));

        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Admin role creation failed: " +
                string.Join("; ",
                    roleResult.Errors.Select(e => e.Description)));
        }
    }

    // Email se Admin account check karo
    var adminUser = await userManager.FindByEmailAsync(adminEmail);

    if (adminUser == null)
    {
        // Account nahi hai to naya account create karo
        adminUser = new IdentityUser
        {
            UserName = adminEmail,
            Email = adminEmail,
            EmailConfirmed = true
        };

        var userResult =
            await userManager.CreateAsync(adminUser, adminPassword);

        if (!userResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Admin account creation failed: " +
                string.Join("; ",
                    userResult.Errors.Select(e => e.Description)));
        }
    }
    else if (builder.Configuration.GetValue<bool>(
                 "AdminAccount:ResetPassword"))
    {
        // Existing Admin ka password reset karo
        var token =
            await userManager.GeneratePasswordResetTokenAsync(adminUser);

        var resetResult =
            await userManager.ResetPasswordAsync(
                adminUser, token, adminPassword);

        if (!resetResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Admin password reset failed: " +
                string.Join("; ",
                    resetResult.Errors.Select(e => e.Description)));
        }
    }

    // Temporary lock hatao aur failed login count reset karo
    if (builder.Configuration.GetValue<bool>(
            "AdminAccount:UnlockAccount"))
    {
        await userManager.SetLockoutEndDateAsync(adminUser, null);

        await userManager.ResetAccessFailedCountAsync(adminUser);
    }

    // Admin user ko Admin role assign karo
    if (!await userManager.IsInRoleAsync(adminUser, "Admin"))
    {
        var roleResult =
            await userManager.AddToRoleAsync(adminUser, "Admin");

        if (!roleResult.Succeeded)
        {
            throw new InvalidOperationException(
                "Assigning the Admin role failed: " +
                string.Join("; ",
                    roleResult.Errors.Select(e => e.Description)));
        }
    }
}

// 5. HTTP request pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}")
    .WithStaticAssets();

app.Run();