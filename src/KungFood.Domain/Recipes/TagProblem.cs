namespace KungFood.Domain.Recipes;

public enum TagProblem
{
    TooLong,
    TooMany,
    HasComma,
    HasControlCharacter,
    Duplicate,
    Blank,
}
