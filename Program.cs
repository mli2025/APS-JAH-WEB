using WAES.PCYH.Web.Infrastructure;
using WAES.PCYH.Web.Models;
using WAES.PCYH.Web.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<MesAppOptions>(builder.Configuration.GetSection(MesAppOptions.SectionName));
builder.Services.AddHttpContextAccessor();
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
});

builder.Services.AddControllersWithViews()
    .AddJsonOptions(o =>
    {
        o.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase;
    });

builder.Services.AddScoped<SqlConnectionFactory>();
builder.Services.AddScoped<IScheduleSessionStore, ScheduleSessionStore>();
builder.Services.AddScoped<SchedulePipelineService>();
builder.Services.AddScoped<ProcessSetupService>();
builder.Services.AddScoped<ResourceMaintenanceService>();
builder.Services.AddScoped<KanbanReportService>();
builder.Services.AddScoped<TaskChangeService>();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Home/Error");
}

app.UseStaticFiles();
app.UseRouting();
app.UseSession();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
