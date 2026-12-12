
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MVC_APU_FlowerShop2023.Areas.Identity.Data;
using MVC_APU_FlowerShop2023.Data;

var builder = WebApplication.CreateBuilder(args);

var connectionString = builder.Configuration.GetConnectionString("MVC_APU_FlowerShop2023ContextConnection") ?? throw new InvalidOperationException("Connection string not found.");

builder.Services.AddDbContext<MVC_APU_FlowerShop2023Context>(options => options.UseSqlServer(connectionString));

builder.Services.AddDefaultIdentity<MVC_APU_FlowerShop2023User>(options => options.SignIn.RequireConfirmedAccount = true)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<MVC_APU_FlowerShop2023Context>();

// Add services to the container.
builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

var app = builder.Build();

// Create Admin role and assign administrator
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();

    var roleManager = scope.ServiceProvider
        .GetRequiredService<RoleManager<IdentityRole>>();

    var userManager = scope.ServiceProvider
        .GetRequiredService<UserManager<MVC_APU_FlowerShop2023User>>();

    string adminRole = "Admin";
    string? adminEmail = builder.Configuration["Admin:Email"];

    if (!string.IsNullOrWhiteSpace(adminEmail))
    {
        var adminUser = await userManager.FindByEmailAsync(adminEmail);

        if (adminUser != null)
        {
            if (!await roleManager.RoleExistsAsync(adminRole))
            {
                var result = await roleManager.CreateAsync(
                    new IdentityRole(adminRole));

                if (!result.Succeeded)
                {
                    throw new InvalidOperationException("Unable to create Admin role.");
                }
            }

            if (!await userManager.IsInRoleAsync(adminUser, adminRole))
            {
                var result = await userManager.AddToRoleAsync(adminUser, adminRole);

                if (!result.Succeeded)
                {
                    throw new InvalidOperationException("Unable to assign Admin role.");
                }
            }
        }
        else
        {
            throw new InvalidOperationException("Admin email is not registered.");
        }
    }
}

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();

app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapRazorPages();

app.Run();
