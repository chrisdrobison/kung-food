namespace KungFood.Web;

/// <summary>
/// The stable <c>type</c> URIs this API refuses under, and the title and status that go with each.
/// <c>doc/problems.md</c> is generated from them: run <c>./build.ps1 Generate-Problems</c> after a change.
/// </summary>
internal static class Problems
{
    internal const string ContentType = "application/problem+json";

    internal const string NoSuchHouseholdDetail =
        "There is no household with that id that you belong to.";

    internal static readonly Problem EmailInvalid = new(
        "urn:kungfood:problem:email-invalid",
        "That is not an email address",
        StatusCodes.Status400BadRequest,
        "The email is not an address."
    );

    internal static readonly Problem DisplayNameMissing = new(
        "urn:kungfood:problem:display-name-missing",
        "The display name is missing",
        StatusCodes.Status400BadRequest,
        "The display name is empty once trimmed."
    );

    internal static readonly Problem DisplayNameTooLong = new(
        "urn:kungfood:problem:display-name-too-long",
        "The display name is too long",
        StatusCodes.Status400BadRequest,
        "The display name is over 100 characters."
    );

    internal static readonly Problem EmailTaken = new(
        "urn:kungfood:problem:email-taken",
        "That email already has an account",
        StatusCodes.Status409Conflict,
        "An account already uses the email, whatever its case."
    );

    internal static readonly Problem NoSuchHousehold = new(
        "urn:kungfood:problem:no-such-household",
        "No such household",
        StatusCodes.Status404NotFound,
        "No household has that id, or the signed-in account is not a member of it. The two cases are the same response."
    );

    internal static readonly Problem HouseholdSuspended = new(
        "urn:kungfood:problem:household-suspended",
        "This household is suspended by the server's admin.",
        StatusCodes.Status403Forbidden,
        "An instance admin has suspended the household, and a member asked for something in it. Someone who is not a member gets no-such-household instead. Access tokens and OAuth connections for it are refused as an invalid token (401). Resuming the household lets its members in again."
    );

    internal static readonly Problem HouseholdNameMissing = new(
        "urn:kungfood:problem:household-name-missing",
        "The household's name is missing",
        StatusCodes.Status400BadRequest,
        "A household's name is empty once trimmed."
    );

    internal static readonly Problem HouseholdNameTooLong = new(
        "urn:kungfood:problem:household-name-too-long",
        "The household's name is too long",
        StatusCodes.Status400BadRequest,
        "A household's name is over 100 characters."
    );

    internal static readonly Problem EaterNameMissing = new(
        "urn:kungfood:problem:eater-name-missing",
        "The eater's name is missing",
        StatusCodes.Status400BadRequest,
        "An eater's name is empty once trimmed."
    );

    internal static readonly Problem EaterNameTooLong = new(
        "urn:kungfood:problem:eater-name-too-long",
        "The eater's name is too long",
        StatusCodes.Status400BadRequest,
        "An eater's name is over 100 characters."
    );

    internal static readonly Problem NoSuchEater = new(
        "urn:kungfood:problem:no-such-eater",
        "No such eater",
        StatusCodes.Status404NotFound,
        "The household has no eater with that id. Another household's eater is the same response."
    );

    internal static readonly Problem EaterIsAMember = new(
        "urn:kungfood:problem:eater-is-a-member",
        "The eater is a member",
        StatusCodes.Status409Conflict,
        "The change would rename a member to something other than their display name, or remove a member from the eaters."
    );

    internal static readonly Problem EaterFoodsInvalid = new(
        "urn:kungfood:problem:eater-foods-invalid",
        "The foods the eater does not eat are not valid",
        StatusCodes.Status400BadRequest,
        "The foods an eater does not eat (`PUT .../eaters/{eaterId}/foods`) hold more than 50 foods (`reason` `too-many`), a food twice (`food-repeated`, `food` is its id) or a food id the catalogue does not know (`unknown-food`, `food`). Nothing is saved. A missing or unknown `kind` is refused by the request reader as a malformed body (a plain 400, not this problem)."
    );

    internal static readonly Problem RecipeInvalid = new(
        "urn:kungfood:problem:recipe-invalid",
        "The recipe has a part that is missing or not valid",
        StatusCodes.Status400BadRequest,
        "A recipe part is missing, too long or not understood: no title, a blank ingredient or step, an unknown unit, a unit with no quantity, a quantity that is not a fraction of 0 or more over a denominator above 0, or a range (`quantityTo`) whose upper bound is below its lower bound or has no lower bound. An update also refuses a missing `version` (`version`), and an `id` that is not the recipe's own for that kind of part or is used twice in the request (`ingredientGroups[0].lines[1].id`). A step link is refused when its line is not one of the recipe, its `lineRef` names no line of the request, it names a line twice or not at all, or its span is outside the text, empty or overlaps another (`stepGroups[0].steps[1].links[0].lineId`). A line's `subRecipeId` is refused when it is not a recipe of the household, is the recipe being saved, or is a recipe that already uses it, directly or through other links (`ingredientGroups[0].lines[1].subRecipeId`); the `detail` then says so in a sentence for the line. The body carries a `field` member that names the part, such as `title` or `ingredientGroups[0].lines[1].unit`."
    );

    internal static readonly Problem NoSuchRecipe = new(
        "urn:kungfood:problem:no-such-recipe",
        "No such recipe",
        StatusCodes.Status404NotFound,
        "The household has no recipe with that id, whether reading, editing or deleting it, or adding it to a menu. Another household's recipe is the same response, and so is a recipe that was already deleted. For `shared-cookbooks` it is also a recipe that is not in the cookbook."
    );

    internal static readonly Problem RecipeScaleInvalid = new(
        "urn:kungfood:problem:recipe-scale-invalid",
        "That scale cannot be used",
        StatusCodes.Status400BadRequest,
        "The `scale` of `GET .../recipes/{recipeId}/print` is not an exact amount above 0 with a numerator and a denominator of at most 30 digits, such as `3/2`, `2` or `1.5`."
    );

    internal static readonly Problem NoSuchRecipeVersion = new(
        "urn:kungfood:problem:no-such-recipe-version",
        "No such recipe version",
        StatusCodes.Status404NotFound,
        "The recipe has no saved version with that number, for a comparison or a restore. A recipe saved before history was kept has none."
    );

    internal static readonly Problem RecipeSearchTooLong = new(
        "urn:kungfood:problem:recipe-search-too-long",
        "That search is too long",
        StatusCodes.Status400BadRequest,
        "The search text (`q` of `GET .../recipes`) is longer than 200 characters once trimmed (`RecipeRules.SearchMaxLength`). Nothing is searched. A blank `q` is not refused: it lists every recipe."
    );

    internal static readonly Problem RecipeCopiesTooMany = new(
        "urn:kungfood:problem:recipe-copies-too-many",
        "Too many recipes at once",
        StatusCodes.Status400BadRequest,
        "`GET .../recipes/copies` was asked for more than 50 different recipes (`RecipeRules.CopiesMax`). None are read."
    );

    internal static readonly Problem RecipeTagInvalid = new(
        "urn:kungfood:problem:recipe-tag-invalid",
        "A tag is not valid",
        StatusCodes.Status400BadRequest,
        "A tag of a recipe (`tags` of a create or an update) is empty after trimming, longer than 40 characters, holds a comma or a control character, repeats an earlier tag (the same once case and accents are ignored), or there are more than 20 tags. The body carries `field` (`tags` for too many, otherwise `tags[2]`) and `reason` (`too-long`, `too-many`, `has-comma`, `has-control-character`, `duplicate`). Nothing is saved."
    );

    internal static readonly Problem TagNameInvalid = new(
        "urn:kungfood:problem:tag-name-invalid",
        "The new tag name is not valid",
        StatusCodes.Status400BadRequest,
        "The new name of a tag (`to` of `POST .../recipes/tags/rename`), or a label of `POST .../cookbooks/{cookbookId}/tags/accepted`, is blank once trimmed (`reason` is `blank`), longer than 40 characters, or holds a comma or a control character (`too-long`, `has-comma`, `has-control-character`). Nothing is changed."
    );

    internal static readonly Problem NoSuchTag = new(
        "urn:kungfood:problem:no-such-tag",
        "No such tag",
        StatusCodes.Status404NotFound,
        "No recipe of the household has the tag to rename (`from` of `POST .../recipes/tags/rename`), ignoring case and accents. Another household's tag is the same response."
    );

    internal static readonly Problem RecipeTagFilterTooMany = new(
        "urn:kungfood:problem:recipe-tag-filter-too-many",
        "That list is filtered by too many tags",
        StatusCodes.Status400BadRequest,
        "The list asks for more than 10 tags (repeated `tag` of `GET .../recipes`). Nothing is listed."
    );

