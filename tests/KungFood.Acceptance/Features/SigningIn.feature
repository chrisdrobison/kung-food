Feature: Signing in with a passkey
  A person reaches their household with a passkey saved on their device, never a password.

  Scenario: A new person creates an account and lands on their household's home screen
    Given I am a new visitor to Kung Food
    When I create an account named "Casey Cook" with a passkey
    Then I am signed in as "Casey Cook"
    And I am on my household's home screen

  Scenario: A signed-in person signs out and signs back in
    Given "Casey Cook" has created an account and is signed in
    When I sign out
    Then I am asked to sign in
    When I sign in with my passkey
    Then I am signed in as "Casey Cook"
    And I am on my household's home screen
