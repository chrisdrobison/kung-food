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

  Scenario: Words the catalogue does not know are added as typed with Enter
    Given "Casey Cook" has created an account and is signed in
    When I open my pantry
    And I add the location "Cupboard" to the pantry
    And I type "chili crisp" for "Cupboard" in the pantry's add box and press Enter
    Then the pantry shows my own item "chili crisp" under "Cupboard" as "Have"

  Scenario: Searching for a food moves nothing under the add box
    Given "Casey Cook" has created an account and is signed in
    When I open my pantry
    And I add the location "Freezer" to the pantry
    And I search for "peas" in the pantry's add box
    Then the foods found have moved nothing under the add box

  Scenario: Three locations sit side by side on a wide screen
    Given "Casey Cook" has created an account and is signed in
    When I open my pantry
    And I add the location "Cupboard" to the pantry
    And I add the location "Fridge" to the pantry
    And I add the location "Freezer" to the pantry
    Then the three locations sit side by side

  @phone
  Scenario: Three locations sit one under the other on a phone
    Given "Casey Cook" has created an account and is signed in
    When I open my pantry
    And I add the location "Cupboard" to the pantry
    And I add the location "Fridge" to the pantry
    And I add the location "Freezer" to the pantry
    Then the three locations sit one under the other

  Scenario: Peas set to low and moved to the Fridge are still low there after a reload
    Given "Casey Cook" has created an account and is signed in
    When I open my pantry
    And I add the location "Freezer" to the pantry
    And I add the location "Fridge" to the pantry
    And I add "peas" to "Freezer" in the pantry
    And I set "green-pea" to "Low" in the pantry
    And I move "green-pea" to "Fridge" in the pantry
    And I reload the page
    Then the pantry shows "green-pea" under "Fridge" as "Low"
