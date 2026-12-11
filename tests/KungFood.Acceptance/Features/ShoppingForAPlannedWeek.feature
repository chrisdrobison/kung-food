Feature: Shopping for a planned week
  A member puts the recipes of a planned week on the shopping list in one step, and the household's other devices see the items without a reload.

  Scenario: Two recipes planned in next week go on the list together and show on the second device
    Given I am a new visitor to Kung Food
    When I continue with Google as "Casey Cook"
    Then I am signed in as "Casey Cook"
    Given my household has a recipe "Shortbread" that needs 200 "g" of "flour", written "200 g flour"
    And my household has a recipe "Pancakes" that needs 1 "cup" of "all-purpose flour", written "1 cup all-purpose flour"
    And my second device is signed in to the same account with the shopping list open
    When I open my plan
    And I go to next week on my plan
    And I plan "Shortbread" on "Tuesday"
    And I plan "Pancakes" on "Thursday"
    And I add the planned week to the shopping list
    And I follow the link to the shopping list
    Then the shopping list has one item "flour" reading "~330 g" for the recipes "Shortbread" and "Pancakes"
    And my second device shows "Flour" on the shopping list without a reload
