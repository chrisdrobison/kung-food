using JasperFx;
using KungFood.Contracts;
using KungFood.DataSources.Blobs;
using KungFood.DataSources.Documents;
using KungFood.DataSources.GoogleCloudStorage;
using KungFood.DataSources.GoogleDrive;
using KungFood.DataSources.Imaging;
using KungFood.DataSources.Models;
using KungFood.DataSources.Models.Anthropic;
using KungFood.DataSources.Models.Bedrock;
using KungFood.DataSources.Models.OpenAI;
using KungFood.DataSources.OpenFoodFacts;
using KungFood.DataSources.PageFetcher;
using KungFood.DataSources.Postgres;
using KungFood.DataSources.RecipePages;
using KungFood.DataSources.S3;
using KungFood.DataSources.SignalR;
using KungFood.DataSources.Smtp;
using KungFood.DataSources.YtDlp;
using KungFood.Interactors;
using KungFood.ServiceDefaults;
using KungFood.Web;
using KungFood.Web.Auth;
using KungFood.Web.DataProtection;
using KungFood.Web.Hosting;
using KungFood.Web.Imports;
using KungFood.Web.OAuth;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();
builder.AddKungFoodPostgres();
builder.AddKungFoodBlobs();
switch (BlobStoreOptions.From(builder.Configuration).Provider)
{
    case BlobStoreProvider.S3:
        builder.AddKungFoodS3();
        break;
    case BlobStoreProvider.GoogleCloudStorage:
        builder.AddKungFoodGoogleCloudStorage();
        break;
}
builder.AddKungFoodSignalR();
var canSendEmail = builder.AddKungFoodSmtp();
builder.AddKungFoodPageFetcher();
builder.AddKungFoodYtDlp();
builder.AddKungFoodRecipePages();
builder.AddKungFoodDocuments();
builder.AddKungFoodImaging();
builder.AddKungFoodOpenFoodFacts();
var drive = builder.AddKungFoodGoogleDrive();
builder.Services.AddSingleton(
    new DriveImportAvailability(
        drive is null ? null : new DrivePickerSettings(drive.ClientId, drive.ApiKey, drive.AppId)
    )
);
builder.AddKungFoodModels();

// A household may bring a key for any provider, whichever the server's own is.
builder.AddKungFoodHouseholdAnthropicModels();
builder.AddKungFoodHouseholdBedrockModels();
builder.AddKungFoodHouseholdOpenAIModels();
switch (ModelsOptions.From(builder.Configuration).Provider)
{
    case ModelProvider.Bedrock:
        builder.AddKungFoodBedrockModels();
        break;
    case ModelProvider.Anthropic:
        builder.AddKungFoodAnthropicModels();
        break;
    case ModelProvider.OpenAI:
        builder.AddKungFoodOpenAIModels();
        break;
    case ModelProvider.OpenAICompatible:
        builder.AddKungFoodOpenAICompatibleModels();
        break;
}
builder.AddKungFoodInteractors(options =>
{
    options.ApplicationAssembly = typeof(Program).Assembly;
    options.UseKungFoodPostgres(builder.Configuration);
});
builder.AddApi();
builder.AddAuth(passwordReset: canSendEmail);
builder.AddMcp();
var dataProtection = builder.AddKungFoodDataProtection();
builder.AddKungFoodHouseholdModelKeys(dataProtection.ModelKeySealingKey);
builder.AddOAuth();
builder.AddPublicPages();
builder.AddStorageChecks();

var app = builder.Build();

app.UseRequestLogging();
app.UseApi();
app.UseWebApp();
app.UseAuth();

app.MapDefaultEndpoints();
app.MapApi();
app.MapMcpEndpoint();
app.MapKungFoodLive("/api/households/{householdId:guid}/live")
    .RequireAuthorization(HouseholdMemberPolicy.Name);
app.MapWebApp();

return await app.RunJasperFxCommands(args);
