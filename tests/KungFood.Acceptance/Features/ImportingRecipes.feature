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

  Scenario: A member imports a page that says how many it serves, saves it and scales it by servings
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "lentil-stew"
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then the draft's yield is "6" "servings" with prep 15, cook 40 and total 55 minutes
    When I save the recipe
    Then the recipe shows the yield "6 servings" and the times "15 min", "40 min" and "55 min"
    And the amount of "brown lentils" is "1½ cups"
    When I set the servings to 9
    Then the amount of "brown lentils" is "2¼ cups"
    And the recipe shows the yield "9 servings"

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

  Scenario: A member deletes an imported recipe and the library is as before
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "lentil-stew"
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then a draft appears titled "Smoky Lentil & Tomato Stew" with 8 ingredients and 4 steps
    When I save the recipe
    Then I see the recipe "Smoky Lentil & Tomato Stew" imported from the recipe site
    When I choose to delete the recipe
    Then I am told this deletes the recipe, its history and the saved copy of the page
    When I confirm deleting the recipe
    Then I am told the recipe was deleted and there are no recipes yet
    When I reopen the import
    Then the import says the recipe was deleted and offers to import again

  Scenario: Deleting an edited recipe says how often it was edited and can be cancelled
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "lentil-stew"
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then a draft appears titled "Smoky Lentil & Tomato Stew" with 8 ingredients and 4 steps
    When I save the recipe
    And I edit the recipe
    And I change the title to "My lentil stew"
    And I save the recipe
    And I choose to delete the recipe
    Then I am told the recipe was edited once
    When I cancel deleting the recipe
    Then I see the recipe "My lentil stew" imported from the recipe site
    When I choose to delete the recipe
    And I confirm deleting the recipe
    Then I am told the recipe was deleted and there are no recipes yet

  Scenario: A member pastes a recipe and saves it, and the recipe says it came from pasted text
    Given "Casey Cook" has created an account and is signed in
    When I choose to import a recipe from pasted text
    And I paste the text of a lentil stew recipe
    Then a draft appears titled "Smoky Lentil Stew" with 3 ingredients and 2 steps
    And the pasted text is beside the draft
    When I save the recipe
    Then I see the recipe "Smoky Lentil Stew" imported from pasted text

  Scenario: A member uploads a PDF recipe and saves it, and the recipe says it came from the file
    Given "Casey Cook" has created an account and is signed in
    When I choose to import a recipe from a file
    And I upload a PDF of a lentil stew recipe named "lentil-stew.pdf"
    Then a draft appears titled "Smoky Lentil Stew" with 2 ingredients and 2 steps
    And the text from the file is beside the draft
    When I save the recipe
    Then I see the recipe "Smoky Lentil Stew" imported from the file "lentil-stew.pdf"

  Scenario: A member uploads a scanned PDF when no AI model is available and is told why
    Given "Casey Cook" has created an account and is signed in
    When I choose to import a recipe from a file
    Then I am told that scans and photos are read by an AI model and the file is sent to it
    When I upload a scanned PDF named "card-scan.pdf"
    Then I am told the import did not work because "the AI model that reads those is not available"

  Scenario: A member pastes text the reader cannot split and sorts it by hand
    Given "Casey Cook" has created an account and is signed in
    When I choose to import a recipe from pasted text
    And I paste a recipe with no headings
    Then I am told the text could not be split and the pasted text is shown beside the editor
    And the title is "Quick Flatbread"

  Scenario: A member importing a page already in the library is told and can open the existing recipe
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "lentil-stew"
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then a draft appears titled "Smoky Lentil & Tomato Stew" with 8 ingredients and 4 steps
    And I am not told that I already have the recipe
    When I save the recipe
    Then I see the recipe "Smoky Lentil & Tomato Stew" imported from the recipe site
    When I open my recipes
    And I choose to import a recipe from a web address
    And I paste the address of the recipe page with a tracking parameter
    Then a draft appears titled "Smoky Lentil & Tomato Stew" with 8 ingredients and 4 steps
    And I am told that I already have this recipe from the same page
    When I open the existing recipe "Smoky Lentil & Tomato Stew" from the notice
    Then I see the recipe "Smoky Lentil & Tomato Stew" imported from the recipe site
    When I open my recipes
    Then the list has 1 recipe titled "Smoky Lentil & Tomato Stew"

  Scenario: A member saves a duplicate anyway and has two recipes
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "lentil-stew"
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    And I save the recipe
    Then I see the recipe "Smoky Lentil & Tomato Stew" imported from the recipe site
    When I open my recipes
    And I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then I am told that I already have this recipe from the same page
    When I save the recipe
    Then I see the recipe "Smoky Lentil & Tomato Stew" imported from the recipe site
    When I open my recipes
    Then the list has 2 recipes titled "Smoky Lentil & Tomato Stew"

  Scenario: A member uploads a PDF of several recipes, ticks two, sees them in the queue, opens one and saves it
    Given "Casey Cook" has created an account and is signed in
    When I choose to import a recipe from a file
    And I upload a PDF of a cookbook with three recipes named "cookbook.pdf"
    Then I am told the file holds 3 recipes
    When I tick the recipes "Pear Tart" and "Beet Salad" and import them
    And I open the import screen
    Then the queue lists "Pear Tart" and "Beet Salad" under "cookbook.pdf", each ready to review
    When I open "Pear Tart" from the queue
    Then a draft appears titled "Pear Tart" with 3 ingredients and 2 steps
    When I save the recipe
    Then I see the recipe "Pear Tart" imported from the file "cookbook.pdf"

  Scenario: A member imports a page with a photo, keeps it and sees it on the recipe
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "lentil-stew" with a photo
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then a draft appears titled "Smoky Lentil & Tomato Stew" with 8 ingredients and 4 steps
    And the photo copied from the page is shown with "Keep this photo" ticked
    When I save the recipe
    Then the recipe "Smoky Lentil & Tomato Stew" shows its photo from our own storage

  Scenario: A member declines the page's photo and the recipe has none
    Given "Casey Cook" has created an account and is signed in
    And a recipe site publishes the page "lentil-stew" with a photo
    When I choose to import a recipe from a web address
    And I paste the address of the recipe page
    Then the photo copied from the page is shown with "Keep this photo" ticked
    When I untick "Keep this photo"
    And I save the recipe
    Then the recipe "Smoky Lentil & Tomato Stew" has no photo

  Scenario: A member uploads a Paprika file, chooses a recipe and saves it with its tags and photo
    Given "Casey Cook" has created an account and is signed in
    When I choose to import a recipe from a file
    And I upload a Paprika file with three recipes named "library.paprikarecipes"
    Then I am told the file holds 3 recipes
    When I tick the recipe "Pear Tart" and import it
    And I open the import screen
    And I open "Pear Tart" from the queue
    Then a draft appears titled "Pear Tart" with 4 ingredients and 3 steps
    And the tags "Dessert" and "Weeknight" are offered on the draft
    And the photo from the file is shown with "Keep this photo" ticked
    When I save the recipe
    Then I see the recipe "Pear Tart" imported from the file "library.paprikarecipes"
    And the recipe shows the tags "Dessert" and "Weeknight"
    And the recipe "Pear Tart" shows its photo from our own storage

  Scenario: A member imports a page their browser has open from a site that refuses our server
    Given "Casey Cook" has created an account and is signed in
    And a recipe site that refuses robots publishes the page "lentil-stew"
    And I have the bookmark from the import page and the recipe page is open in my browser
    When I press the bookmark on the recipe page
    Then a new tab asks whether to import this page
    When I import the open page
    Then a draft appears titled "Smoky Lentil & Tomato Stew" with 8 ingredients and 4 steps
    When I save the recipe
    Then I see the recipe "Smoky Lentil & Tomato Stew" imported from the recipe site
