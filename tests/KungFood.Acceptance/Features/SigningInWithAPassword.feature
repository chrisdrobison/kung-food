Feature: Signing in with a password
  A person may reach their household with an email and a password instead of a passkey or Google.

  Scenario: A new person creates an account with a password, signs out and signs back in
    Given I am a new visitor to Kung Food
    When I create an account named "Casey Cook" with a password
    Then I am signed in as "Casey Cook"
    When I sign out
    And I sign in with my email and password
    Then I am signed in as "Casey Cook"
    And I am on my household's home screen
