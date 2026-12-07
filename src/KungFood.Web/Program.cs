using KungFood.Infrastructure;
using KungFood.Web;
using KungFood.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddInfrastructure();

var app = builder.Build();

app.UseWebApp();

app.MapDefaultEndpoints();
app.MapApi();
app.MapWebApp();

app.Run();
