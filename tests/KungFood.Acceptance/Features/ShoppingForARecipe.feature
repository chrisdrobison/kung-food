Feature: Shopping for a recipe
  A member puts the ingredients of two recipes on the household's shopping list, sees the flour of both as one item and ticks it off.

  Scenario: Two recipes that both need flour make one item that stays ticked after a reload
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Shortbread" that needs 200 "g" of "flour", written "200 g flour"
    And my household has a recipe "Pancakes" that needs 1 "cup" of "all-purpose flour", written "1 cup all-purpose flour"
    When I open my recipes
    And I open the recipe "Shortbread"
    And I add the recipe to the shopping list
    And I open my recipes
    And I open the recipe "Pancakes"
    And I add the recipe to the shopping list
    And I open my shopping list
    Then the shopping list has one item "flour" reading "~330 g" for the recipes "Shortbread" and "Pancakes"
    When I tick off "flour" on the shopping list
    And I reload the page
    Then "flour" is ticked off on the shopping list
