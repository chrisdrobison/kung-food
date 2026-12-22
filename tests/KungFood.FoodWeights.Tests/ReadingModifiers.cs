using KungFood.Kitchen;

namespace KungFood.FoodWeights.Tests;

public class ReadingModifiers
{
    public static IEnumerable<(string Modifier, string Expected)> GetReadableModifiers() =>
        [
            ("cup", "cup"),
            ("cups", "cup"),
            ("tbsp", "tbsp"),
            ("tablespoon", "tbsp"),
            ("tablespoons", "tbsp"),
            ("teaspoon", "tsp"),
            ("tsp", "tsp"),
            ("fl oz", "floz"),
            ("cup (8 fl oz)", "cup"),
            ("cup, chopped", "cup/chopped"),
            ("cup chopped", "cup/chopped"),
            ("cup slices", "cup/sliced"),
            ("cup, cubes", "cup/cubed"),
            ("cup, packed", "cup/packed"),
            ("cup unpacked", "cup/unpacked"),
            ("cup (not packed)", "cup/unpacked"),
            ("tbsp, ground", "tbsp/ground"),
            ("tsp, leaves", "tsp/leaves"),
            ("cup, chopped or diced", "cup/chopped cup/diced"),
            ("Cup,  Chopped", "cup/chopped"),
            ("small", "small"),
            ("medium", "medium"),
            ("large", "large"),
            ("extra large", "extra-large"),
            ("medium (2-1/2\" dia)", "medium"),
            ("large (3\" to 4-1/4\" dia.)", "large"),
            ("large (2-1/4 per lb, approx 3-3/4\" long, 3\" dia)", "large"),
            ("large whole (3\" dia)", "large"),
            ("clove", "clove"),
            ("cloves", "clove"),
            ("stick", "stick"),
            ("slice", "slice"),
            ("sprigs", "sprig"),
            ("leaves", "leaf"),
            ("bunch", "bunch"),
            ("can", "can"),
        ];

    public static IEnumerable<(string Modifier, DropReason Expected)> GetDroppedModifiers() =>
        [
            ("oz", DropReason.WeightUnit),
            ("lb", DropReason.WeightUnit),
            ("oz (3 oz)", DropReason.WeightUnit),
            ("serving", DropReason.Serving),
            ("cup (1 NLEA serving)", DropReason.Serving),
            ("tbsp (1 serving)", DropReason.Serving),
            ("package (10 oz)", DropReason.Package),
            ("jar Gerber Second Food (4 oz)", DropReason.Package),
            ("packet", DropReason.Package),
            ("can (10.75 oz)", DropReason.Package),
            ("cup, loosely packed", DropReason.UnreadableDetail),
            ("cup elbows", DropReason.UnreadableDetail),
            ("cup, chopped or diced, cooked", DropReason.UnreadableDetail),
            ("cup, chopped or chopped", DropReason.UnreadableDetail),
            ("cup (1\" pieces)", DropReason.UnreadableDetail),
            ("slice, thin", DropReason.UnreadableDetail),
            ("slice (1 oz)", DropReason.UnreadableDetail),
            ("large (1 oz)", DropReason.UnreadableDetail),
            ("large (16 fl oz)", DropReason.UnreadableDetail),
            ("medium bagel (4\" dia)", DropReason.UnreadableDetail),
            ("tbsp (1/4 cup)", DropReason.UnreadableDetail),
            ("steak", DropReason.OtherMeasure),
            ("fillet", DropReason.OtherMeasure),
            ("", DropReason.OtherMeasure),
        ];

    [Test]
    [MethodDataSource(nameof(GetReadableModifiers))]
    public async Task A_modifier_it_can_read_gives_its_measure_and_preparation(
        (string Modifier, string Expected) row
    )
    {
        var reading = ModifierReader.Read(row.Modifier);

        await Assert.That(reading.Dropped).IsNull().Because(row.Modifier);
        await Assert
            .That(
                string.Join(
                    ' ',
                    reading.Portions.Select(p =>
                        p.Preparation is null ? p.Measure : $"{p.Measure}/{p.Preparation}"
                    )
                )
            )
            .IsEqualTo(row.Expected)
            .Because(row.Modifier);
    }

    [Test]
    [MethodDataSource(nameof(GetDroppedModifiers))]
    public async Task A_modifier_it_cannot_read_with_certainty_is_dropped_and_says_why(
        (string Modifier, DropReason Expected) row
    )
    {
        var reading = ModifierReader.Read(row.Modifier);

        await Assert.That(reading.Portions).IsEmpty().Because(row.Modifier);
        await Assert.That(reading.Dropped).IsEqualTo(row.Expected).Because(row.Modifier);
    }

    [Test]
    public async Task Every_measure_and_preparation_it_gives_is_on_the_fixed_lists()
    {
        foreach (var (modifier, _) in GetReadableModifiers())
        foreach (var portion in ModifierReader.Read(modifier).Portions)
        {
            await Assert.That(PortionMeasures.All).Contains(portion.Measure);
            if (portion.Preparation is not null)
                await Assert.That(PortionPreparations.All).Contains(portion.Preparation);
        }
    }

    [Test]
    public async Task A_number_is_kept_as_exact_decimal_text_without_trailing_zeros()
    {
        await Assert.That(WeightsBuilder.Normalize("14.20")).IsEqualTo("14.2");
        await Assert.That(WeightsBuilder.Normalize("125.0")).IsEqualTo("125");
        await Assert.That(WeightsBuilder.Normalize("0.250")).IsEqualTo("0.25");
        await Assert.That(WeightsBuilder.Normalize("0.5")).IsEqualTo("0.5");
        await Assert.That(WeightsBuilder.Normalize("1")).IsEqualTo("1");
        await Assert.That(WeightsBuilder.Normalize("1e3")).IsNull();
        await Assert.That(WeightsBuilder.Normalize("-1")).IsNull();
        await Assert.That(WeightsBuilder.Normalize("")).IsNull();
        await Assert.That(WeightsBuilder.Normalize("1,5")).IsNull();
    }
}
