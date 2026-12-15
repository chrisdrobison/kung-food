using KungFood.Domain.Foods;

namespace KungFood.PlannerModelEvaluation;

/// <summary>An invented food catalogue and recipe library for the solver. Nothing here is copied from a real source.</summary>
public static class InventedLibrary
{
    private static readonly (string Name, FoodCategory Category)[] FoodData =
    [
        ("chicken", FoodCategory.Poultry),
        ("turkey", FoodCategory.Poultry),
        ("beef", FoodCategory.Meat),
        ("pork", FoodCategory.Meat),
        ("lamb", FoodCategory.Meat),
        ("salmon", FoodCategory.Seafood),
        ("shrimp", FoodCategory.Seafood),
        ("cod", FoodCategory.Seafood),
        ("lentils", FoodCategory.Legume),
        ("chickpeas", FoodCategory.Legume),
        ("black beans", FoodCategory.Legume),
        ("egg", FoodCategory.Egg),
        ("spinach", FoodCategory.Vegetable),
        ("carrot", FoodCategory.Vegetable),
        ("zucchini", FoodCategory.Vegetable),
        ("broccoli", FoodCategory.Vegetable),
        ("cabbage", FoodCategory.Vegetable),
        ("tomato", FoodCategory.Vegetable),
        ("bell pepper", FoodCategory.Vegetable),
        ("onion", FoodCategory.Vegetable),
        ("potato", FoodCategory.Vegetable),
        ("mushroom", FoodCategory.Vegetable),
        ("cauliflower", FoodCategory.Vegetable),
        ("kale", FoodCategory.Vegetable),
        ("sweet potato", FoodCategory.Vegetable),
        ("cucumber", FoodCategory.Vegetable),
        ("basil", FoodCategory.Herb),
        ("cilantro", FoodCategory.Herb),
        ("parsley", FoodCategory.Herb),
        ("dill", FoodCategory.Herb),
        ("mint", FoodCategory.Herb),
        ("lemon", FoodCategory.Fruit),
        ("lime", FoodCategory.Fruit),
        ("apple", FoodCategory.Fruit),
        ("mango", FoodCategory.Fruit),
        ("yogurt", FoodCategory.Dairy),
        ("feta", FoodCategory.Dairy),
        ("cheddar", FoodCategory.Dairy),
        ("cream", FoodCategory.Dairy),
        ("rice", FoodCategory.Grain),
        ("pasta", FoodCategory.Pasta),
        ("tortilla", FoodCategory.Bread),
        ("flour", FoodCategory.BakingStaple),
        ("olive oil", FoodCategory.OilOrFat),
        ("soy sauce", FoodCategory.Condiment),
        ("coconut milk", FoodCategory.Condiment),
        ("cumin", FoodCategory.Spice),
        ("peanuts", FoodCategory.NutOrSeed),
    ];

