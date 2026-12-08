Feature: Recipe history
  Every save of a recipe is a version a member can read about and bring back.

  Scenario: A member sees what an edit changed and restores the first version
    Given "Casey Cook" has created an account and is signed in
    When I start a new recipe titled "Flatbread"
    And I type the ingredient "2 cups flour" into line 1 of ingredient group 1
    And I save the recipe
    And I edit the recipe
    And I replace line 1 of ingredient group 1 with "2 1/2 cups flour"
    And I save the recipe
    And I open the history of the recipe
    Then the history lists versions 2 and 1 saved by "Casey Cook"
    And version 2 says "Flour: 2 cups → 2½ cups"
    When I restore version 1
    Then the history lists versions 3, 2 and 1 saved by "Casey Cook"
    When I go back to the recipe
    Then the recipe shows "2 cups" of "flour"