    internal static readonly Problem NoSuchCookbook = new(
        "urn:kungfood:problem:no-such-cookbook",
        "No such cookbook",
        StatusCodes.Status404NotFound,
        "The household has no cookbook with that id, whether reading, changing, deleting or ordering it, adding or removing a recipe or a section, or filtering the recipe list by it (`cookbook` of `GET .../recipes`), or making, listing or reading shares of it. Another household's cookbook is the same response. For `shared-cookbooks` it is a cookbook that is not shared with the household."
    );

    internal static readonly Problem CookbookShareNotUsable = new(
        "urn:kungfood:problem:cookbook-share-not-usable",
        "The cookbook link cannot be used",
        StatusCodes.Status404NotFound,
        "The token of a cookbook link to accept is unknown, expired, already used by another household or withdrawn, or is not shaped like a token. All of these give this one response."
    );

    internal static readonly Problem CookbookAlreadyYours = new(
        "urn:kungfood:problem:cookbook-already-yours",
        "The cookbook is already the household's own",
        StatusCodes.Status409Conflict,
        "A member of the household that has a cookbook tried to accept a link to it. The link is not used up."
    );

    internal static readonly Problem NoSuchCookbookShare = new(
        "urn:kungfood:problem:no-such-cookbook-share",
        "No such cookbook share",
        StatusCodes.Status404NotFound,
        "The cookbook has no household that reads it and no link with that id, when stopping a share. Another household's share is the same response."
    );

    internal static readonly Problem CookbookReadOnly = new(
        "urn:kungfood:problem:cookbook-read-only",
        "The cookbook is read-only for this household",
        StatusCodes.Status403Forbidden,
        "A household that may read a shared cookbook, and not edit it, tried to change a recipe in it, its order, or take a recipe out. Nothing changed. Raised only after the cookbook and recipe are found, so a household that has no right to them is told they do not exist."
    );

    internal static readonly Problem CommentsNotAllowed = new(
        "urn:kungfood:problem:comments-not-allowed",
        "The household may not comment on this cookbook",
        StatusCodes.Status403Forbidden,
        "A household that reads a shared cookbook as `Viewer` tried to comment on one of its recipes. Nothing was saved. Raised only after the cookbook and recipe are found, so a household that has no right to them is told they do not exist."
    );

    internal static readonly Problem CommentNotYours = new(
        "urn:kungfood:problem:comment-not-yours",
        "The comment is not the caller's to delete",
        StatusCodes.Status403Forbidden,
        "A member of a household that reads a shared cookbook tried to delete a comment someone else wrote. Only the writer may, from the reading household. Nothing changed."
    );

    internal static readonly Problem NoSuchComment = new(
        "urn:kungfood:problem:no-such-comment",
        "No such comment",
        StatusCodes.Status404NotFound,
        "The recipe has no comment with that id in that cookbook. A comment of another recipe or cookbook, or of another household, is the same response."
    );

    internal static readonly Problem CommentInvalid = new(
        "urn:kungfood:problem:comment-invalid",
        "The comment is not valid",
        StatusCodes.Status400BadRequest,
        "A comment is blank once trimmed (`reason` is `blank`) or over 1000 characters once trimmed, a line break counting as one (`too-long`). Nothing is saved."
    );

    internal static readonly Problem CookbookNameInvalid = new(
        "urn:kungfood:problem:cookbook-name-invalid",
        "The cookbook's name is not valid",
        StatusCodes.Status400BadRequest,
        "A cookbook's name is blank once trimmed (`reason` is `blank`) or over 80 characters once whitespace runs are made one space (`too-long`). Nothing is changed."
    );

    internal static readonly Problem CookbookNameTaken = new(
        "urn:kungfood:problem:cookbook-name-taken",
        "Another cookbook has that name",
        StatusCodes.Status409Conflict,
        "Another cookbook of the household has the same name, ignoring case and accents. Nothing is changed."
    );

    internal static readonly Problem CookbookDescriptionTooLong = new(
        "urn:kungfood:problem:cookbook-description-too-long",
        "The cookbook's description is too long",
        StatusCodes.Status400BadRequest,
        "A cookbook's description is over 500 characters once trimmed. Nothing is changed."
    );

    internal static readonly Problem CookbookOrderMismatch = new(
        "urn:kungfood:problem:cookbook-order-mismatch",
        "That order is not the cookbook's recipes and sections",
        StatusCodes.Status409Conflict,
        "The order sent to `PUT .../cookbooks/{cookbookId}/order`, or to `PUT .../shared-cookbooks/{cookbookId}/order`, is not exactly the recipes and sections the cookbook holds now, each once: one is missing, extra, unknown or repeated. Nothing is changed; read the cookbook again."
    );

    internal static readonly Problem CookbookSectionsMismatch = new(
        "urn:kungfood:problem:cookbook-sections-mismatch",
        "Those sections no longer fit the cookbook",
        StatusCodes.Status409Conflict,
        "The sections sent to `POST .../cookbooks/{cookbookId}/sections/accepted` are none, hold no recipe, name a recipe that is not in the cookbook, is in a section now or is named twice, or name a section the cookbook does not have or one twice. Nothing is changed; read the cookbook again."
    );

    internal static readonly Problem CookbookTagsMismatch = new(
        "urn:kungfood:problem:cookbook-tags-mismatch",
        "Those tags no longer fit the cookbook",
        StatusCodes.Status409Conflict,
        "The tags sent to `POST .../cookbooks/{cookbookId}/tags/accepted` are none, hold no recipe, name a recipe that is not in the cookbook or name one twice in a tag, or a recipe would have over 20 tags. Nothing is changed before the check; if a recipe reaches 20 tags while the others are saved, the ones already saved stay and asking again finishes. Read the cookbook again."
    );

    internal static readonly Problem CookbookDuplicatesMismatch = new(
        "urn:kungfood:problem:cookbook-duplicates-mismatch",
        "Those recipes no longer fit the cookbook",
        StatusCodes.Status409Conflict,
        "The recipes sent to `PUT .../cookbooks/{cookbookId}/duplicates/different` are not 2 to 50 recipes of the cookbook, each once. Nothing is changed; read the cookbook again."
    );

    internal static readonly Problem NoSuchCookbookSection = new(
        "urn:kungfood:problem:no-such-cookbook-section",
        "No such cookbook section",
        StatusCodes.Status404NotFound,
        "The cookbook has no section with that id, whether renaming or removing it. A section of another cookbook is the same response."
    );

    internal static readonly Problem CookbookSectionNameInvalid = new(
        "urn:kungfood:problem:cookbook-section-name-invalid",
        "That is not a name for a section",
        StatusCodes.Status400BadRequest,
        "A section's name is blank once trimmed (`reason` is `blank`), or over 80 characters (`reason` is `too-long`)."
    );

    internal static readonly Problem CookbookSectionNameTaken = new(
        "urn:kungfood:problem:cookbook-section-name-taken",
        "The cookbook already has a section of that name",
        StatusCodes.Status409Conflict,
        "Making a section, or renaming one, to a name another section of the cookbook has, ignoring case and accents. Renaming a section to its own name in another case is allowed. Another cookbook may have a section of that name."
    );

    internal static readonly Problem CookbookSectionsFull = new(
        "urn:kungfood:problem:cookbook-sections-full",
        "The cookbook has as many sections as it may",
        StatusCodes.Status409Conflict,
        "Making a section in a cookbook that already has 50 (`CookbookRules.MaxSections`). Nothing is changed."
    );

    internal static readonly Problem CookbookFull = new(
        "urn:kungfood:problem:cookbook-full",
        "The cookbook holds as many recipes as it may",
        StatusCodes.Status409Conflict,
        "Adding a recipe to a cookbook that already holds 500 (`CookbookRules.MaxRecipes`). Nothing is changed."
    );

    internal static readonly Problem NoSuchCookLogEntry = new(
        "urn:kungfood:problem:no-such-cook-log-entry",
        "No such cook log entry",
        StatusCodes.Status404NotFound,
        "The recipe has no cook log entry with that id, when changing or deleting one. An entry of another recipe or household is the same response. A recipe the household does not have is `no-such-recipe`."
    );

    internal static readonly Problem CookLogDateInvalid = new(
        "urn:kungfood:problem:cook-log-date-invalid",
        "The date cooked is not valid",
        StatusCodes.Status400BadRequest,
        "The date cooked of a cook log entry is missing (`reason` is `missing`), more than a day after the server's UTC date (`future`, the day of grace is for time zones east of the server) or before 1900-01-01 (`too-old`). Nothing is saved."
    );

