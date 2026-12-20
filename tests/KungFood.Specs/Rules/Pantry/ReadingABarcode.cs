using KungFood.Domain.Pantry;

namespace KungFood.Specs.Rules.Pantry;

public class ReadingABarcode
{
    [Test]
    [Arguments("5000157024671", "5000157024671")]
    [Arguments(" 5000157024671 ", "5000157024671")]
    [Arguments("036000291452", "0036000291452")]
    [Arguments("96385074", "96385074")]
    public async Task A_number_with_a_holding_check_digit_is_kept_as_13_digits_or_as_the_8_of_an_EAN_8(
        string text,
        string kept
    )
    {
        var parsed = Barcode.TryParse(text, out var barcode);

        await Assert.That(parsed).IsTrue();
        await Assert.That(barcode!.Digits).IsEqualTo(kept);
    }

    [Test]
    [Arguments("5000157024672")]
    [Arguments("50001570246")]
    [Arguments("50001570246x1")]
    [Arguments("5000 1570 24671")]
    [Arguments("96385075")]
    [Arguments("")]
    [Arguments(null)]
    public async Task A_number_with_the_wrong_check_digit_length_or_a_character_that_is_not_a_digit_is_invalid(
        string? text
    )
    {
        await Assert.That(Barcode.TryParse(text, out _)).IsFalse();
    }
}