    private static readonly (string Title, int? Minutes, string Foods)[] RecipeData =
    [
        ("Lemon chicken with rice", 40, "chicken,lemon,rice,parsley,onion"),
        ("Chicken and spinach curry", 35, "chicken,spinach,onion,coconut milk,cumin,rice"),
        ("Sheet-pan chicken and carrots", 45, "chicken,carrot,potato,olive oil"),
        ("Turkey and kale soup", 50, "turkey,kale,carrot,onion"),
        ("Black bean tacos", 25, "black beans,tortilla,cilantro,lime,cheddar,tomato"),
        ("Lentil and spinach stew", 40, "lentils,spinach,onion,carrot,cumin"),
        ("Chickpea and tomato bake", 35, "chickpeas,tomato,feta,basil"),
        ("Beef and broccoli stir-fry", 25, "beef,broccoli,soy sauce,rice,onion"),
        ("Slow-cooked beef chili", 180, "beef,black beans,tomato,onion,bell pepper,cumin"),
        ("Pork and apple skillet", 35, "pork,apple,onion,potato"),
        ("Lamb and mint meatballs", 45, "lamb,mint,yogurt,parsley,onion"),
        ("Salmon with dill potatoes", 30, "salmon,dill,potato,lemon"),
        ("Shrimp and zucchini pasta", 25, "shrimp,zucchini,pasta,basil,lemon"),
        ("Baked cod with tomatoes", 30, "cod,tomato,basil,olive oil"),
        ("Cod tacos with lime slaw", 30, "cod,tortilla,cabbage,lime,cilantro"),
        ("Mushroom and spinach omelette", 15, "egg,mushroom,spinach,cheddar"),
        ("Egg fried rice", 20, "egg,rice,carrot,soy sauce,onion"),
        ("Tomato basil pasta", 20, "pasta,tomato,basil,olive oil"),
        ("Creamy mushroom pasta", 30, "pasta,mushroom,cream,parsley"),
        ("Roasted cauliflower salad", 40, "cauliflower,feta,parsley,lemon,chickpeas"),
        ("Kale and apple salad", 15, "kale,apple,cheddar,lemon"),
        ("Sweet potato and black bean bowls", 40, "sweet potato,black beans,cilantro,lime,yogurt"),
        ("Zucchini fritters", null, "zucchini,egg,feta,dill,flour"),
        ("Pork fried noodles", 25, "pork,cabbage,carrot,soy sauce,pasta"),
        ("Chicken noodle soup", 55, "chicken,carrot,onion,pasta,parsley"),
        ("Tomato soup with cheddar toast", 35, "tomato,onion,cheddar,cream"),
        ("Broccoli cheddar soup", 40, "broccoli,cheddar,onion,cream"),
        ("Lentil soup", 45, "lentils,carrot,onion,cumin,lemon"),
        ("Turkey burgers with slaw", 30, "turkey,cabbage,carrot,yogurt"),
        ("Shrimp fajitas", 25, "shrimp,bell pepper,onion,tortilla,lime"),
        ("Beef and potato hash", 35, "beef,potato,onion,egg"),
        ("Salmon rice bowls", 25, "salmon,rice,cucumber,soy sauce,lime"),
        ("Mango chicken salad", null, "chicken,mango,cilantro,lime,kale"),
        ("Pasta with chickpeas and kale", 30, "pasta,chickpeas,kale,lemon"),
        ("Spinach and feta pie", 60, "spinach,feta,egg,flour,dill"),
        ("Stuffed bell peppers", 55, "bell pepper,rice,beef,tomato,cheddar"),
        ("Lamb and chickpea tagine", 90, "lamb,chickpeas,carrot,onion,cumin,cilantro"),
        ("Pork and cabbage dumplings", 60, "pork,cabbage,flour,soy sauce"),
        ("Coconut shrimp curry", 30, "shrimp,coconut milk,bell pepper,cilantro,rice"),
        ("Veggie quesadillas", 20, "bell pepper,cheddar,tortilla,mushroom"),
        ("Potato and egg skillet", 25, "potato,egg,onion,parsley"),
        ("Cod chowder", 45, "cod,potato,cream,onion,dill"),
        ("Peanut noodle bowls", 25, "pasta,peanuts,carrot,cabbage,lime"),
        ("Chicken and kale wraps", 20, "chicken,tortilla,kale,cheddar"),
        ("Yogurt chicken skewers", 40, "chicken,yogurt,lemon,mint"),
        ("Beef and mushroom stroganoff", 40, "beef,mushroom,cream,pasta,parsley"),
        ("Lime black bean soup", 40, "black beans,lime,cilantro,onion,cumin"),
    ];

    public static IReadOnlyList<Food> Foods { get; } =
    [
        .. FoodData.Select(f => new Food(
            f.Name.Replace(' ', '-'),
            f.Name,
            [],
            f.Category,
            FoodAisle.Produce
        )),
    ];

    public static IReadOnlyList<InventedRecipe> Recipes { get; } =
    [
        .. RecipeData.Select(
            (r, i) =>
                new InventedRecipe(
                    new Guid(i + 1, 0, 0, [0, 0, 0, 0, 0, 0, 0, 1]),
                    r.Title,
                    r.Minutes,
                    r.Foods.Split(',')
                )
        ),
    ];
}