    internal static readonly Problem CookLogScaleInvalid = new(
        "urn:kungfood:problem:cook-log-scale-invalid",
        "The scale is not valid",
        StatusCodes.Status400BadRequest,
        "The scale of a cook log entry is not an exact fraction above 0 with a numerator and a denominator of at most 1,000,000, or only one part was sent. Omitting the scale means 1. Nothing is saved."
    );

    internal static readonly Problem CookLogNoteTooLong = new(
        "urn:kungfood:problem:cook-log-note-too-long",
        "A note is too long",
        StatusCodes.Status400BadRequest,
        "The note of a cook log entry is over 1000 characters, or the note of a verdict is over 200, once trimmed. Nothing is saved."
    );

    internal static readonly Problem CookLogVerdictInvalid = new(
        "urn:kungfood:problem:cook-log-verdict-invalid",
        "A verdict is not valid",
        StatusCodes.Status400BadRequest,
        "A verdict names an eater who is not in the household and holds no verdict on the entry being changed (`reason` is `unknown-eater`), or two verdicts name the same eater (`repeated-eater`). Nothing is saved."
    );

    internal static readonly Problem NoSuchShoppingItem = new(
        "urn:kungfood:problem:no-such-shopping-item",
        "No such shopping list item",
        StatusCodes.Status404NotFound,
        "The household's shopping list has no item with that id, when checking, deleting or changing the amount of one. An item of another household is the same response."
    );

    internal static readonly Problem RecipeNotOnShoppingList = new(
        "urn:kungfood:problem:recipe-not-on-shopping-list",
        "That recipe is not on the shopping list",
        StatusCodes.Status404NotFound,
        "`DELETE .../shopping-list/recipes/{recipeId}` named a recipe that has no contribution on the household's list. Nothing changed. Another household's list is the same response."
    );

    internal static readonly Problem ShoppingScaleInvalid = new(
        "urn:kungfood:problem:shopping-scale-invalid",
        "The scale is not valid",
        StatusCodes.Status400BadRequest,
        "The scale of a recipe to put on the shopping list is not an exact fraction above 0 with a numerator and a denominator of at most 1,000,000, or only one part was given. Nothing is added."
    );

    internal static readonly Problem ShoppingTextInvalid = new(
        "urn:kungfood:problem:shopping-text-invalid",
        "The text of the item is not valid",
        StatusCodes.Status400BadRequest,
        "The text of an item to add by hand is missing or blank (`reason` is `missing`) or over 1000 characters once trimmed (`too-long`). Nothing is added."
    );

    internal static readonly Problem ShoppingAmountInvalid = new(
        "urn:kungfood:problem:shopping-amount-invalid",
        "The amount is not valid",
        StatusCodes.Status400BadRequest,
        "An amount set on a shopping item is not an exact fraction above 0 with a numerator and a denominator of at most 1,000,000,000, the unit is not one we know, the top of a range is below its start, or a unit or a top came without an amount. Nothing changes."
    );

    internal static readonly Problem ShoppingItemIdInvalid = new(
        "urn:kungfood:problem:shopping-item-id-invalid",
        "The id of the item is not valid",
        StatusCodes.Status400BadRequest,
        "The `id` given with an item to add by hand is not a non-empty GUID. Nothing is added."
    );

    internal static readonly Problem NoSuchFood = new(
        "urn:kungfood:problem:no-such-food",
        "No such food",
        StatusCodes.Status404NotFound,
        "The catalogue has no food with that id."
    );

    internal static readonly Problem HouseholdWeightInvalid = new(
        "urn:kungfood:problem:household-weight-invalid",
        "The weight is not valid",
        StatusCodes.Status400BadRequest,
        "The measure is not a cup, tablespoon, teaspoon, fluid ounce, size or piece we know, the preparation is not one we know, or the grams are not a plain decimal with at most one decimal place. Nothing is changed."
    );

    internal static readonly Problem HouseholdWeightOutOfRange = new(
        "urn:kungfood:problem:household-weight-out-of-range",
        "That weight is not plausible",
        StatusCodes.Status400BadRequest,
        "A volume weighs less than 0.1 or more than 2.0 g per mL, or a count weighs 0 or more than 5000 g. Nothing is changed."
    );

    internal static readonly Problem PantryNameInvalid = new(
        "urn:kungfood:problem:pantry-name-invalid",
        "The name of the location is not valid",
        StatusCodes.Status400BadRequest,
        "The name of a pantry location to add or rename to is missing or blank (`reason` is `missing`) or over 40 characters once trimmed (`too-long`). Nothing is changed."
    );

    internal static readonly Problem PantryNameTaken = new(
        "urn:kungfood:problem:pantry-name-taken",
        "That location name is taken",
        StatusCodes.Status409Conflict,
        "Another location of the household's pantry has that name, ignoring case. Nothing is changed."
    );

    internal static readonly Problem NoSuchPantryLocation = new(
        "urn:kungfood:problem:no-such-pantry-location",
        "No such pantry location",
        StatusCodes.Status404NotFound,
        "The household's pantry has no location with that id. A location of another household is the same response."
    );

    internal static readonly Problem NoSuchPantryStock = new(
        "urn:kungfood:problem:no-such-pantry-stock",
        "No such pantry stock",
        StatusCodes.Status404NotFound,
        "The household's pantry has no stock with that id. A stock of another household is the same response."
    );

    internal static readonly Problem PantryFoodUnknown = new(
        "urn:kungfood:problem:pantry-food-unknown",
        "The catalogue has no such food",
        StatusCodes.Status400BadRequest,
        "The catalogue has no food with the `foodId` given to put in a pantry location or to link an own item to. Nothing is changed."
    );

    internal static readonly Problem PantryItemNameInvalid = new(
        "urn:kungfood:problem:pantry-item-name-invalid",
        "The name of the pantry item is not valid",
        StatusCodes.Status400BadRequest,
        "What to put in a pantry location is named by both a `foodId` and a `name`, or by neither, or its `name` is blank, has no letter or digit or is over 100 characters once trimmed and runs of spaces made one. Words in parentheses do not count. Nothing is added."
    );

    internal static readonly Problem PantryFoodAlreadyStocked = new(
        "urn:kungfood:problem:pantry-food-already-stocked",
        "That food is already in the location",
        StatusCodes.Status409Conflict,
        "The location already holds stock of that food; change its state or amount instead. Nothing is added."
    );

    internal static readonly Problem PantryAmountInvalid = new(
        "urn:kungfood:problem:pantry-amount-invalid",
        "The amount is not valid",
        StatusCodes.Status400BadRequest,
        "The amount of a stock is not an exact fraction above 0 with a numerator and a denominator of at most 1,000,000,000, only one part was given, or its unit is not one we know. Nothing is changed."
    );

    internal static readonly Problem PantryUseByInvalid = new(
        "urn:kungfood:problem:pantry-use-by-invalid",
        "The use-by date is not valid",
        StatusCodes.Status400BadRequest,
        "The use-by date of a stock is before 2000-01-01 or after 2100-12-31, or the stock is out and has no date to set. Nothing is changed."
    );

    internal static readonly Problem PantryOrderInvalid = new(
        "urn:kungfood:problem:pantry-order-invalid",
        "The order of the locations is not valid",
        StatusCodes.Status400BadRequest,
        "The ids given to put the pantry's locations in order do not name each location of the household exactly once. Nothing is changed."
    );

    internal static readonly Problem PantryEntriesInvalid = new(
        "urn:kungfood:problem:pantry-entries-invalid",
        "The foods to put in the pantry are not valid",
        StatusCodes.Status400BadRequest,
        "The entries of a request to put foods in the pantry are fewer than 1 or more than 100, or name a food more than once for the same location. Nothing is changed."
    );

    internal static readonly Problem PantryPhotosInvalid = new(
        "urn:kungfood:problem:pantry-photos-invalid",
        "The photos are not valid",
        StatusCodes.Status400BadRequest,
        "The photos of a shelf (`POST .../pantry/photos`, parts `files`) are fewer than 1 or more than 3, or one is empty, is not a JPEG, PNG or HEIC photo judged from its bytes, or cannot be read. The model was not asked and nothing is stored."
    );

    internal static readonly Problem PantryPhotoTooLarge = new(
        "urn:kungfood:problem:pantry-photo-too-large",
        "A photo is too large",
        StatusCodes.Status413PayloadTooLarge,
        "A photo of a shelf is larger than 20 MB (`PantryPhotoReading.MaxPhotoBytes`), or the request body is larger than three such photos plus a little for the multipart framing. The model was not asked and nothing is stored."
    );

