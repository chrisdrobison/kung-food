Feature: Following the shopping list live
  A change one member makes to the shopping list shows on the household's other devices without a reload.

  Scenario: An item added on one device shows on the other device without a reload
    Given I am a new visitor to Kung Food
    When I continue with Google as "Casey Cook"
    Then I am signed in as "Casey Cook"
    Given my second device is signed in to the same account with the shopping list open
    When I open my shopping list
    And I add "oat milk" to the shopping list
    Then my second device shows "oat milk" on the shopping list without a reload

  Scenario: An amount changed on one device shows on the other device without a reload
    Given I am a new visitor to Kung Food
    When I continue with Google as "Casey Cook"
    Then I am signed in as "Casey Cook"
    Given my second device is signed in to the same account with the shopping list open
    When I open my shopping list
    And I add "rice" to the shopping list
    And I change the amount of "rice" on the shopping list to "500 g"
    Then my second device shows "500 g" of "rice" on the shopping list without a reload
