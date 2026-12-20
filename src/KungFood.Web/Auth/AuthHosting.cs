using FluentResults;
using KungFood.Application.Accounts;
using KungFood.Application.Admin;
using KungFood.Contracts;
using KungFood.Domain.Admin;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Wolverine;

namespace KungFood.Web.Auth;

internal static class AuthHosting
{
    public const string RequestHeader = "X-KF-Request";
    public const string RequestHeaderValue = "1";
    private const string ApiPrefix = "/api";

    public static WebApplicationBuilder AddAuth(
        this WebApplicationBuilder builder,
        bool passwordReset
    )
    {
        var passkeys = builder
            .Configuration.GetSection(PasskeysOptions.Section)
            .Get<PasskeysOptions>()
            ?? new PasskeysOptions();
        var serverDomain = passkeys.ServerDomain
            ?? throw new InvalidOperationException(
                "Configuration 'Passkeys:ServerDomain' is missing."
            );
        var origins = passkeys.Origins is { Length: > 0 } configured
            ? new HashSet<string>(configured, StringComparer.OrdinalIgnoreCase)
            : throw new InvalidOperationException("Configuration 'Passkeys:Origins' is missing.");

        builder.Services.Configure<IdentityPasskeyOptions>(options =>
        {
            options.ServerDomain = serverDomain;
            options.UserVerificationRequirement = "required";
            options.ResidentKeyRequirement = "required";
            options.ValidateOrigin = context =>
                ValueTask.FromResult(!context.CrossOrigin && origins.Contains(context.Origin));
        });

        builder
            .Services.AddIdentityCore<SessionAccount>()
            .AddUserStore<AccountStore>()
            .AddSignInManager<SessionSignInManager>();
        builder.Services.Configure<PasswordHasherOptions>(options =>
            options.IterationCount = 210_000
        );
        builder.Services.AddSingleton(provider => new PasswordSecrets(
            new PasswordHasher<SessionAccount>(
                provider.GetRequiredService<IOptions<PasswordHasherOptions>>()
            )
        ));
        // Our own rules for an account's details are the handlers', and Identity must not look names up in the store.
        builder.Services.RemoveAll<IUserValidator<SessionAccount>>();

        builder
            .Services.AddAuthentication(IdentityConstants.ApplicationScheme)
            .AddIdentityCookies();
        builder.Services.ConfigureApplicationCookie(options =>
        {
            options.Cookie.Name = "kf.session";
            options.Cookie.HttpOnly = true;
            options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
            options.Cookie.SameSite = SameSiteMode.Lax;
            options.ExpireTimeSpan = TimeSpan.FromDays(14);
            options.SlidingExpiration = true;
            options.Events.OnRedirectToLogin = context =>
                Respond(context.Response, StatusCodes.Status401Unauthorized);
            options.Events.OnRedirectToAccessDenied = context =>
                Respond(context.Response, StatusCodes.Status403Forbidden);
            options.Events.OnSigningIn = context =>
            {
                SessionSignIn.Stamp(
                    context.Properties,
                    context
                        .HttpContext.RequestServices.GetRequiredService<TimeProvider>()
                        .GetUtcNow()
                );
                return Task.CompletedTask;
            };
            options.Events.OnSignedIn = SendRecordSignIn;
            options.Events.OnValidatePrincipal = EndSessionOfDisabledAccount;
        });

        builder.Services.Configure<CookieAuthenticationOptions>(
            IdentityConstants.TwoFactorUserIdScheme,
            options =>
            {
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
            }
        );

        // The short-lived cookie that carries Google's answer from the callback to the action that finishes it.
        builder.Services.Configure<CookieAuthenticationOptions>(
            IdentityConstants.ExternalScheme,
            options =>
            {
                options.Cookie.Name = "kf.external";
                options.Cookie.HttpOnly = true;
                options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
                options.Cookie.SameSite = SameSiteMode.Lax;
                options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
            }
        );

        var google = GoogleSettings.From(builder.Configuration);
        builder.Services.AddSingleton(
            new ExternalProviders(Google: google is not null, PasswordReset: passwordReset)
        );
        if (google is not null)
            builder.Services.AddAuthentication().AddGoogleSignIn(google);

        // Anything under /api needs a signed-in account unless its endpoint says AllowAnonymous.
        // A request that matched no endpoint, or only the router's own 404 or 405 stub, has nothing to guard.
        builder
            .Services.AddAuthorizationBuilder()
            .SetFallbackPolicy(
                new AuthorizationPolicyBuilder()
                    .RequireAssertion(context =>
                        context.User.Identity?.IsAuthenticated == true
                        || context.Resource is HttpContext http
                            && (
                                !http.Request.Path.StartsWithSegments(ApiPrefix)
                                || http.GetEndpoint() is not { Metadata.Count: > 0 }
                            )
                    )
                    .Build()
            )
            .AddPolicy(SignedInPolicy.Name, policy =>
                policy
                    .RequireAuthenticatedUser()
                    .RequireAssertion(context => context.User.FindAccountId() is not null)
            )
            .AddPolicy(HouseholdMemberPolicy.Name, policy =>
                policy.RequireAuthenticatedUser().AddRequirements(new HouseholdMemberRequirement())
            )
            .AddPolicy(InstanceAdminPolicy.Name, policy =>
                policy.AddRequirements(new InstanceAdminRequirement())
            );
        builder.Services.AddScoped<IAuthorizationHandler, HouseholdMemberHandler>();
        builder.Services.AddScoped<IAuthorizationHandler, InstanceAdminHandler>();
        builder.Services.AddSingleton(
            new FirstAdminRule(
                builder
                    .Configuration.GetSection(AdminOptions.Section)
                    .Get<AdminOptions>()
                    ?.FirstAdminEmail
            )
        );
        builder.Services.AddSingleton<
            IAuthorizationMiddlewareResultHandler,
            HouseholdAuthorizationResultHandler
        >();

        return builder;
    }