    internal static readonly Problem PantryBarcodeInvalid = new(
        "urn:kungfood:problem:pantry-barcode-invalid",
        "The barcode is not valid",
        StatusCodes.Status400BadRequest,
        "A barcode (`GET .../pantry/barcodes/{code}`, or the `barcode` of an entry of `POST .../pantry/stock`) is not 8, 12 or 13 digits with a GS1 check digit that holds. Nothing is looked up and nothing is changed."
    );

    internal static readonly Problem BarcodeLookupUnavailable = new(
        "urn:kungfood:problem:barcode-lookup-unavailable",
        "Open Food Facts could not be reached",
        StatusCodes.Status503ServiceUnavailable,
        "Open Food Facts did not answer a barcode lookup within 5 seconds, answered an error, or answered what cannot be read, and the household had not confirmed the barcode before. Nothing is changed; the member can choose the food themselves."
    );

    internal static readonly Problem WeekInvalid = new(
        "urn:kungfood:problem:week-invalid",
        "The week is not valid",
        StatusCodes.Status400BadRequest,
        "The week in `.../week-plans/{monday}`, or the `week` of a `plannedMeal` on a recorded cook, is not a Monday (`reason` is `not-monday`), or is before 1900-01-01 or after 2999-12-27 (`out-of-range`). A date that cannot be read as `yyyy-MM-dd` is refused by the framework before this. Nothing is read or changed."
    );

    internal static readonly Problem PlannedPlaceInvalid = new(
        "urn:kungfood:problem:planned-place-invalid",
        "The place for the meal is not valid",
        StatusCodes.Status400BadRequest,
        "A planned meal is put on a day that is not one of the seven days of its week (`reason` is `day-outside-week`), or moved to a position below 0 (`position-below-zero`). Nothing is changed."
    );

    internal static readonly Problem PlannedMealKindInvalid = new(
        "urn:kungfood:problem:planned-meal-kind-invalid",
        "The kind of meal is not valid",
        StatusCodes.Status400BadRequest,
        "A recipe meal has no `recipeId`, or an eating-out, leftovers or custom meal has one; `leftoversOf` is sent for another kind than leftovers, `sourceScale` without `leftoversOf`, or `title` for another kind than custom. Nothing is added."
    );

    internal static readonly Problem PlannedMealScaleInvalid = new(
        "urn:kungfood:problem:planned-meal-scale-invalid",
        "The scale is not valid",
        StatusCodes.Status400BadRequest,
        "The scale of a planned meal is not an exact fraction above 0 with a numerator and a denominator of at most 1,000,000, or only one part was given. Nothing is saved."
    );

    internal static readonly Problem PlannedMealNoteTooLong = new(
        "urn:kungfood:problem:planned-meal-note-too-long",
        "The note is too long",
        StatusCodes.Status400BadRequest,
        "The note of a planned meal is over 200 characters once trimmed. Nothing is saved."
    );

    internal static readonly Problem PlannedMealTitleInvalid = new(
        "urn:kungfood:problem:planned-meal-title-invalid",
        "The title is not valid",
        StatusCodes.Status400BadRequest,
        "The `title` of a custom meal is missing, blank or over 100 characters once trimmed and with inner white space collapsed. Nothing is added."
    );

    internal static readonly Problem PlannedMealEatersInvalid = new(
        "urn:kungfood:problem:planned-meal-eaters-invalid",
        "The eaters are not valid",
        StatusCodes.Status400BadRequest,
        "The eaters of a planned meal, of a pick being added from a proposal or of a night being proposed for are an empty list (`reason` is `empty`), name someone who is not in the household (`unknown`), or name someone twice (`repeated`). Leaving the eaters out means everyone and is not refused. Nothing is saved."
    );

    internal static readonly Problem PlanDayFull = new(
        "urn:kungfood:problem:plan-day-full",
        "The day is full",
        StatusCodes.Status409Conflict,
        "The day already holds 12 meals (`WeekPlanRules.MaxMealsPerDay`), when adding a meal or moving one there from another day. Nothing is changed."
    );

    internal static readonly Problem PlanHasAllergyConflict = new(
        "urn:kungfood:problem:plan-has-allergy-conflict",
        "A meal has a food someone is allergic to",
        StatusCodes.Status409Conflict,
        "Adding the recipes of a proposal (`POST .../proposal/accepted`) or committing a week plan over MCP named a recipe for a meal whose eaters include someone allergic to a food in its ingredient lines the catalogue recognises. `meals` lists every such pick with its `index` (from 0), `day`, `recipeId`, `title` and `conflicts` (`eaterId`, `eaterName`, `food`). Nothing is added. Adding or changing a meal by hand is not refused: the week shows the warning. Lines the catalogue does not recognise are not checked, so no answer promises a meal is safe."
    );

    internal static readonly Problem LeftoversSourceInvalid = new(
        "urn:kungfood:problem:leftovers-source-invalid",
        "The meal cannot have leftovers",
        StatusCodes.Status400BadRequest,
        "Leftovers were asked for of a meal that is not a recipe meal. Nothing is added. A source that is not in that week of the household is `no-such-planned-meal` instead."
    );

    internal static readonly Problem LeftoversBeforeSource = new(
        "urn:kungfood:problem:leftovers-before-source",
        "Leftovers must come after their meal",
        StatusCodes.Status409Conflict,
        "Adding or moving leftovers would put them on an earlier day than the meal they are of, or earlier in the same day (`reason` is `leftovers-before-source`), or moving a meal would put it after one of its leftovers (`source-after-leftovers`). Nothing is changed."
    );

    internal static readonly Problem NoSuchPlannedMeal = new(
        "urn:kungfood:problem:no-such-planned-meal",
        "No such planned meal",
        StatusCodes.Status404NotFound,
        "The household's plan for that week has no meal with that id, when changing, moving, removing, skipping or recording a cook against one. A week with no plan, a meal of another week and another household's meal are the same response, also when it is the source named for leftovers."
    );

    internal static readonly Problem PlannedMealNotRecipeMeal = new(
        "urn:kungfood:problem:planned-meal-not-a-recipe-meal",
        "Only a recipe meal can be recorded or skipped",
        StatusCodes.Status409Conflict,
        "A cook was recorded against a planned meal, or a planned meal was skipped or un-skipped, and the meal is not a recipe meal. Nothing is changed."
    );

    internal static readonly Problem PlannedMealOtherRecipe = new(
        "urn:kungfood:problem:planned-meal-other-recipe",
        "The planned meal is of another recipe",
        StatusCodes.Status409Conflict,
        "A cook was recorded against a planned meal (`plannedMeal` on `POST .../cook-log`) that is a meal of another recipe than the one in the address. Nothing is recorded."
    );

    internal static readonly Problem PlannedMealAlreadyRecorded = new(
        "urn:kungfood:problem:planned-meal-already-recorded",
        "The planned meal already has a cook log entry",
        StatusCodes.Status409Conflict,
        "A cook was recorded against a planned meal that already has a cook log entry, or a planned meal that has one was skipped. Nothing is changed; delete the entry first to record another."
    );

    internal static readonly Problem PlannedMealInTheFuture = new(
        "urn:kungfood:problem:planned-meal-in-the-future",
        "The planned meal is not yet due",
        StatusCodes.Status409Conflict,
        "A planned meal was skipped before its day, judged by the `today` the caller sent. Taking back a skip is never refused for this. Nothing is changed."
    );

    internal static readonly Problem NoRecipeMealsToShop = new(
        "urn:kungfood:problem:no-recipe-meals-to-shop",
        "No recipe meals to put on the shopping list",
        StatusCodes.Status400BadRequest,
        "Adding a week to the shopping list named no meal, or none of the meals named is a recipe meal whose recipe still exists (meals that are not recipe meals and deleted recipes are skipped). Nothing is changed. A meal id the week does not have is `no-such-planned-meal` instead, and nothing is added."
    );

    internal static readonly Problem ProposalDaysInvalid = new(
        "urn:kungfood:problem:proposal-days-invalid",
        "The days to propose meals for are not valid",
        StatusCodes.Status400BadRequest,
        "Asking for a proposal of meals (`POST .../week-plans/{monday}/proposal`) named no day, named a day twice, named a day that is not one of the week's seven, or named a day before the `today` the caller sent. Nothing is changed."
    );

    internal static readonly Problem ProposalWithoutTooLong = new(
        "urn:kungfood:problem:proposal-without-too-long",
        "Too many recipes to leave out",
        StatusCodes.Status400BadRequest,
        "The proposal request's `without` named more than 100 recipes. Nothing is changed."
    );

