using KungFood.Domain.Imports;

namespace KungFood.RecipePages.Tests;

public class ReadingAwkwardJsonLd
{
    [Test]
    [Arguments("lentil-stew-seo-graph")]
    [Arguments("lentil-stew-type-array")]
    [Arguments("lentil-stew-sections")]
    [Arguments("lentil-stew-steps-one-string")]
    [Arguments("lentil-stew-image-object")]
    [Arguments("lentil-stew-image-array")]
    [Arguments("lentil-stew-entities")]
    [Arguments("malformed-json-ld-beside-good")]
    public async Task Each_awkward_shape_gives_the_same_recipe_as_the_clean_page(string page)
    {
        var recipe = RecipePageReading.Read(page);

        await Assert.That(LentilStew.JoinSharedParts(recipe)).IsEqualTo(LentilStew.Expected);
    }

    [Test]
    public async Task A_recipe_among_the_nodes_an_SEO_plugin_emits_is_found_with_its_references_resolved()
    {
        var recipe = RecipePageReading.Read("lentil-stew-seo-graph");

        await Assert.That(recipe!.Author).IsEqualTo(LentilStew.Author);
        await Assert.That(recipe.ImageUrl).IsEqualTo(LentilStew.ImageUrl);
        await Assert.That(recipe.Yield).IsEqualTo("6 servings");
        await Assert.That(recipe.TotalTime).IsEqualTo(TimeSpan.FromMinutes(55));
    }

    [Test]
    public async Task A_how_to_section_names_its_steps_and_keeps_their_order()
    {
        var recipe = RecipePageReading.Read("lentil-stew-sections");

        await Assert
            .That(recipe!.StepSections.Select(s => s.Name ?? "-"))
            .IsEquivalentTo(["Build the base", "Simmer and finish"], CollectionOrdering.Matching);
        await Assert
            .That(recipe.StepSections[0].Steps)
            .IsEquivalentTo(LentilStew.Steps[..2], CollectionOrdering.Matching);
        await Assert
            .That(recipe.StepSections[1].Steps)
            .IsEquivalentTo(LentilStew.Steps[2..], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Steps_beside_sections_keep_their_place_in_unnamed_sections()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            """
            {"@type":"Recipe","name":"Toast","recipeIngredient":["bread","butter"],
             "recipeInstructions":[
               "Slice the bread.",
               {"@type":"HowToSection","name":"Toast it","itemListElement":[{"@type":"HowToStep","text":"Heat the pan."},"Brown both sides."]},
               {"@type":"HowToStep","name":"Butter it"}]}
            """
        );

        await Assert
            .That(recipe!.StepSections.Select(s => s.Name ?? "-"))
            .IsEquivalentTo(["-", "Toast it", "-"], CollectionOrdering.Matching);
        await Assert
            .That(recipe.Steps)
            .IsEquivalentTo(
                ["Slice the bread.", "Heat the pan.", "Brown both sides.", "Butter it"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Steps_as_one_string_with_no_line_breaks_are_one_step()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            """{"@type":"Recipe","name":"Toast","recipeInstructions":"Toast the bread until golden."}"""
        );

        await Assert
            .That(recipe!.Steps)
            .IsEquivalentTo(["Toast the bread until golden."], CollectionOrdering.Matching);
    }

    [Test]
    public async Task An_item_list_of_steps_reads_like_an_array_of_steps()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            """
            {"@type":"Recipe","name":"Toast",
             "recipeInstructions":{"@type":"ItemList","itemListElement":[
               {"@type":"ListItem","position":1,"text":"Slice."},{"@type":"HowToStep","text":"Toast."}]}}
            """
        );

