Feature: Stocking the pantry by hand
  A household names its locations and says what it has in each.

  Scenario: Peas added to a new Freezer show there as have
    Given I am a new visitor to Kung Food
    When I continue with Google as "Casey Cook"
    Then I am signed in as "Casey Cook"
    When I open my pantry
    And I add the location "Freezer" to the pantry
    And I add "peas" to "Freezer" in the pantry
    Then the pantry shows "green-pea" under "Freezer" as "Have"

  Scenario: Rice ticked off on the shopping list is put in the Cupboard as have
    Given I am a new visitor to Kung Food
    When I continue with Google as "Casey Cook"
    Then I am signed in as "Casey Cook"
    When I open my pantry
    And I add the location "Cupboard" to the pantry
    And I open my shopping list
    And I add "rice" to the shopping list
    And I tick off "rice" on the shopping list
    And I put the checked items of the shopping list in the pantry
    And I open my pantry
    Then the pantry shows "rice" under "Cupboard" as "Have"
