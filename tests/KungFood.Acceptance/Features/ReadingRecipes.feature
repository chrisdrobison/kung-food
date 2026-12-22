Feature: Reading recipes
  A member reads their household's recipes from the list.

  Scenario: A member opens a recipe from the list
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    And I open the recipe "Lentil soup"
    Then I see the ingredient "red lentils" and the step "Simmer until soft."

  Scenario: The first ingredient is in the window beside the photo on a laptop
    Given "Casey Cook" has created an account and is signed in
    And my window is 1280 by 800 pixels
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I edit the recipe
    And I choose the photo "soup.jpg" for the recipe
    And I save the recipe and wait for it to open
    Then the recipe shows its photo
    And the ingredient "red lentils" is inside the window

  @phone
  Scenario: The first ingredient is above the tab bar beside the photo on a phone
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I edit the recipe
    And I choose the photo "soup.jpg" for the recipe
    And I save the recipe and wait for it to open
    Then the recipe shows its photo
    And the ingredient "red lentils" is inside the window and above the tab bar

  @phone
  Scenario: Six ingredients in two groups are above the tab bar on a phone
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lemon cake" with the ingredients
      | group   | ingredient        |
      | Cake    | 2 cups flour      |
      | Cake    | 1 cup sugar       |
      | Cake    | 3 eggs            |
      | Topping | 1 cup yogurt      |
      | Topping | 1 tbsp honey      |
      | Topping | 1 tsp lemon juice |
    When I open my recipes
    And I open the recipe "Lemon cake"
    Then the ingredient "lemon juice" is inside the window and above the tab bar

  Scenario: The ingredients stay in the window while a long method is read
    Given "Casey Cook" has created an account and is signed in
    And my window is 1280 by 800 pixels
    And my household has a recipe "Slow stew" with the ingredient "red lentils" and 30 steps
    When I open my recipes
    And I open the recipe "Slow stew"
    And I scroll to the last step
    Then the ingredient "red lentils" is inside the window

  Scenario: A household with no recipes is told so
    Given "Casey Cook" has created an account and is signed in
    When I open my recipes
    Then I am told there are no recipes yet and offered to add one