        await Assert
            .That(recipe!.Steps)
            .IsEquivalentTo(["Slice.", "Toast."], CollectionOrdering.Matching);
    }

    [Test]
    public async Task Ingredients_as_one_string_are_split_at_its_line_breaks()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            """{"@type":"Recipe","name":"Toast","recipeIngredient":"2 slices bread\n1 tbsp butter"}"""
        );

        await Assert
            .That(recipe!.Ingredients)
            .IsEquivalentTo(["2 slices bread", "1 tbsp butter"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_legacy_ingredients_property_is_read_when_there_is_no_recipeIngredient()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            """{"@type":"Recipe","name":"Toast","ingredients":["bread","butter"]}"""
        );

        await Assert
            .That(recipe!.Ingredients)
            .IsEquivalentTo(["bread", "butter"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task A_blank_ingredient_or_step_is_dropped_and_the_others_are_not_reordered_or_merged()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            """
            {"@type":"Recipe","name":"Toast",
             "recipeIngredient":["bread","  ","<br>","butter","bread"],
             "recipeInstructions":["Slice.","",{"@type":"HowToStep","text":" "},"Slice."]}
            """
        );

        await Assert
            .That(recipe!.Ingredients)
            .IsEquivalentTo(["bread", "butter", "bread"], CollectionOrdering.Matching);
        await Assert
            .That(recipe.Steps)
            .IsEquivalentTo(["Slice.", "Slice."], CollectionOrdering.Matching);
    }

    [Test]
    [Arguments("""{"@type":"Recipe","name":"Toast","recipeIngredient":["bread"]}""")]
    [Arguments(
        """{"@type":"https://schema.org/Recipe","name":"Toast","recipeIngredient":["bread"]}"""
    )]
    [Arguments(
        """{"@type":"http://schema.org/Recipe","name":"Toast","recipeIngredient":["bread"]}"""
    )]
    [Arguments(
        """[{"@type":"WebPage"},{"@type":"Recipe","name":"Toast","recipeIngredient":["bread"]}]"""
    )]
    [Arguments(
        """{"@graph":[{"@type":"WebPage"},{"@type":["Recipe","Article"],"name":"Toast","recipeIngredient":["bread"]}]}"""
    )]
    [Arguments(
        """{"@type":"WebPage","mainEntity":{"@type":"Recipe","name":"Toast","recipeIngredient":["bread"]}}"""
    )]
    [Arguments(
        """{"@type":"WebPage","mainEntityOfPage":{"@type":"Recipe","name":"Toast","recipeIngredient":["bread"]}}"""
    )]
    public async Task A_recipe_is_found_however_its_type_and_place_are_written(string json)
    {
        var recipe = RecipePageReading.ReadJsonLd(json);

        await Assert.That(recipe!.Title).IsEqualTo("Toast");
        await Assert
            .That(recipe.Ingredients)
            .IsEquivalentTo(["bread"], CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_first_recipe_on_the_page_wins()
    {
        var recipe = RecipePageReading.ReadHtml(
            """
            <script type="application/ld+json">{"@type":"Recipe","name":"First","recipeIngredient":["a"]}</script>
            <script type="application/ld+json">{"@type":"Recipe","name":"Second","recipeIngredient":["b"]}</script>
            """
        );

        await Assert.That(recipe!.Title).IsEqualTo("First");
    }

    [Test]
    [Arguments("\"images/stew.jpg\"", "https://example.com/recipes/images/stew.jpg")]
    [Arguments("\"/images/stew.jpg\"", "https://example.com/images/stew.jpg")]
    [Arguments("\"//cdn.example.net/stew.jpg\"", "https://cdn.example.net/stew.jpg")]
    [Arguments(
        "{\"@type\":\"ImageObject\",\"contentUrl\":\"/c.jpg\"}",
        "https://example.com/c.jpg"
    )]
    [Arguments("[{\"@type\":\"ImageObject\"},\"/second.jpg\"]", "https://example.com/second.jpg")]
    [Arguments("\"https://CDN.example.net/A b.jpg?x=1\"", "https://CDN.example.net/A b.jpg?x=1")]
    public async Task The_image_is_made_absolute_against_the_page_and_an_absolute_one_is_left_alone(
        string image,
        string expected
    )
    {
        var recipe = RecipePageReading.ReadJsonLd(
            $$"""{"@type":"Recipe","name":"Toast","image":{{image}}}"""
        );

        await Assert.That(recipe!.ImageUrl).IsEqualTo(expected);
    }

    [Test]
    [Arguments("PT15M", 15)]
    [Arguments("PT1H30M", 90)]
    [Arguments("P1DT2H", 26 * 60)]
    [Arguments("pt45m", 45)]
    [Arguments("PT0.5H", 30)]
    public async Task A_duration_is_read_as_a_time_span(string duration, int minutes)
    {
        var recipe = RecipePageReading.ReadJsonLd(
            $$"""{"@type":"Recipe","name":"Toast","totalTime":"{{duration}}"}"""
        );

        await Assert.That(recipe!.TotalTime).IsEqualTo(TimeSpan.FromMinutes(minutes));
    }

    [Test]
    [Arguments("30 minutes")]
    [Arguments("")]
    [Arguments("PT")]
    [Arguments("P")]
    [Arguments("PT99999999999999999999M")]
    public async Task A_duration_that_cannot_be_read_is_absent(string duration)
    {
        var recipe = RecipePageReading.ReadJsonLd(
            $$"""{"@type":"Recipe","name":"Toast","prepTime":"{{duration}}"}"""
        );

        await Assert.That(recipe!.PrepTime).IsNull();
    }

    [Test]
    public async Task The_most_descriptive_yield_is_kept()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            """{"@type":"Recipe","name":"Toast","recipeYield":["4","4 servings",4]}"""
        );

        await Assert.That(recipe!.Yield).IsEqualTo("4 servings");
    }

    [Test]
    public async Task A_numeric_yield_is_kept_as_its_text()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            """{"@type":"Recipe","name":"Toast","recipeYield":12}"""
        );

        await Assert.That(recipe!.Yield).IsEqualTo("12");
    }

    [Test]
    [Arguments("\"Marta Holloway\"")]
    [Arguments("{\"@type\":\"Organization\",\"name\":\"Marta Holloway\"}")]
    [Arguments("[{\"@type\":\"Person\",\"name\":\"Marta Holloway\"},\"Someone Else\"]")]
    public async Task An_author_is_a_name_a_person_an_organization_or_the_first_of_a_list(
        string author
    )
    {
        var recipe = RecipePageReading.ReadJsonLd(
            $$"""{"@type":"Recipe","name":"Toast","author":{{author}}}"""
        );

        await Assert.That(recipe!.Author).IsEqualTo("Marta Holloway");
    }

    [Test]
    public async Task Text_is_cleaned_of_entities_tags_and_extra_space_and_never_reworded()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            """
            {"@type":"Recipe","name":"  Mac &amp;amp; <i>Cheese</i> ",
             "recipeIngredient":["1&nbsp;cup   &quot;sharp&quot; cheddar &#8211; grated","2 &lt; 3 eggs"]}
            """
        );

        await Assert.That(recipe!.Title).IsEqualTo("Mac & Cheese");
        await Assert
            .That(recipe.Ingredients)
            .IsEquivalentTo(
                ["1 cup \"sharp\" cheddar – grated", "2 < 3 eggs"],
                CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task A_recipe_with_no_name_ingredient_or_step_is_not_a_recipe()
    {
        var recipe = RecipePageReading.ReadJsonLd(
            """{"@type":"Recipe","image":"https://example.com/a.jpg","author":"Someone"}"""
        );

        await Assert.That(recipe).IsNull();
    }

    [Test]
    public async Task A_later_recipe_is_used_when_the_first_has_nothing_in_it()
    {
        var recipe = RecipePageReading.ReadHtml(
            """
            <script type="application/ld+json">{"@type":"Recipe","image":"https://example.com/a.jpg"}</script>
            <script type="application/ld+json">{"@type":"Recipe","name":"Toast"}</script>
            """
        );

        await Assert.That(recipe!.Title).IsEqualTo("Toast");
    }

    [Test]
    public async Task A_recipe_with_only_a_title_is_still_read_and_scores_poorly()
    {
        var recipe = RecipePageReading.ReadJsonLd("""{"@type":"Recipe","name":"Toast"}""");

        await Assert.That(recipe!.Title).IsEqualTo("Toast");
        await Assert.That(recipe.Ingredients).IsEmpty();
        await Assert.That(recipe.StepSections).IsEmpty();
        await Assert.That(CompletenessScore.Assess(recipe).IsGoodEnough).IsFalse();
    }
}