    internal static readonly Problem ProposalBudgetInvalid = new(
        "urn:kungfood:problem:proposal-budget-invalid",
        "The time limit is not valid",
        StatusCodes.Status400BadRequest,
        "A night of the proposal request (`POST .../week-plans/{monday}/proposal`) gave a time limit under 5 or over 600 minutes. Leaving it out means no limit. Nothing is changed."
    );

    internal static readonly Problem ProposalLeftoversInvalid = new(
        "urn:kungfood:problem:proposal-leftovers-invalid",
        "The number of leftovers nights is not valid",
        StatusCodes.Status400BadRequest,
        "The proposal request (`POST .../week-plans/{monday}/proposal`) asked for fewer than 0 leftovers nights or for as many as there are days, which leaves no night to cook on. Nothing is changed."
    );

    internal static readonly Problem ProposalPreferenceInvalid = new(
        "urn:kungfood:problem:proposal-preference-invalid",
        "A preference for the week is not valid",
        StatusCodes.Status400BadRequest,
        "The proposal request (`POST .../week-plans/{monday}/proposal`, or `propose_week_plan`) has more than 12 preferences, one whose fields do not fit its kind, a `nights` count outside 0 to 7 or a `max` under its `min`, a `day` that is not being proposed for or has a kept pick, a tag the household does not have or a food that is not in the catalogue. Nothing is changed."
    );

    internal static readonly Problem WishTextInvalid = new(
        "urn:kungfood:problem:wish-text-invalid",
        "The wishes are blank or too long",
        StatusCodes.Status400BadRequest,
        "The wishes request (`POST .../week-plans/{monday}/wishes`) has text that is blank or longer than 500 characters. The model was not asked and nothing is changed."
    );

    internal static readonly Problem LockedPickBreaksNightRules = new(
        "urn:kungfood:problem:locked-pick-breaks-night-rules",
        "A kept pick breaks the rules of its night",
        StatusCodes.Status409Conflict,
        "The proposal request (`POST .../week-plans/{monday}/proposal`) kept a pick (`locked`) whose recipe breaks a rule of that night as the night is now: an allergy or an avoided food of an eater of that night, more minutes than the night's limit, or a refusal at both of an eater's last two verdicts. `meals` lists each such pick with its `day`, `recipeId`, `title` and `faults` (`kind`, `eaterId`, `eaterName`, `food`, `minutes`, `limitMinutes`). Nothing is proposed: ask again without the pick or with the night changed. A kept pick naming a day not asked for or named twice is `proposal-days-invalid`, a recipe twice or already in the week is `proposal-picks-invalid`, and an unknown recipe is `no-such-recipe`."
    );

    internal static readonly Problem ProposalPicksInvalid = new(
        "urn:kungfood:problem:proposal-picks-invalid",
        "The recipes to add are not valid",
        StatusCodes.Status400BadRequest,
        "Adding the recipes of a proposal (`POST .../proposal/accepted`) named no pick, more than 100, or one recipe twice (leftovers of a recipe are not a second meal of it), or a proposal request kept one recipe twice or one the week already holds; `reason` is `empty`, `too-many` or `recipe-repeated`. A day outside the week is `planned-place-invalid`, a recipe the household lacks is `no-such-recipe` (404) and a day that would hold more than 12 meals is `plan-day-full` (409). Nothing is added."
    );

    internal static readonly Problem ArchiveInvalid = new(
        "urn:kungfood:problem:archive-invalid",
        "That is not an archive that can be brought in",
        StatusCodes.Status400BadRequest,
        "The file to bring in (`POST .../archive-restores`, part `file`) is missing, empty, not a zip or a damaged one, or not a Kung Food archive (no readable `manifest.json` of format version 1), or it breaks a guard of ADR 0043: more than 10,000 entries, an entry larger than 20 MB or the entries together larger than 256 MB once unpacked as declared, an entry name that is absolute, holds `..` or a backslash or a control character, or two entries of the layout with one name. The detail says which. Nothing is recorded or stored."
    );

    internal static readonly Problem ArchiveTooLarge = new(
        "urn:kungfood:problem:archive-too-large",
        "That archive is too large to bring in",
        StatusCodes.Status413PayloadTooLarge,
        "The file to bring in is larger than 100 MB (`ArchiveRules.UploadMaxBytes`), or the request body is larger than that plus a little for the multipart framing. Nothing is recorded or stored."
    );

    internal static readonly Problem NoSuchArchiveRestore = new(
        "urn:kungfood:problem:no-such-archive-restore",
        "No such archive",
        StatusCodes.Status404NotFound,
        "The household has no archive being brought in with that id. Another household's is the same response."
    );

    internal static readonly Problem RecipeChanged = new(
        "urn:kungfood:problem:recipe-changed",
        "The recipe changed since it was opened",
        StatusCodes.Status409Conflict,
        "An update to a recipe, or a restore of one of its versions, sent a `version` that is no longer the recipe's: someone else saved first. Nothing changed; read the recipe again and redo the edit. A rename of a tag, or tags accepted for a cookbook's recipes, met a recipe that kept changing: the recipes saved before it stay; ask again to finish."
    );

    internal static readonly Problem ImportUrlInvalid = new(
        "urn:kungfood:problem:import-url-invalid",
        "That is not an address that can be imported",
        StatusCodes.Status400BadRequest,
        "The address to import is missing, over 2048 characters, not absolute, not `http` or `https`, or carries a user name or password. Nothing is recorded. An address that is well formed but points somewhere the fetcher may not go is not refused here: the import is recorded and fails with the code `blockedAddress`."
    );

    internal static readonly Problem ImportTextInvalid = new(
        "urn:kungfood:problem:import-text-invalid",
        "That is not text that can be imported",
        StatusCodes.Status400BadRequest,
        "The pasted text to import is blank once trimmed or over 100,000 characters (`ImportRules.TextMaxLength`). Nothing is recorded or stored."
    );

    internal static readonly Problem ImportSourceAmbiguous = new(
        "urn:kungfood:problem:import-source-ambiguous",
        "Give a web address or pasted text, not both",
        StatusCodes.Status400BadRequest,
        "A request to start an import gave both `url` and `text`. Nothing is recorded. A request that gives neither is `import-url-invalid`."
    );

    internal static readonly Problem ImportFileInvalid = new(
        "urn:kungfood:problem:import-file-invalid",
        "That is not a file that can be imported",
        StatusCodes.Status400BadRequest,
        "The file to import (`POST .../imports/files`, part `file`, or a file read from Google Drive by `POST .../imports/drive`) is missing, empty, or is not a PDF, a Word `.docx` file, a JPEG, PNG or HEIC photo or a Paprika `.paprikarecipes` export, judged from its bytes and not its name or declared type. An old `.doc` file gets a detail that says to save it as `.docx` or PDF. Nothing is recorded or stored."
    );

    internal static readonly Problem DriveNotConfigured = new(
        "urn:kungfood:problem:drive-not-configured",
        "Google Drive is not set up on this server",
        StatusCodes.Status404NotFound,
        "A Google Drive endpoint was called on a server that lacks `Google:ClientId`, `GoogleDrive:ApiKey` or `GoogleDrive:AppId`. `GET /api/import-sources/google-drive` answers this when Drive is not available."
    );

    internal static readonly Problem DriveFileUnavailable = new(
        "urn:kungfood:problem:drive-file-unavailable",
        "That file cannot be read from Google Drive",
        StatusCodes.Status404NotFound,
        "Drive answered 403 or 404 for the file (`POST .../imports/drive`), or the file id is not made of letters, digits, `_` and `-` (at most 200), so no call was made. Kung Food can open only the files the member picked. Nothing is recorded or stored."
    );

    internal static readonly Problem DriveAccessExpired = new(
        "urn:kungfood:problem:drive-access-expired",
        "Google Drive did not accept the permission",
        StatusCodes.Status400BadRequest,
        "Drive answered 401 to the access token sent with the file: it expired or was revoked. Nothing is recorded or stored; the member chooses the files again to give a new token."
    );

    internal static readonly Problem DriveUnavailable = new(
        "urn:kungfood:problem:drive-unavailable",
        "Google Drive did not answer",
        StatusCodes.Status502BadGateway,
        "Drive answered an error other than 401, 403 or 404, did not answer within 30 seconds, or could not be reached. Nothing is recorded or stored; the same file can be tried again."
    );

