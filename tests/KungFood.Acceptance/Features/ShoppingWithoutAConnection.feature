Feature: Shopping without a connection
  Ticks and items added in the shop with no signal show at once, wait on the device, survive the app being opened again and are sent when the connection returns.

  Scenario: Changes made offline are kept, then sent, and the other device follows
    Given I am a new visitor to Kung Food
    When I continue with Google as "Casey Cook"
    Then I am signed in as "Casey Cook"
    Given my second device is signed in to the same account with the shopping list open
    When I open my shopping list
    And I add "oat milk" to the shopping list
    Then my second device shows "oat milk" on the shopping list without a reload
    When my connection is lost
    And I tick off "oat-milk" on the shopping list without a connection
    And I add "limes" to the shopping list without a connection
    Then the shopping list says 2 changes are waiting
    When I reopen the app with the server out of reach
    Then "oat-milk" is ticked off on the shopping list
    And the shopping list shows "limes"
    And the shopping list says 2 changes are waiting
    When the server can be reached again
    Then no changes are waiting on the shopping list
    And my second device shows "Lime" on the shopping list without a reload
    And my second device shows "oat-milk" ticked off on the shopping list
