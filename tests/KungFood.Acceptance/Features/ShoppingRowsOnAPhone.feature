Feature: Shopping rows on a phone
  A finger anywhere on a shopping row but its menu ticks the item.

  @phone
  Scenario: A tap on the amount or the end of the row ticks the item, and a second tap unticks it
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Shortbread" that needs 200 "g" of "flour", written "200 g flour"
    When I open my recipes
    And I open the recipe "Shortbread"
    And I add the recipe to the shopping list
    And I open my shopping list
    And I tap the amount of "flour" on the shopping list
    Then "flour" is ticked off on the shopping list
    When I tap the amount of "flour" on the shopping list
    Then "flour" is not ticked off on the shopping list
    When I tap the right end of the row of "flour" on the shopping list
    Then "flour" is ticked off on the shopping list
