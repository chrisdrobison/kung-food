namespace KungFood.Kitchen.Tests;

public sealed record PanFixtureRow(
    string Id,
    Pan Recipe,
    Pan Yours,
    bool Refused,
    Rational? ExpectedFactor,
    Rational? ExpectedOffer
);
