using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.Extensions.Options;

namespace KungFood.Web.DataProtection;

internal static class DataProtectionHosting
{
    /// <summary>The name that lets every instance, and every restart, read the same keys.</summary>
    public const string ApplicationName = "kung-food";

    public static WebApplicationBuilder AddKungFoodDataProtection(
        this WebApplicationBuilder builder
    )
    {
        builder.Services.AddSingleton(DataProtectionSettings.From(builder.Configuration));
        builder.Services.AddSingleton<StoredKeyRing>();
        builder.Services.AddSingleton<SealedXmlEncryptor>();
        builder.Services.AddDataProtection().SetApplicationName(ApplicationName);
        builder.Services.AddSingleton<IConfigureOptions<KeyManagementOptions>>(
            services => new ConfigureOptions<KeyManagementOptions>(options =>
            {
                options.XmlRepository = services.GetRequiredService<StoredKeyRing>();
                options.XmlEncryptor = services.GetRequiredService<SealedXmlEncryptor>();
            })
        );
        return builder;
    }
}
