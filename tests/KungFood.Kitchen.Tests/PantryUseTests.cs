namespace KungFood.Kitchen.Tests;

public class PantryUseTests
{
    private static readonly WeightPortion FlourCup = new("cup", null, 1, 125);
    private static readonly WeightPortion MilkCup = new("cup", null, 1, 240);
    private static readonly WeightPortion ChickenEach = new("each", null, 1, 150);

    private static Quantity CreateGrams(Rational amount) => Quantity.Exact(amount, Unit.Gram);

    private static ShoppingLine CreateLine(Quantity? quantity, string text = "") =>
        new(quantity, text);

    private static PantryUseAmount? ComputePantryUse(
        Quantity held,
        IReadOnlyList<ShoppingLine> lines,
        params WeightPortion[] portions
    ) => PantryUseCalculator.Calculate(held, lines, portions);

    [Test]
    public async Task The_same_unit_takes_the_amount_off()
    {
        var use = ComputePantryUse(CreateGrams(500), [CreateLine(CreateGrams(200))]);

        await Assert.That(use).IsEqualTo(new PantryUseAmount(200, 300, false));
    }

    [Test]
    public async Task Another_unit_of_the_same_dimension_is_converted_exactly()
    {
        var use = ComputePantryUse(
            Quantity.Exact(1, Unit.Kilogram),
            [CreateLine(CreateGrams(250))]
        );

        await Assert
            .That(use)
            .IsEqualTo(new PantryUseAmount(new Rational(1, 4), new Rational(3, 4), false));
    }

    [Test]
    public async Task A_volume_line_against_a_mass_is_weighed_by_portions_and_is_an_estimate()
    {
        var use = ComputePantryUse(
            Quantity.Exact(1, Unit.Kilogram),
            [CreateLine(Quantity.Exact(1, Unit.Cup), "flour")],
            FlourCup
        );

        await Assert
            .That(use)
            .IsEqualTo(new PantryUseAmount(new Rational(1, 8), new Rational(7, 8), true));
    }

    [Test]
    public async Task A_mass_line_against_a_volume_takes_the_same_share_of_it()
    {
        var use = ComputePantryUse(
            Quantity.Exact(2, Unit.Cup),
            [CreateLine(CreateGrams(120), "milk")],
            MilkCup
        );

        await Assert
            .That(use)
            .IsEqualTo(new PantryUseAmount(new Rational(1, 2), new Rational(3, 2), true));
    }

    [Test]
    public async Task A_count_line_against_a_mass_is_weighed_by_portions()
    {
        var use = ComputePantryUse(
            Quantity.Exact(1, Unit.Kilogram),
            [CreateLine(Quantity.Exact(2), "chicken thighs")],
            ChickenEach
        );

        await Assert
            .That(use)
            .IsEqualTo(new PantryUseAmount(new Rational(3, 10), new Rational(7, 10), true));
    }

    [Test]
    public async Task A_count_takes_a_count_off()
    {
        var use = ComputePantryUse(Quantity.Exact(12), [CreateLine(Quantity.Exact(4), "eggs")]);

        await Assert.That(use).IsEqualTo(new PantryUseAmount(4, 8, false));
    }

    [Test]
    public async Task A_part_of_an_item_does_not_come_off_a_plain_count()
    {
        var use = ComputePantryUse(
            Quantity.Exact(3),
            [CreateLine(Quantity.Exact(2), "cloves garlic")]
        );

        await Assert.That(use).IsNull();
    }

    [Test]
    public async Task A_can_is_a_whole_item()
    {
        var use = ComputePantryUse(
            Quantity.Exact(3),
            [CreateLine(Quantity.Exact(1), "can tomatoes")]
        );

        await Assert.That(use).IsEqualTo(new PantryUseAmount(1, 2, false));
    }

    [Test]
    public async Task A_plain_count_takes_no_weight_or_volume_line()
    {
        var use = ComputePantryUse(
            Quantity.Exact(3),
            [CreateLine(CreateGrams(200), "garlic")],
            FlourCup
        );

        await Assert.That(use).IsNull();
    }

    [Test]
    public async Task A_range_counts_its_low_end_and_an_approximate_amount_its_number()
    {
        var use = ComputePantryUse(
            Quantity.Exact(10),
            [CreateLine(Quantity.Range(2, 4), "eggs"), CreateLine(Quantity.Approximate(1), "eggs")]
        );

        await Assert.That(use).IsEqualTo(new PantryUseAmount(3, 7, false));
    }

    [Test]
    public async Task Lines_with_no_amount_count_nothing()
    {
        var use = ComputePantryUse(
            Quantity.Exact(10),
            [
                CreateLine(null, "eggs"),
                CreateLine(Quantity.ToTaste(), "eggs"),
                CreateLine(Quantity.Exact(2), "eggs"),
            ]
        );

        await Assert.That(use).IsEqualTo(new PantryUseAmount(2, 8, false));
    }

    [Test]
    public async Task No_line_with_an_amount_gives_nothing()
    {
        var use = ComputePantryUse(
            Quantity.Exact(10),
            [CreateLine(null, "eggs"), CreateLine(Quantity.ToTaste(), "eggs")]
        );

        await Assert.That(use).IsNull();
    }

    [Test]
    public async Task A_line_that_cannot_be_worked_out_gives_nothing_for_all_of_them()
    {
        var use = ComputePantryUse(
            Quantity.Exact(1, Unit.Kilogram),
            [CreateLine(CreateGrams(100)), CreateLine(Quantity.Exact(1, Unit.Cup), "flour")]
        );

        await Assert.That(use).IsNull();
    }

    [Test]
    public async Task A_held_volume_that_cannot_be_weighed_gives_nothing_against_a_mass_line()
    {
        var use = ComputePantryUse(
            Quantity.Exact(2, Unit.Cup),
            [CreateLine(CreateGrams(120), "milk")]
        );

        await Assert.That(use).IsNull();
    }

    [Test]
    public async Task Using_more_than_is_held_leaves_nothing()
    {
        var use = ComputePantryUse(Quantity.Exact(2), [CreateLine(Quantity.Exact(3), "eggs")]);

        await Assert.That(use).IsEqualTo(new PantryUseAmount(3, 0, false));
    }

    [Test]
    public async Task What_is_left_is_exact_up_to_a_denominator_of_1000()
    {
        var use = ComputePantryUse(
            Quantity.Exact(1, Unit.Kilogram),
            [CreateLine(Quantity.Exact(1, Unit.Kilogram) * new Rational(1, 8))]
        );

        await Assert.That(use!.Left).IsEqualTo(new Rational(7, 8));
    }

    [Test]
    public async Task What_is_left_goes_to_the_nearest_thousandth_above_it_and_used_stays_exact()
    {
        var use = ComputePantryUse(
            Quantity.Exact(1, Unit.Kilogram),
            [CreateLine(Quantity.Exact(new Rational(1, 1001), Unit.Kilogram))]
        );

        await Assert.That(use!.Left).IsEqualTo(new Rational(999, 1000));
        await Assert.That(use.Used).IsEqualTo(new Rational(1, 1001));
    }

    [Test]
    public async Task A_left_that_rounds_to_nothing_is_nothing()
    {
        var use = ComputePantryUse(
            Quantity.Exact(1),
            [CreateLine(Quantity.Exact(new Rational(2999, 3000)), "eggs")]
        );

        await Assert.That(use!.Left).IsEqualTo(Rational.Zero);
    }
}