    // Cookie-authenticated JSON endpoints are only called from our own page. A cross-site form or
    // plain navigation cannot add a custom header, so requiring one on writes blocks forged requests.
    public static WebApplication UseAuth(this WebApplication app)
    {
        app.Use(
            async (context, next) =>
            {
                if (
                    context.Request.Path.StartsWithSegments(ApiPrefix)
                    && !HttpMethods.IsGet(context.Request.Method)
                    && !HttpMethods.IsHead(context.Request.Method)
                    && !IsGoogleSignInForm(context.Request)
                    && context.Request.Headers[RequestHeader] != RequestHeaderValue
                )
                {
                    await Problems.MissingRequestHeader.WriteAsync(
                        context,
                        $"Send the {RequestHeader} header with {RequestHeaderValue} on every write."
                    );
                    return;
                }

                await next();
            }
        );
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }

    // A browser form cannot send the header; the post only starts a redirect to Google and changes nothing here.
    private static bool IsGoogleSignInForm(HttpRequest request) =>
        HttpMethods.IsPost(request.Method)
        && request.Path.Equals("/api/auth/google/sign-in", StringComparison.OrdinalIgnoreCase);

    private static async Task SendRecordSignIn(CookieSignedInContext context)
    {
        if (context.Principal?.FindAccountId() is { } accountId)
            await context
                .HttpContext.RequestServices.GetRequiredService<IMessageBus>()
                .InvokeAsync<Result>(
                    new RecordSignIn(accountId),
                    context.HttpContext.RequestAborted
                );
    }

    // One primary-key read per cookie request, in place of Identity's security stamp checked on an interval (ADR 0138).
    private static async Task EndSessionOfDisabledAccount(CookieValidatePrincipalContext context)
    {
        if (context.Principal?.FindAccountId() is not { } accountId)
            return;

        var checkedSignIn = await context
            .HttpContext.RequestServices.GetRequiredService<IMessageBus>()
            .InvokeAsync<Result>(new CheckSignIn(accountId), context.HttpContext.RequestAborted);
        if (checkedSignIn.IsSuccess)
            return;

        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
    }

    private static Task Respond(HttpResponse response, int statusCode)
    {
        response.StatusCode = statusCode;
        return Task.CompletedTask;
    }
}