    internal static readonly Problem RecipePhotoInvalid = new(
        "urn:kungfood:problem:recipe-photo-invalid",
        "That file is not a photo that can be used",
        StatusCodes.Status400BadRequest,
        "The file sent as a recipe's photo (`PUT .../recipes/{recipeId}/photo`, part `file`) is missing, empty, not a picture, damaged in its header, or a picture that is not a JPEG, PNG, WebP or HEIC one (a GIF or AVIF, say), judged from its bytes and not its name or declared type. Nothing is stored and the recipe's photo is unchanged."
    );

    internal static readonly Problem RecipePhotoTooLarge = new(
        "urn:kungfood:problem:recipe-photo-too-large",
        "That photo is too large",
        StatusCodes.Status413PayloadTooLarge,
        "The photo is larger than 15 MB (`RecipePhotoRules.MaxBytes`), the request body is larger than that plus a little for the multipart framing, or the picture declares more pixels or a longer edge than the image processor will decode. Nothing is stored."
    );

    internal static readonly Problem NoSuchRecipePhoto = new(
        "urn:kungfood:problem:no-such-recipe-photo",
        "No such recipe photo",
        StatusCodes.Status404NotFound,
        "The recipe has no photo to remove, or no photo that is ready with that variant to read. The variant must be one of the photo's `variants` as a token such as `640.avif`; any other text is the same response. A recipe that does not exist, or is another household's, is `no-such-recipe` instead."
    );

    internal static readonly Problem ImportFileTooLarge = new(
        "urn:kungfood:problem:import-file-too-large",
        "That file is too large to import",
        StatusCodes.Status413PayloadTooLarge,
        "The file to import is larger than 10 MB (`ImportRules.FileMaxBytes`), or 50 MB for a Paprika export (`PaprikaRules.FileMaxBytes`); for a Google Drive file, the file declares a size over 50 MB, sends more than that, or is a Google Doc Google refuses to export for its size. Or the request body is larger than 50 MB plus a little for the multipart framing. Nothing is recorded or stored."
    );

    internal static readonly Problem ImportPageInvalid = new(
        "urn:kungfood:problem:import-page-invalid",
        "That is not a page that can be imported",
        StatusCodes.Status400BadRequest,
        "The page sent from the browser (`POST .../imports/pages`, part `page`) is missing, empty or only whitespace once read as UTF-8. A bad `url` is `import-url-invalid`. Nothing is recorded or stored."
    );

    internal static readonly Problem ImportPageTooLarge = new(
        "urn:kungfood:problem:import-page-too-large",
        "That page is too large to import",
        StatusCodes.Status413PayloadTooLarge,
        "The page sent from the browser is larger than 5 MB (`ImportRules.PageMaxBytes`), or the request body is larger than that plus a little for the multipart framing. Nothing is recorded or stored."
    );

    internal static readonly Problem NoSuchImport = new(
        "urn:kungfood:problem:no-such-import",
        "No such import",
        StatusCodes.Status404NotFound,
        "The household has no import with that id, whether reading it, choosing recipes from it, having a model read it again, discarding it or saving a recipe from it (`importId` of a new recipe). Another household's import is the same response."
    );

    internal static readonly Problem NoSuchImportImage = new(
        "urn:kungfood:problem:no-such-import-image",
        "No such import photo",
        StatusCodes.Status404NotFound,
        "The import has no kept picture to show: the page gave none, it is still being copied, it could not be copied, or the recipe was saved or the import discarded. Another household's import is the same response."
    );

    internal static readonly Problem NoSuchImportSourcePicture = new(
        "urn:kungfood:problem:no-such-import-source-picture",
        "No such picture of an import",
        StatusCodes.Status404NotFound,
        "The import has no such picture to show: the index is out of range, it was not read from a photo or a Word file of pictures (a scanned PDF has none), it is not waiting for review (saved, discarded or its recipe deleted), its file is gone, or the picture cannot be processed. Another household's import is `no-such-import`."
    );

    internal static readonly Problem ImportHasNoDraft = new(
        "urn:kungfood:problem:import-has-no-draft",
        "The import has no draft",
        StatusCodes.Status409Conflict,
        "A recipe was to be saved from an import that has no draft, or a model was to read one again: it is still queued or fetched, it failed, or it was discarded. Nothing is saved or changed."
    );

    internal static readonly Problem ImportAlreadySaved = new(
        "urn:kungfood:problem:import-already-saved",
        "The import was already saved",
        StatusCodes.Status409Conflict,
        "A recipe was to be saved from an import that was already saved, or an import that was saved was to be discarded (delete its recipe instead) or read again by a model, whether by this request losing a race or by an earlier one. Nothing is saved; the import's `recipeId` says which recipe it made."
    );

    internal static readonly Problem ImportHasNoText = new(
        "urn:kungfood:problem:import-has-no-text",
        "The import has no text for a model to read",
        StatusCodes.Status409Conflict,
        "`POST .../imports/{importId}/ai-reading` named an import with no text of its own: a scan or photo, which a model has read already, a Paprika recipe, or a page with nothing visible. No model was asked and the draft is unchanged."
    );

    internal static readonly Problem ImportChoiceInvalid = new(
        "urn:kungfood:problem:import-choice-invalid",
        "That is not a choice among the recipes found",
        StatusCodes.Status400BadRequest,
        "The recipes chosen from a document that holds several (`POST .../imports/{importId}/choices`) are none, one is given twice or one is not among the recipes found (`indexes` outside 0 to the number found minus one), or `whole` (import it all as one recipe) is sent together with indexes. Nothing is made."
    );

    internal static readonly Problem ImportHasNoChoice = new(
        "urn:kungfood:problem:import-has-no-choice",
        "The import is not waiting for a choice of recipes",
        StatusCodes.Status409Conflict,
        "A choice was sent for an import that is not waiting for one: it is being read, drafted, failed, saved, discarded or has had its recipe deleted. Nothing is made."
    );

    internal static readonly Problem ImportNotDiscardable = new(
        "urn:kungfood:problem:import-not-discardable",
        "The import cannot be discarded",
        StatusCodes.Status409Conflict,
        "`DELETE .../imports/{importId}` named an import that is being read, was already discarded or had its recipe deleted. A saved import is `import-already-saved` instead. Nothing changed."
    );

    internal static readonly Problem OwnerOnly = new(
        "urn:kungfood:problem:owner-only",
        "Only an owner may do that",
        StatusCodes.Status403Forbidden,
        "A member who is not an owner of the household tried to rename the household, to change who is an owner, to delete it or to see what deleting it would delete, to create, list or revoke its invitations, or to read, save or remove its model key."
    );

    internal static readonly Problem ModelKeyInvalid = new(
        "urn:kungfood:problem:model-key-invalid",
        "That model key cannot be saved",
        StatusCodes.Status400BadRequest,
        "An owner saved a model key with a part that cannot be kept. The body carries `field` (`key`, `region`, `address` or `model`) and `reason`: `missing` (the provider needs it), `not-used` (the provider does not take it), `too-long` (a key over 4,096 characters, a region over 32, an address over 500, a model name over 200), `not-public` (an address that does not lead to a public web server) or `malformed` (a key that is not visible ASCII with no spaces, a region that is not shaped like an AWS region name, an address that is not an absolute `https` address in visible ASCII with no user name, password, query or fragment, a model name that is not visible ASCII with no spaces). The value is never repeated. What was saved before stays."
    );

    internal static readonly Problem NoModelKey = new(
        "urn:kungfood:problem:no-model-key",
        "There is no AI key",
        StatusCodes.Status404NotFound,
        "An owner asked to test the household's model key and none is saved. No model is asked."
    );

    internal static readonly Problem LastOwner = new(
        "urn:kungfood:problem:last-owner",
        "The last owner cannot step down",
        StatusCodes.Status409Conflict,
        "The only owner of the household tried to step down, or two owners stepped down at once and this one came second."
    );

    internal static readonly Problem NoSuchMember = new(
        "urn:kungfood:problem:no-such-member",
        "No such member",
        StatusCodes.Status404NotFound,
        "The account to make an owner is not a member of the household."
    );

    internal static readonly Problem NoSuchInvitation = new(
        "urn:kungfood:problem:no-such-invitation",
        "No such invitation",
        StatusCodes.Status404NotFound,
        "The household has no open invitation with that id: it does not exist, was used, revoked or expired, or belongs to another household."
    );

    internal static readonly Problem InvitationNotUsable = new(
        "urn:kungfood:problem:invitation-not-usable",
        "The invitation cannot be used",
        StatusCodes.Status404NotFound,
        "The token of an invitation to accept, or to create an account with, is unknown, expired, already used or revoked, or is not shaped like a token. All of these give this one response."
    );

