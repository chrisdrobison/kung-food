using FluentResults;
using KungFood.Application.Households;
using KungFood.Application.Invitations;
using KungFood.Domain.Households;
using KungFood.Domain.Invitations;
using KungFood.Repositories;
using Wolverine.Attributes;

namespace KungFood.Interactors.Invitations;

[WolverineHandler]
public static class InvitationsHandlers
{
    public static async Task<Result<IssuedInvitation>> Handle(
        CreateInvitation command,
        IHouseholdRepository households,
        IInvitationRepository invitations,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (
            await FindOwnerRefusalAsync(command.Caller, households, cancellationToken) is
            { } refusal
        )
            return Result.Fail<IssuedInvitation>(refusal);

        var issued = InvitationRules.Issue(
            Guid.CreateVersion7(),
            command.Caller.HouseholdId,
            command.Caller.AccountId,
            clock.GetUtcNow()
        );
        await invitations.AddAsync(
            command.Caller.HouseholdId,
            issued.Invitation,
            InvitationRules.HashToken(issued.Token)!,
            cancellationToken
        );
        return Result.Ok(issued);
    }

    public static async Task<Result<IReadOnlyList<Invitation>>> Handle(
        ListInvitations query,
        IHouseholdRepository households,
        IInvitationRepository invitations,
        TimeProvider clock,
        CancellationToken cancellationToken
    ) =>
        await FindOwnerRefusalAsync(query.Caller, households, cancellationToken) is { } refusal
            ? Result.Fail<IReadOnlyList<Invitation>>(refusal)
            : Result.Ok(
                await invitations.ListOpenAsync(
                    query.Caller.HouseholdId,
                    clock.GetUtcNow(),
                    cancellationToken
                )
            );

    public static async Task<Result> Handle(
        RevokeInvitation command,
        IHouseholdRepository households,
        IInvitationRepository invitations,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (
            await FindOwnerRefusalAsync(command.Caller, households, cancellationToken) is
            { } refusal
        )
            return Result.Fail(refusal);

        return await invitations.RevokeAsync(
            command.Caller.HouseholdId,
            command.InvitationId,
            clock.GetUtcNow(),
            cancellationToken
        )
            ? Result.Ok()
            : Result.Fail(new NoSuchInvitation());
    }

    public static async Task<Result<Household>> Handle(
        AcceptInvitation command,
        IHouseholdRepository households,
        IInvitationRepository invitations,
        TimeProvider clock,
        CancellationToken cancellationToken
    )
    {
        if (
            command.AccountId == Guid.Empty
            || InvitationRules.HashToken(command.Token) is not { } hash
        )
            return Result.Fail<Household>(new InvitationNotUsable());

        return
            await invitations.AcceptAsync(
                hash,
                command.AccountId,
                clock.GetUtcNow(),
                cancellationToken
            )
                is { } accepted
            && await households.FindAsync(accepted.HouseholdId, cancellationToken) is { } household
            ? Result.Ok(household)
            : Result.Fail<Household>(new InvitationNotUsable());
    }

    private static async Task<Error?> FindOwnerRefusalAsync(
        Caller caller,
        IHouseholdRepository households,
        CancellationToken cancellationToken
    ) =>
        await households.FindAsync(caller.HouseholdId, cancellationToken) is not { } household
            ? new NoSuchHousehold()
        : household.IsOwnedBy(caller.AccountId) ? null
        : new NotAnOwner();
}
