Feature: Recipe photos
  A member gives a recipe a photo from their phone or computer.

  Scenario: A member adds a photo to a recipe, sees it on the recipe and in the list, and removes it
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "red lentils" and the step "Simmer until soft."
    When I open my recipes
    And I open the recipe "Lentil soup"
    Then the recipe "Lentil soup" has no photo and no way to add one while reading
    When I edit the recipe
    And I add the photo "soup.jpg" to the recipe
    Then the recipe shows its photo
    When I open my recipes
    And I open the recipe "Lentil soup"
    Then the recipe shows its photo
    When I open my recipes
    Then the recipe "Lentil soup" shows a thumbnail in the list
    When I open the recipe "Lentil soup"
    And I edit the recipe
    And I remove the photo after confirming
    And I open my recipes
    And I open the recipe "Lentil soup"
    Then the recipe "Lentil soup" has no photo and no way to add one while reading