    internal static readonly Problem CalendarFeedAlreadyOn = new(
        "urn:kungfood:problem:calendar-feed-already-on",
        "The calendar feed is already on",
        StatusCodes.Status409Conflict,
        "A member tried to turn on the calendar feed while it is on. Make a new address instead."
    );

    internal static readonly Problem CalendarFeedOff = new(
        "urn:kungfood:problem:calendar-feed-off",
        "The calendar feed is off",
        StatusCodes.Status409Conflict,
        "A member tried to make a new address for a calendar feed that is off."
    );

    internal static readonly Problem NoSuchCalendarFeed = new(
        "urn:kungfood:problem:no-such-calendar-feed",
        "No such calendar feed",
        StatusCodes.Status404NotFound,
        "The address of a calendar feed is unknown, was replaced, or its feed was turned off, or is not shaped like one of ours. All of these give this one response."
    );

    internal static readonly Problem AccessTokenNameInvalid = new(
        "urn:kungfood:problem:access-token-name-invalid",
        "The access token's name is not valid",
        StatusCodes.Status400BadRequest,
        "A member made an access token with a name that is blank, over 60 characters or has a control character."
    );

    internal static readonly Problem AccessTokenPermissionInvalid = new(
        "urn:kungfood:problem:access-token-permission-invalid",
        "The access token's permission is not known",
        StatusCodes.Status400BadRequest,
        "A member made an access token with a permission name that is not `ChangeShoppingList`, `ChangeWeekPlan`, `ChangePlannedMeals`, `ChangePantry`, `ChangeRecipes` or `ChangeCookLog`, or named one twice."
    );

    internal static readonly Problem AccessTokenLifetimeInvalid = new(
        "urn:kungfood:problem:access-token-lifetime-invalid",
        "The access token's lifetime is not known",
        StatusCodes.Status400BadRequest,
        "A member made an access token with a lifetime that is not `Days30`, `Days90`, `Year` or `Never`."
    );

    internal static readonly Problem AccessTokenLimitReached = new(
        "urn:kungfood:problem:access-token-limit-reached",
        "Too many access tokens",
        StatusCodes.Status409Conflict,
        "A member already has 10 access tokens in the household. Revoke one first."
    );

    internal static readonly Problem OAuthClientNotAccepted = new(
        "urn:kungfood:problem:oauth-client-not-accepted",
        "The app that wants to connect is not accepted",
        StatusCodes.Status400BadRequest,
        "The app's `clientId` is not the address of a client metadata document on a host the server allows, the document could not be had or is not acceptable, the `redirectUri` is not one the document lists, or the answer's `query` is not an authorization request. Nothing is allowed."
    );

    internal static readonly Problem NoSuchAccessToken = new(
        "urn:kungfood:problem:no-such-access-token",
        "No such access token",
        StatusCodes.Status404NotFound,
        "A member revoked a token that does not exist, was revoked already, or is another member's."
    );

    internal static readonly Problem NoSuchOAuthConnection = new(
        "urn:kungfood:problem:no-such-oauth-connection",
        "No such connection",
        StatusCodes.Status404NotFound,
        "A member ended a connection that does not exist, was ended already, or is another member's."
    );

    internal static readonly Problem PasskeyRejected = new(
        "urn:kungfood:problem:passkey-rejected",
        "The passkey was not accepted",
        StatusCodes.Status400BadRequest,
        "The passkey could not be verified. A registration that is refused leaves no account or passkey behind."
    );

    internal static readonly Problem SignInFailed = new(
        "urn:kungfood:problem:sign-in-failed",
        "Sign-in failed",
        StatusCodes.Status401Unauthorized,
        "No passkey or password signed anyone in. An unknown email, an account with no password and a wrong password are the same answer."
    );

    internal static readonly Problem PasswordInvalid = new(
        "urn:kungfood:problem:password-invalid",
        "The password is not usable",
        StatusCodes.Status400BadRequest,
        "A password has 12 to 128 characters, counted as typed. Nothing is stored."
    );

    internal static readonly Problem PasswordLocked = new(
        "urn:kungfood:problem:password-locked",
        "Password sign-in is locked",
        StatusCodes.Status429TooManyRequests,
        "The account had 5 wrong passwords in a row, and password sign-in stays locked for 15 minutes, a right password included. Passkeys and Google still work."
    );

    internal static readonly Problem CurrentPasswordWrong = new(
        "urn:kungfood:problem:current-password-wrong",
        "That is not the current password",
        StatusCodes.Status403Forbidden,
        "Changing a password needs the current one. A wrong one counts toward the lock."
    );

    internal static readonly Problem NoPassword = new(
        "urn:kungfood:problem:no-password",
        "The account has no password",
        StatusCodes.Status404NotFound,
        "A password was removed from an account that has none."
    );

    internal static readonly Problem EmailNotConfigured = new(
        "urn:kungfood:problem:email-not-configured",
        "This server sends no email",
        StatusCodes.Status404NotFound,
        "A password reset was asked for on a server with no `Smtp:Host`. `GET /api/auth/providers` says whether it can."
    );

    internal static readonly Problem PasswordResetNotUsable = new(
        "urn:kungfood:problem:password-reset-not-usable",
        "That reset link does not work",
        StatusCodes.Status404NotFound,
        "The link's token is unknown, expired after 30 minutes, already used, or replaced by a newer link. All four are the same answer. The password is unchanged."
    );

    internal static readonly Problem ExternalSignInNotConfigured = new(
        "urn:kungfood:problem:external-sign-in-not-configured",
        "That sign-in method is not set up on this server",
        StatusCodes.Status404NotFound,
        "A Google endpoint was called on a server with no Google client configured. `GET /api/auth/providers` says whether Google is available."
    );

    internal static readonly Problem ExternalSignInFailed = new(
        "urn:kungfood:problem:external-sign-in-failed",
        "The outside sign-in did not complete",
        StatusCodes.Status400BadRequest,
        "A Google sign-in or link did not complete: the browser came back with a tampered or expired state, Google reported an error or the person declined, the answer failed validation, the short-lived cookie was missing, or Google gave no subject or no usable email. Nothing is created and nobody is signed in."
    );

    internal static readonly Problem ExternalEmailUnverified = new(
        "urn:kungfood:problem:external-email-unverified",
        "The provider has not verified that email",
        StatusCodes.Status400BadRequest,
        "Google would not vouch for the email of a new visitor. No account is created and no existing account is matched."
    );

    internal static readonly Problem ExternalEmailInUse = new(
        "urn:kungfood:problem:external-email-in-use",
        "An account already uses that email",
        StatusCodes.Status409Conflict,
        "A new visitor's verified Google email is already an account's email. Nothing is merged: the person signs in the way they did before and links Google from their account."
    );

    internal static readonly Problem ExternalLoginTaken = new(
        "urn:kungfood:problem:external-login-taken",
        "That login belongs to another account",
        StatusCodes.Status409Conflict,
        "The Google identity is already linked to another account."
    );

    internal static readonly Problem NoSuchExternalLogin = new(
        "urn:kungfood:problem:no-such-external-login",
        "The account has no such login",
        StatusCodes.Status404NotFound,
        "The account has no login with that provider and subject."
    );

    internal static readonly Problem LastSignInMethod = new(
        "urn:kungfood:problem:last-sign-in-method",
        "It is the only way to sign in",
        StatusCodes.Status409Conflict,
        "The passkey, login or password is the account's only way to sign in, so it cannot be removed."
    );

    internal static readonly Problem NoSuchPhone = new(
        "urn:kungfood:problem:no-such-phone",
        "No such phone",
        StatusCodes.Status404NotFound,
        "A member signed out a phone that does not exist, is signed out already, or is another member's."
    );

    internal static readonly Problem BrowserSessionNeeded = new(
        "urn:kungfood:problem:browser-session-needed",
        "Needs a browser",
        StatusCodes.Status403Forbidden,
        "The mobile app asked for something that is done only in a browser, such as changing how the account signs in."
    );

    internal static readonly Problem MissingRequestHeader = new(
        "urn:kungfood:problem:missing-request-header",
        "The request header is missing",
        StatusCodes.Status400BadRequest,
        "A write under `/api` did not send `X-KF-Request: 1`."
    );

    internal static readonly Problem ModelBudgetSpent = new(
        "urn:kungfood:problem:model-budget-spent",
        "The household's model budget for this month is spent",
        StatusCodes.Status429TooManyRequests,
        "The household has spent its model budget for the calendar month (UTC); the model was not asked. It starts again on the first of the next month."
    );

    internal static readonly Problem ModelCeilingReached = new(
        "urn:kungfood:problem:model-ceiling-reached",
        "Built-in AI is paused on this server for this month",
        StatusCodes.Status429TooManyRequests,
        "Every household together has reached the server's model ceiling for the calendar month (UTC); the model was not asked. It starts again on the first of the next month."
    );

