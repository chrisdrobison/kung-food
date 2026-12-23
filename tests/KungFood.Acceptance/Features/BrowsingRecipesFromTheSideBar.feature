Feature: Browsing recipes from the side bar
  The side bar leads to the cookbooks with the most recipes, and a recipe list starts near the top of the screen.

  Scenario: A member chooses a cookbook in the side bar from another screen
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    And my household has a recipe "Chickpea stew" with the ingredient "chickpeas" and the step "Simmer."
    When I open my recipes
    And I open my cookbooks
    And I create a cookbook named "Weeknights"
    And I open my recipes
    And I open the recipe "Chickpea stew"
    And I put the recipe in the cookbook "Weeknights"
    And I open my plan
    And I choose the cookbook "Weeknights" in the side bar
    Then the list shows the recipes "Chickpea stew" and says "1 recipe in the cookbook Weeknights."
    And the address carries a cookbook
    And the side bar marks the cookbook "Weeknights" as chosen

  Scenario: The first recipe starts in the top fifth of the screen
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    Then the first recipe starts in the top fifth of the screen

  @phone
  Scenario: On a phone the first recipe starts in the top quarter and only the chip row scrolls sideways
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the tags "dinner, quick, vegetarian, batch, freezer, party"
    When I open my recipes
    Then the first recipe starts in the top quarter of the screen
    And the chip row of cookbooks and tags scrolls sideways
    And the page does not scroll sideways
