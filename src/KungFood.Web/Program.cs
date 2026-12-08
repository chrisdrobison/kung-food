using KungFood.DataSources.PageFetcher;
using KungFood.DataSources.Postgres;
using KungFood.DataSources.RecipePages;
using KungFood.DataSources.S3;
using KungFood.Interactors;
using KungFood.ServiceDefaults;
using KungFood.Web;
using KungFood.Web.Auth;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddKungFoodPostgres();
builder.AddKungFoodS3();
builder.AddKungFoodPageFetcher();
builder.AddKungFoodRecipePages();
builder.AddKungFoodInteractors(options => options.UseKungFoodPostgres(builder.Configuration));
builder.AddApi();
builder.AddAuth();

var app = builder.Build();

app.UseApi();
app.UseWebApp();
app.UseAuth();

app.MapDefaultEndpoints();
app.MapApi();
app.MapWebApp();

app.Run();
