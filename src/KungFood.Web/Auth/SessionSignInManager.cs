using FluentResults;
using KungFood.Application.Accounts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Wolverine;

namespace KungFood.Web.Auth;

// Identity's pre-sign-in check, which passkey sign-in runs, asks whether the account may sign in; the password and Google actions ask it too before they sign in.
internal sealed class SessionSignInManager(
    UserManager<SessionAccount> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<SessionAccount> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<SessionAccount>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<SessionAccount> confirmation,
    IMessageBus bus
)
    : SignInManager<SessionAccount>(
        userManager,
        contextAccessor,
        claimsFactory,
        optionsAccessor,
        logger,
        schemes,
        confirmation
    )
{
    public override async Task<bool> CanSignInAsync(SessionAccount user) =>
        await base.CanSignInAsync(user)
        && (
            await bus.InvokeAsync<Result>(new CheckSignIn(user.Id), Context.RequestAborted)
        ).IsSuccess;
}
