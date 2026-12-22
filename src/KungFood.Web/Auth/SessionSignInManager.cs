using FluentResults;
using KungFood.Application.Accounts;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Wolverine;

namespace KungFood.Web.Auth;

/// <summary>Identity's sign-in manager, refusing accounts that may not sign in.</summary>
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
