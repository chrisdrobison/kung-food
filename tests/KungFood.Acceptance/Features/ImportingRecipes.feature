Feature: Importing recipes
  A member brings in a recipe from a web page, reviews it beside the page and saves it. Nothing is saved until then.

  Scenario: A member imports a recipe page and saves it with its source
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "lentil-stew"
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then a draft appears titled "Smoky Lentil & Tomato Stew" with 8 ingredients and 4 steps
    And the link to the recipe page is beside the draft
    When I save the recipe
    Then I see the recipe "Smoky Lentil & Tomato Stew" imported from the recipe site

  Scenario: A member corrects an ingredient line the reader was unsure of
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "lentil-stew-unreadable-line"
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then a draft appears titled "Smoky Lentil & Tomato Stew" with 9 ingredients and 4 steps
    And the ingredient line "~~ ??? ~~" is flagged and its original text is shown
    When I give the flagged line the quantity "2" and the food "fennel seed"
    Then no ingredient line is flagged
    When I save the recipe
    Then I see the ingredient "fennel seed" and the step "Warm the olive oil in a large pot over medium heat."

  Scenario: Leaving a draft without saving makes no recipe
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "lentil-stew"
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then a draft appears titled "Smoky Lentil & Tomato Stew" with 8 ingredients and 4 steps
    When I leave the import without saving
    Then I am told there are no recipes yet and offered to add one

  Scenario: A member opens an import that failed and tries again
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "no-recipe"
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then I am told the import did not work because "no recipe could be read from it"
    When I try the import again
    Then I am told again that the import did not work
