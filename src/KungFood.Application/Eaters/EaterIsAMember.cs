using FluentResults;

namespace KungFood.Application.Eaters;

public sealed class EaterIsAMember()
    : Error(
        "the eater is a member of the household, so their name and place are the account's to change"
    );
