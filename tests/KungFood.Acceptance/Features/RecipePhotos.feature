Feature: Recipe photos
  A member gives a recipe a photo from their phone or computer.

  Scenario: A member chooses a photo while editing, sees it once the recipe is saved, and removes it the same way
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    And I open the recipe "Lentil soup"
    Then the recipe "Lentil soup" has no photo and no way to add one while reading
    When I edit the recipe
    And I choose the photo "soup.jpg" for the recipe
    Then the editor says the photo is not saved yet
    When I leave the editor without saving
    Then the recipe "Lentil soup" has no photo and no way to add one while reading
    When I edit the recipe
    And I choose the photo "soup.jpg" for the recipe
    And I save the recipe and wait for it to open
    Then the recipe shows its photo
    When I open my recipes
    And I open the recipe "Lentil soup"
    Then the recipe shows its photo
    When I open my recipes
    Then the recipe "Lentil soup" shows a thumbnail in the list
    When I open the recipe "Lentil soup"
    And I edit the recipe
    And I remove the photo
    And I save the recipe and wait for it to open
    And I open my recipes
    And I open the recipe "Lentil soup"
    Then the recipe "Lentil soup" has no photo and no way to add one while reading

  Scenario: A member turns a photo that is stored sideways upright before saving the recipe
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I edit the recipe
    And I choose the photo "card.jpg" stored sideways for the recipe
    And I rotate the held photo left once and use it
    Then the editor says the photo is not saved yet
    When I save the recipe and wait for it to open
    Then the photo of "Lentil soup" is 960 wide and 720 high
