using System.Numerics;
using KungFood.Domain.Recipes;
using KungFood.Domain.Shopping;
using KungFood.Kitchen;
using KungFood.Repositories;
using TUnit.Assertions.Enums;

namespace KungFood.Testing;

/// <summary>What every <see cref="IShoppingListRepository"/> does. The Postgres adapter inherits it.</summary>
public abstract class ShoppingListRepositoryContract
{
    private static readonly DateTimeOffset Added = new(2026, 12, 10, 12, 0, 0, TimeSpan.Zero);

    protected abstract Task<IShoppingListRepository> CreateRepositoryAsync();

    /// <summary>A household the repository can keep a list for.</summary>
    protected abstract Task<Guid> CreateHouseholdAsync();

    [Test]
    public async Task A_household_with_no_list_reads_the_empty_list_at_version_zero()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();

        var list = await repository.GetAsync(household);

        await Assert.That(list.Items).IsEmpty();
        await Assert.That(list.Version).IsEqualTo(0L);
    }

    [Test]
    public async Task A_change_is_given_the_list_as_kept_and_the_empty_list_when_there_is_none()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        ShoppingList? first = null;
        ShoppingList? second = null;

        await repository.UpdateAsync(household, list =>
        {
            first = list;
            return list with { Items = [CreateShoppingItem("flour", "Flour")] };
        });
        await repository.UpdateAsync(household, list =>
        {
            second = list;
            return list;
        });

        await Assert.That(first!.Items).IsEmpty();
        await Assert.That(first.Version).IsEqualTo(0L);
        await Assert.That(second!.Items.Select(i => i.Text)).IsEquivalentTo(["Flour"]);
        await Assert.That(second.Version).IsEqualTo(1L);
    }

    [Test]
    public async Task Each_kept_change_raises_the_version_by_one_and_the_list_returned_is_the_list_kept()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();

        var added = await repository.UpdateAsync(household, list =>
            list with
            {
                Items = [CreateShoppingItem("flour", "Flour")],
            }
        );
        var unchanged = await repository.UpdateAsync(household, list => list);
        var emptied = await repository.UpdateAsync(household, list => list with { Items = [] });

        await Assert.That(added!.Version).IsEqualTo(1L);
        await Assert.That(unchanged!.Version).IsEqualTo(2L);
        await Assert.That(emptied!.Version).IsEqualTo(3L);
        await Assert.That(emptied.Items).IsEmpty();
        await AssertSameAsync(unchanged, added with { Version = 2 });
        var read = await repository.GetAsync(household);
        await AssertSameAsync(emptied, read);
    }

    [Test]
    public async Task A_change_that_returns_nothing_keeps_nothing_and_leaves_the_version_alone()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();

        var nothingOnNothing = await repository.UpdateAsync(household, _ => null);
        var afterwards = await repository.GetAsync(household);
        var added = await repository.UpdateAsync(household, list =>
            list with
            {
                Items = [CreateShoppingItem("flour", "Flour")],
            }
        );
        var nothingOnSomething = await repository.UpdateAsync(household, _ => null);

        await Assert.That(nothingOnNothing).IsNull();
        await Assert.That(afterwards.Version).IsEqualTo(0L);
        await Assert.That(added!.Version).IsEqualTo(1L);
        await Assert.That(nothingOnSomething).IsNull();
        await AssertSameAsync(added, await repository.GetAsync(household));
    }

    [Test]
    public async Task A_change_that_throws_keeps_nothing_and_lets_the_failure_through()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var added = await repository.UpdateAsync(household, list =>
            list with
            {
                Items = [CreateShoppingItem("flour", "Flour")],
            }
        );

        await Assert
            .That(async () =>
                await repository.UpdateAsync(household, _ =>
                    throw new InvalidOperationException("Not today.")
                )
            )
            .Throws<InvalidOperationException>();

        await AssertSameAsync(added!, await repository.GetAsync(household));
    }

    [Test]
    public async Task Items_stay_in_the_order_the_change_gave_them_and_so_do_their_contributions()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var items = Enumerable
            .Range(0, 40)
            .Select(i =>
                CreateShoppingItem(
                    null,
                    $"Item {40 - i}",
                    CreateContribution(null, "a"),
                    CreateContribution(null, "b"),
                    CreateContribution(null, "c")
                ) with
                {
                    AddedAt = Added.AddSeconds(i % 3),
                }
            )
            .ToList();
        await repository.UpdateAsync(household, list => list with { Items = items });

        var read = await repository.GetAsync(household);
        await Assert
            .That(read.Items.Select(i => i.Id))
            .IsEquivalentTo(items.Select(i => i.Id), CollectionOrdering.Matching);
        await Assert
            .That(read.Items[0].Contributions.Select(c => c.LineText))
            .IsEquivalentTo(["a", "b", "c"], CollectionOrdering.Matching);

        items.Reverse();
        items[0] = items[0] with { Contributions = [.. items[0].Contributions.Reverse()] };
        await repository.UpdateAsync(household, list => list with { Items = items });

        var reversed = await repository.GetAsync(household);
        await Assert
            .That(reversed.Items.Select(i => i.Id))
            .IsEquivalentTo(items.Select(i => i.Id), CollectionOrdering.Matching);
        await Assert
            .That(reversed.Items[0].Contributions.Select(c => c.LineText))
            .IsEquivalentTo(["c", "b", "a"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_change_replaces_the_whole_list_dropping_moving_and_editing_items_and_contributions()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var (flour, sugar, salt) = (
            CreateShoppingItem("flour", "Flour", CreateContribution(CreateGrams(200))),
            CreateShoppingItem("sugar", "Sugar", CreateContribution(CreateGrams(50))),
            CreateShoppingItem(null, "Salt", CreateContribution(null))
        );
        await repository.UpdateAsync(household, list => list with { Items = [flour, sugar, salt] });

        var expected = await repository.UpdateAsync(household, list =>
            list with
            {
                Items =
                [
                    salt with
                    {
                        Checked = true,
                    },
                    flour with
                    {
                        Contributions =
                        [
                            .. flour.Contributions,
                            CreateContribution(CreateGrams(100)),
                        ],
                    },
                ],
            }
        );

        await AssertSameAsync(expected!, await repository.GetAsync(household));
        await Assert
            .That(expected!.Items.Select(i => i.Id))
            .IsEquivalentTo([salt.Id, flour.Id], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Amounts_scales_and_text_come_back_exactly_as_kept()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var recipe = Guid.NewGuid();
        var huge = new Rational(BigInteger.Pow(10, 30) + 1, 7);
        var items = new[]
        {
            CreateShoppingItem(
                "flour",
                "Flour",
                CreateContribution(
                    CreateGrams(200),
                    "200 g flour",
                    recipe,
                    "Bread",
                    new Rational(3, 2)
                ),
                CreateContribution(
                    Quantity.Range(new Rational(1, 2), new Rational(3, 4), Unit.Cup),
                    "½ to ¾ cup flour",
                    recipe,
                    "Bread",
                    new Rational(1, 3)
                ),
                CreateContribution(Quantity.Exact(new Rational(7, 3)), "7/3 flour"),
                CreateContribution(
                    Quantity.Exact(huge, Unit.Gram),
                    "a great deal of flour",
                    recipe,
                    "Bread",
                    huge
                ),
                CreateContribution(Quantity.Exact(0, Unit.Gram), "no flour"),
                CreateContribution(Quantity.Range(2, 2, Unit.Pound), "2 lb flour")
            ) with
            {
                Checked = true,
                AddedAt = Added.AddSeconds(30),
                ChangedAmount = Quantity.Range(new Rational(1, 3), huge, Unit.Cup),
            },
            CreateShoppingItem(
                null,
                "  spaced out ",
                CreateContribution(null, "Crème fraîche, \"quoted\", 'single', 100% of _ and \\")
            ) with
            {
                ChangedAmount = Quantity.Exact(huge),
            },
            CreateShoppingItem(
                null,
                new string('é', ShoppingListRules.TextMaxLength),
                CreateContribution(
                    null,
                    new string('日', ShoppingListRules.TextMaxLength),
                    Guid.NewGuid(),
                    new string('ü', RecipeRules.TitleMaxLength)
                )
            ),
        };

        var kept = await repository.UpdateAsync(household, list => list with { Items = items });

        await AssertSameAsync(new ShoppingList(items, 1), kept!);
        await AssertSameAsync(new ShoppingList(items, 1), await repository.GetAsync(household));
    }

    [Test]
    public async Task Another_household_has_a_list_of_its_own_with_its_own_version()
    {
        var repository = await CreateRepositoryAsync();
        var household = await CreateHouseholdAsync();
        var other = await CreateHouseholdAsync();
        await repository.UpdateAsync(household, list =>
            list with
            {
                Items =
                [
                    CreateShoppingItem("flour", "Flour", CreateContribution(CreateGrams(200))),
                ],
            }
        );
        await repository.UpdateAsync(household, list =>
            list with
            {
                Items =
                [
                    .. list.Items,
                    CreateShoppingItem("sugar", "Sugar", CreateContribution(CreateGrams(50))),
                ],
            }
        );

        var untouched = await repository.GetAsync(other);
        await repository.UpdateAsync(other, list =>
            list with
            {
                Items = [CreateShoppingItem("salt", "Salt", CreateContribution(CreateGrams(5)))],
            }
        );
        await repository.UpdateAsync(other, list => list with { Items = [] });

        await Assert.That(untouched.Items).IsEmpty();
        await Assert.That(untouched.Version).IsEqualTo(0L);
        var mine = await repository.GetAsync(household);
        await Assert
            .That(mine.Items.Select(i => i.Text))
            .IsEquivalentTo(["Flour", "Sugar"], CollectionOrdering.Matching);
        await Assert.That(mine.Version).IsEqualTo(2L);
        var theirs = await repository.GetAsync(other);
        await Assert.That(theirs.Items).IsEmpty();
        await Assert.That(theirs.Version).IsEqualTo(2L);
    }

    private static Quantity CreateGrams(long amount) => Quantity.Exact(amount, Unit.Gram);

    private static ShoppingContribution CreateContribution(
        Quantity? quantity,
        string text = "a line",
        Guid? recipe = null,
        string? title = null,
        Rational? scale = null
    ) => new(Guid.NewGuid(), recipe, title, text, quantity, scale ?? Rational.One);

    private static ShoppingItem CreateShoppingItem(
        string? food,
        string text,
        params ShoppingContribution[] lines
    ) => new(Guid.NewGuid(), food, text, false, Added, lines);

    private static async Task AssertSameAsync(ShoppingList expected, ShoppingList actual)
    {
        await Assert.That(actual.Version).IsEqualTo(expected.Version);
        await Assert.That(actual.Items.Count).IsEqualTo(expected.Items.Count);
        foreach (var (want, got) in expected.Items.Zip(actual.Items))
        {
            await Assert.That(got.Id).IsEqualTo(want.Id);
            await Assert.That(got.FoodId).IsEqualTo(want.FoodId);
            await Assert.That(got.Text).IsEqualTo(want.Text);
            await Assert.That(got.Checked).IsEqualTo(want.Checked);
            await Assert.That(got.AddedAt).IsEqualTo(want.AddedAt);
            await Assert.That(got.ChangedAmount).IsEqualTo(want.ChangedAmount);
            await Assert.That(got.Contributions.Count).IsEqualTo(want.Contributions.Count);
            foreach (var (wantLine, gotLine) in want.Contributions.Zip(got.Contributions))
            {
                await Assert.That(gotLine.Id).IsEqualTo(wantLine.Id);
                await Assert.That(gotLine.RecipeId).IsEqualTo(wantLine.RecipeId);
                await Assert.That(gotLine.RecipeTitle).IsEqualTo(wantLine.RecipeTitle);
                await Assert.That(gotLine.LineText).IsEqualTo(wantLine.LineText);
                await Assert.That(gotLine.Quantity).IsEqualTo(wantLine.Quantity);
                await Assert.That(gotLine.Scale).IsEqualTo(wantLine.Scale);
            }
        }
    }
}
