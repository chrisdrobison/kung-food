using KungFood.DataSources.Postgres;
using KungFood.Interactors;
using KungFood.Web;
using KungFood.ServiceDefaults;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddKungFoodPostgres();
builder.AddKungFoodInteractors(options => options.UseKungFoodPostgres(builder.Configuration));

var app = builder.Build();

app.UseWebApp();

app.MapDefaultEndpoints();
app.MapApi();
app.MapWebApp();

app.Run();
