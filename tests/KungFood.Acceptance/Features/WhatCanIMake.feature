Feature: What can I make
  A recipe says what the pantry has and what is to buy, and the recipe list can be ordered by fewest things to buy.

  Scenario: A recipe marks the rice in the pantry and the leek to buy, and only the leek goes on the shopping list
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Leek and rice" with the lines:
      | line       |
      | 1 cup rice |
      | 2 leeks    |
      | 1 tsp salt |
    When I open my pantry
    And I add the location "Cupboard" to the pantry
    And I add "rice" to "Cupboard" in the pantry
    And I open my recipes
    And I open the recipe "Leek and rice"
    Then the recipe says "Buy leek"
    And the line "rice" is marked "In the pantry"
    And the line "leeks" is marked "To buy"
    And the line "salt" has no mark
    When I add the recipe to the shopping list
    And I open my shopping list
    Then the shopping list has only "leek"

  Scenario: Ordering by fewest to buy lists the recipes by fewest things to buy
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Leek rice" with the lines:
      | line       |
      | 1 cup rice |
      | 2 leeks    |
    And my household has a recipe "Rice bowl" with the lines:
      | line       |
      | 1 cup rice |
    And my household has a recipe "Stew" with the lines:
      | line       |
      | 1 cup rice |
      | 2 carrots  |
      | 1 onion    |
      | 2 celery   |
    When I open my pantry
    And I add the location "Cupboard" to the pantry
    And I add "rice" to "Cupboard" in the pantry
    And I open my recipes
    And I order my recipes by fewest to buy
    Then the recipes are listed with their words:
      | title     | words          |
      | Rice bowl | Nothing to buy |
      | Leek rice | Buy leek       |
      | Stew      | 3 to buy       |
    And the recipe list says "1 recipe needs nothing from the store."

  Scenario: A recipe line whose food is to buy is marked as a substitute when the pantry has what stands in for it
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Pancakes" with the lines:
      | line             |
      | 1 cup buttermilk |
    When I open my pantry
    And I add the location "Cupboard" to the pantry
    And I add "milk" to "Cupboard" in the pantry
    And I add "lemon" to "Cupboard" in the pantry
    And I open my recipes
    And I open the recipe "Pancakes"
    Then the recipe says "Nothing to buy · 1 substitute"
    And the line "buttermilk" is marked "Substitute"
    And the line "buttermilk" says "Use the same amount of milk with 1 tbsp lemon juice per cup. Rest it 5 minutes."