    internal static readonly Problem ModelUnavailable = new(
        "urn:kungfood:problem:model-unavailable",
        "The model is not available",
        StatusCodes.Status503ServiceUnavailable,
        "No model provider is configured, or the provider could not be reached or would not answer. Features that do not need a model still work."
    );

    internal static readonly Problem HouseholdModelKeyNotUsable = new(
        "urn:kungfood:problem:household-model-key-not-usable",
        "The household's own AI key cannot be used",
        StatusCodes.Status503ServiceUnavailable,
        "The household has a model key of its own and it could not be used; the server's model was not asked instead. `reason` says why: `needs-saving-again`, `refused`, `out-of-credit`, `not-found` (the model or the address saved with it) or `address-not-public`."
    );

    internal static readonly Problem ModelAnswerNotUsable = new(
        "urn:kungfood:problem:model-answer-not-usable",
        "The model's answer could not be used",
        StatusCodes.Status502BadGateway,
        "The model answered but not in the shape the feature asked for. Nothing was kept; the call still counts against the budget."
    );

    internal static readonly Problem SignInAgain = new(
        "urn:kungfood:problem:sign-in-again",
        "Sign in again to continue",
        StatusCodes.Status403Forbidden,
        "Someone tried to grant or revoke admin, or to delete a household (an admin's, or an owner's own) or an account, on a session whose sign-in is older than 5 minutes, or whose sign-in time is unknown (made before it was kept, or not by a sign-in). Nothing changed and nothing was recorded. Signing in again with any method makes a session that works."
    );

    internal static readonly Problem HouseholdNotSuspended = new(
        "urn:kungfood:problem:household-not-suspended",
        "Suspend the household first",
        StatusCodes.Status409Conflict,
        "An instance admin asked to delete a household that is not suspended. Only a suspended household can be deleted. Nothing changed."
    );

    internal static readonly Problem HouseholdNameMismatch = new(
        "urn:kungfood:problem:household-name-mismatch",
        "That is not the household's name",
        StatusCodes.Status400BadRequest,
        "An instance admin or an owner asked to delete a household with a name that is not the household's name, letter for letter and case included. Nothing changed."
    );

    internal static readonly Problem AccountEmailMismatch = new(
        "urn:kungfood:problem:account-email-mismatch",
        "That is not the account's email",
        StatusCodes.Status400BadRequest,
        "Someone asked to delete an account with an email that is not the account's, ignoring case and spaces round it. Nothing changed."
    );

    internal static readonly Problem LastAdmin = new(
        "urn:kungfood:problem:last-admin",
        "The server needs at least one admin",
        StatusCodes.Status409Conflict,
        "The only enabled instance admin tried to revoke their own admin or delete their own account, or an admin tried to delete the only enabled admin, or two admins revoked or disabled each other at once and this one came second, or the only other admin is disabled. Nothing changed."
    );

    internal static readonly Problem NoSuchAccount = new(
        "urn:kungfood:problem:no-such-account",
        "No such account",
        StatusCodes.Status404NotFound,
        "An instance admin tried to grant or revoke admin, to disable or enable an account, or to delete one, or to read what deleting it would delete, on an id no account has."
    );

    internal static readonly Problem AccountDisabled = new(
        "urn:kungfood:problem:account-disabled",
        "This account is disabled by the server's admin.",
        StatusCodes.Status403Forbidden,
        "An instance admin has disabled the account, and a passkey, a right password or a Google sign-in for it was refused. A wrong password for a disabled account is the ordinary sign-in failure. Nothing is signed in. Enabling the account lets it sign in again."
    );

    internal static readonly Problem SignUpsClosed = new(
        "urn:kungfood:problem:sign-ups-closed",
        "This server is invite only.",
        StatusCodes.Status403Forbidden,
        "An instance admin has made sign-ups invite only, and someone tried to create an account without a household invitation, by passkey, password or Google. No account was made. An invitation that is usable still creates an account."
    );

    internal static readonly Problem DisableOwnAccount = new(
        "urn:kungfood:problem:disable-own-account",
        "You can't disable your own account",
        StatusCodes.Status409Conflict,
        "An instance admin tried to disable their own account. Nothing changed and nothing was recorded."
    );

    internal static readonly Problem InvitationForAnotherEmail = new(
        "urn:kungfood:problem:invitation-for-another-email",
        "This invitation is for another email address.",
        StatusCodes.Status403Forbidden,
        "A sign-up invite was made for one email, and an account with a different email tried to use it, by passkey, password or Google. No account was made and the invite stays open. Unlike an unusable invitation, this one says so, because the person holds the token."
    );

    internal static readonly Problem BudgetInvalid = new(
        "urn:kungfood:problem:budget-invalid",
        "That is not a budget",
        StatusCodes.Status400BadRequest,
        "A model budget, or the server's model ceiling, is from $0 to $10,000, in whole cents. Nothing was changed."
    );

    internal static readonly Problem StorageQuotaInvalid = new(
        "urn:kungfood:problem:storage-quota-invalid",
        "That is not a storage quota",
        StatusCodes.Status400BadRequest,
        "A storage quota is from 1 MB to 1,048,576 MB, in whole megabytes, or no limit. Nothing was changed."
    );

    internal static readonly Problem StorageQuotaReached = new(
        "urn:kungfood:problem:storage-quota-reached",
        "Not enough storage left",
        StatusCodes.Status409Conflict,
        "A recipe photo, an imported file or an archive to restore was sent while the household is at its storage quota, or the archive is larger than what is left of it. Nothing was stored and nothing recorded. A restore that has started runs to the end."
    );

    internal static readonly Problem SignUpInviteNotEmailable = new(
        "urn:kungfood:problem:sign-up-invite-not-emailable",
        "The invite can't be emailed",
        StatusCodes.Status400BadRequest,
        "An instance admin asked to email a new sign-up invite's link and gave no email, or this server sends no email. No invite was made."
    );

    internal static readonly Problem SignUpInviteNotFound = new(
        "urn:kungfood:problem:sign-up-invite-not-found",
        "No such sign-up invite",
        StatusCodes.Status404NotFound,
        "An instance admin tried to revoke a sign-up invite that does not exist, was used, had expired or was already revoked."
    );

    internal static readonly Problem MenuNameInvalid = new(
        "urn:kungfood:problem:menu-name-invalid",
        "The menu's name is not valid",
        StatusCodes.Status400BadRequest,
        "The name of a menu, when making or changing it, is blank or over 80 characters once trimmed. Nothing is saved."
    );

    internal static readonly Problem MenuPeopleInvalid = new(
        "urn:kungfood:problem:menu-people-invalid",
        "The number of people is not valid",
        StatusCodes.Status400BadRequest,
        "The people a menu is for, when making or changing it, are not from 1 to 100. Nothing is saved."
    );

    internal static readonly Problem TooManyMenus = new(
        "urn:kungfood:problem:too-many-menus",
        "The household has the most menus it may",
        StatusCodes.Status409Conflict,
        "A menu was made while the household already has 100 menus. Nothing is saved."
    );

    internal static readonly Problem MenuFull = new(
        "urn:kungfood:problem:menu-full",
        "The menu is full",
        StatusCodes.Status409Conflict,
        "A recipe was added to a menu that already has 30 dishes. Nothing is changed."
    );

    internal static readonly Problem RecipeAlreadyOnMenu = new(
        "urn:kungfood:problem:recipe-already-on-menu",
        "The recipe is already on the menu",
        StatusCodes.Status409Conflict,
        "A recipe was added to a menu that already has a dish of it. Change that dish's scale instead. Nothing is changed."
    );

    internal static readonly Problem DishScaleInvalid = new(
        "urn:kungfood:problem:dish-scale-invalid",
        "The scale is not valid",
        StatusCodes.Status400BadRequest,
        "The scale of a menu's dish is not an exact fraction above 0 with a numerator and a denominator of at most 1,000,000, or only one part was given. Nothing is saved."
    );

    internal static readonly Problem NoSuchMenu = new(
        "urn:kungfood:problem:no-such-menu",
        "No such menu",
        StatusCodes.Status404NotFound,
        "The household has no menu with that id. Another household's menu is the same response, and so is a menu that was already deleted."
    );

    internal static readonly Problem NoSuchDish = new(
        "urn:kungfood:problem:no-such-dish",
        "No such dish",
        StatusCodes.Status404NotFound,
        "The menu has no dish with that id, when changing its scale or taking it off. A dish of another menu is the same response."
    );
}
