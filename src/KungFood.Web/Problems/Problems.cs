namespace KungFood.Web;

/// <summary>
/// The stable <c>type</c> URIs this API refuses under, and the title and status that go with each.
/// Each one is listed in <c>doc/problems.md</c>.
/// </summary>
internal static class Problems
{
    internal const string ContentType = "application/problem+json";

    internal const string NoSuchHouseholdDetail =
        "There is no household with that id that you belong to.";

    internal static readonly Problem EmailInvalid = new(
        "urn:kungfood:problem:email-invalid",
        "That is not an email address",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem DisplayNameMissing = new(
        "urn:kungfood:problem:display-name-missing",
        "The display name is missing",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem DisplayNameTooLong = new(
        "urn:kungfood:problem:display-name-too-long",
        "The display name is too long",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem EmailTaken = new(
        "urn:kungfood:problem:email-taken",
        "That email already has an account",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem NoSuchHousehold = new(
        "urn:kungfood:problem:no-such-household",
        "No such household",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem EaterNameMissing = new(
        "urn:kungfood:problem:eater-name-missing",
        "The eater's name is missing",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem EaterNameTooLong = new(
        "urn:kungfood:problem:eater-name-too-long",
        "The eater's name is too long",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem NoSuchEater = new(
        "urn:kungfood:problem:no-such-eater",
        "No such eater",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem EaterIsAMember = new(
        "urn:kungfood:problem:eater-is-a-member",
        "The eater is a member",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem EaterFoodsInvalid = new(
        "urn:kungfood:problem:eater-foods-invalid",
        "The foods the eater does not eat are not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem RecipeInvalid = new(
        "urn:kungfood:problem:recipe-invalid",
        "The recipe has a part that is missing or not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem NoSuchRecipe = new(
        "urn:kungfood:problem:no-such-recipe",
        "No such recipe",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem NoSuchRecipeVersion = new(
        "urn:kungfood:problem:no-such-recipe-version",
        "No such recipe version",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem RecipeSearchTooLong = new(
        "urn:kungfood:problem:recipe-search-too-long",
        "That search is too long",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem RecipeTagInvalid = new(
        "urn:kungfood:problem:recipe-tag-invalid",
        "A tag is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem RecipeTagFilterTooMany = new(
        "urn:kungfood:problem:recipe-tag-filter-too-many",
        "That list is filtered by too many tags",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem NoSuchCookbook = new(
        "urn:kungfood:problem:no-such-cookbook",
        "No such cookbook",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem CookbookNameInvalid = new(
        "urn:kungfood:problem:cookbook-name-invalid",
        "The cookbook's name is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem CookbookNameTaken = new(
        "urn:kungfood:problem:cookbook-name-taken",
        "Another cookbook has that name",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem CookbookDescriptionTooLong = new(
        "urn:kungfood:problem:cookbook-description-too-long",
        "The cookbook's description is too long",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem CookbookOrderMismatch = new(
        "urn:kungfood:problem:cookbook-order-mismatch",
        "That order is not the cookbook's recipes",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem CookbookFull = new(
        "urn:kungfood:problem:cookbook-full",
        "The cookbook holds as many recipes as it may",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem NoSuchCookLogEntry = new(
        "urn:kungfood:problem:no-such-cook-log-entry",
        "No such cook log entry",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem CookLogDateInvalid = new(
        "urn:kungfood:problem:cook-log-date-invalid",
        "The date cooked is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem CookLogScaleInvalid = new(
        "urn:kungfood:problem:cook-log-scale-invalid",
        "The scale is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem CookLogNoteTooLong = new(
        "urn:kungfood:problem:cook-log-note-too-long",
        "A note is too long",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem CookLogVerdictInvalid = new(
        "urn:kungfood:problem:cook-log-verdict-invalid",
        "A verdict is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem NoSuchShoppingItem = new(
        "urn:kungfood:problem:no-such-shopping-item",
        "No such shopping list item",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem RecipeNotOnShoppingList = new(
        "urn:kungfood:problem:recipe-not-on-shopping-list",
        "That recipe is not on the shopping list",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem ShoppingScaleInvalid = new(
        "urn:kungfood:problem:shopping-scale-invalid",
        "The scale is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ShoppingTextInvalid = new(
        "urn:kungfood:problem:shopping-text-invalid",
        "The text of the item is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ShoppingItemIdInvalid = new(
        "urn:kungfood:problem:shopping-item-id-invalid",
        "The id of the item is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem WeekInvalid = new(
        "urn:kungfood:problem:week-invalid",
        "The week is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem PlannedPlaceInvalid = new(
        "urn:kungfood:problem:planned-place-invalid",
        "The place for the meal is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem PlannedMealKindInvalid = new(
        "urn:kungfood:problem:planned-meal-kind-invalid",
        "The kind of meal is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem PlannedMealScaleInvalid = new(
        "urn:kungfood:problem:planned-meal-scale-invalid",
        "The scale is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem PlannedMealNoteTooLong = new(
        "urn:kungfood:problem:planned-meal-note-too-long",
        "The note is too long",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem PlannedMealEatersInvalid = new(
        "urn:kungfood:problem:planned-meal-eaters-invalid",
        "The eaters are not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem PlanDayFull = new(
        "urn:kungfood:problem:plan-day-full",
        "The day is full",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem LeftoversSourceInvalid = new(
        "urn:kungfood:problem:leftovers-source-invalid",
        "The meal cannot have leftovers",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem LeftoversBeforeSource = new(
        "urn:kungfood:problem:leftovers-before-source",
        "Leftovers must come after their meal",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem NoSuchPlannedMeal = new(
        "urn:kungfood:problem:no-such-planned-meal",
        "No such planned meal",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem PlannedMealNotRecipeMeal = new(
        "urn:kungfood:problem:planned-meal-not-a-recipe-meal",
        "Only a recipe meal can be recorded or skipped",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem PlannedMealOtherRecipe = new(
        "urn:kungfood:problem:planned-meal-other-recipe",
        "The planned meal is of another recipe",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem PlannedMealAlreadyRecorded = new(
        "urn:kungfood:problem:planned-meal-already-recorded",
        "The planned meal already has a cook log entry",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem PlannedMealInTheFuture = new(
        "urn:kungfood:problem:planned-meal-in-the-future",
        "The planned meal is not yet due",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem NoRecipeMealsToShop = new(
        "urn:kungfood:problem:no-recipe-meals-to-shop",
        "No recipe meals to put on the shopping list",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ProposalDaysInvalid = new(
        "urn:kungfood:problem:proposal-days-invalid",
        "The days to propose meals for are not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ProposalWithoutTooLong = new(
        "urn:kungfood:problem:proposal-without-too-long",
        "Too many recipes to leave out",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ProposalPicksInvalid = new(
        "urn:kungfood:problem:proposal-picks-invalid",
        "The recipes to add are not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ArchiveInvalid = new(
        "urn:kungfood:problem:archive-invalid",
        "That is not an archive that can be brought in",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ArchiveTooLarge = new(
        "urn:kungfood:problem:archive-too-large",
        "That archive is too large to bring in",
        StatusCodes.Status413PayloadTooLarge
    );

    internal static readonly Problem NoSuchArchiveRestore = new(
        "urn:kungfood:problem:no-such-archive-restore",
        "No such archive",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem RecipeChanged = new(
        "urn:kungfood:problem:recipe-changed",
        "The recipe changed since it was opened",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem ImportUrlInvalid = new(
        "urn:kungfood:problem:import-url-invalid",
        "That is not an address that can be imported",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ImportTextInvalid = new(
        "urn:kungfood:problem:import-text-invalid",
        "That is not text that can be imported",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ImportSourceAmbiguous = new(
        "urn:kungfood:problem:import-source-ambiguous",
        "Give a web address or pasted text, not both",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ImportFileInvalid = new(
        "urn:kungfood:problem:import-file-invalid",
        "That is not a file that can be imported",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem RecipePhotoInvalid = new(
        "urn:kungfood:problem:recipe-photo-invalid",
        "That file is not a photo that can be used",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem RecipePhotoTooLarge = new(
        "urn:kungfood:problem:recipe-photo-too-large",
        "That photo is too large",
        StatusCodes.Status413PayloadTooLarge
    );

    internal static readonly Problem NoSuchRecipePhoto = new(
        "urn:kungfood:problem:no-such-recipe-photo",
        "No such recipe photo",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem ImportFileTooLarge = new(
        "urn:kungfood:problem:import-file-too-large",
        "That file is too large to import",
        StatusCodes.Status413PayloadTooLarge
    );

    internal static readonly Problem NoSuchImport = new(
        "urn:kungfood:problem:no-such-import",
        "No such import",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem NoSuchImportImage = new(
        "urn:kungfood:problem:no-such-import-image",
        "No such import photo",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem ImportHasNoDraft = new(
        "urn:kungfood:problem:import-has-no-draft",
        "The import has no draft to save",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem ImportAlreadySaved = new(
        "urn:kungfood:problem:import-already-saved",
        "The import was already saved",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem ImportNeedsAiReview = new(
        "urn:kungfood:problem:import-needs-ai-review",
        "The parts a model filled in must be confirmed before saving",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem ImportChoiceInvalid = new(
        "urn:kungfood:problem:import-choice-invalid",
        "That is not a choice among the recipes found",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ImportHasNoChoice = new(
        "urn:kungfood:problem:import-has-no-choice",
        "The import is not waiting for a choice of recipes",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem ImportNotDiscardable = new(
        "urn:kungfood:problem:import-not-discardable",
        "The import cannot be discarded",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem OwnerOnly = new(
        "urn:kungfood:problem:owner-only",
        "Only an owner may do that",
        StatusCodes.Status403Forbidden
    );

    internal static readonly Problem NoSuchInvitation = new(
        "urn:kungfood:problem:no-such-invitation",
        "No such invitation",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem InvitationNotUsable = new(
        "urn:kungfood:problem:invitation-not-usable",
        "The invitation cannot be used",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem CalendarFeedAlreadyOn = new(
        "urn:kungfood:problem:calendar-feed-already-on",
        "The calendar feed is already on",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem CalendarFeedOff = new(
        "urn:kungfood:problem:calendar-feed-off",
        "The calendar feed is off",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem NoSuchCalendarFeed = new(
        "urn:kungfood:problem:no-such-calendar-feed",
        "No such calendar feed",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem AccessTokenNameInvalid = new(
        "urn:kungfood:problem:access-token-name-invalid",
        "The access token's name is not valid",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem AccessTokenPermissionInvalid = new(
        "urn:kungfood:problem:access-token-permission-invalid",
        "The access token's permission is not known",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem AccessTokenLimitReached = new(
        "urn:kungfood:problem:access-token-limit-reached",
        "Too many access tokens",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem NoSuchAccessToken = new(
        "urn:kungfood:problem:no-such-access-token",
        "No such access token",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem PasskeyRejected = new(
        "urn:kungfood:problem:passkey-rejected",
        "The passkey was not accepted",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem SignInFailed = new(
        "urn:kungfood:problem:sign-in-failed",
        "Sign-in failed",
        StatusCodes.Status401Unauthorized
    );

    internal static readonly Problem ExternalSignInNotConfigured = new(
        "urn:kungfood:problem:external-sign-in-not-configured",
        "That sign-in method is not set up on this server",
        StatusCodes.Status404NotFound
    );

    internal static readonly Problem ExternalSignInFailed = new(
        "urn:kungfood:problem:external-sign-in-failed",
        "The outside sign-in did not complete",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ExternalEmailUnverified = new(
        "urn:kungfood:problem:external-email-unverified",
        "The provider has not verified that email",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ExternalEmailInUse = new(
        "urn:kungfood:problem:external-email-in-use",
        "An account already uses that email",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem ExternalLoginTaken = new(
        "urn:kungfood:problem:external-login-taken",
        "That login belongs to another account",
        StatusCodes.Status409Conflict
    );

    internal static readonly Problem MissingRequestHeader = new(
        "urn:kungfood:problem:missing-request-header",
        "The request header is missing",
        StatusCodes.Status400BadRequest
    );

    internal static readonly Problem ModelBudgetSpent = new(
        "urn:kungfood:problem:model-budget-spent",
        "The household's model budget for this month is spent",
        StatusCodes.Status429TooManyRequests
    );

    internal static readonly Problem ModelUnavailable = new(
        "urn:kungfood:problem:model-unavailable",
        "The model is not available",
        StatusCodes.Status503ServiceUnavailable
    );

    internal static readonly Problem ModelAnswerNotUsable = new(
        "urn:kungfood:problem:model-answer-not-usable",
        "The model's answer could not be used",
        StatusCodes.Status502BadGateway
    );
}
