using KungFood.Application;
using KungFood.Infrastructure;
using KungFood.Web;
using KungFood.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddInfrastructure();
builder.AddMessaging([ApplicationAssembly.Value]);

var app = builder.Build();

app.UseWebApp();

app.MapDefaultEndpoints();
app.MapApi();
app.MapWebApp();

app.Run();
