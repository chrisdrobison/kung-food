Feature: Resetting a forgotten password
  A person who has forgotten their password asks for a link by email and chooses a new one with it.

  Scenario: A person forgets their password, follows the link in the email and signs in with a new one
    Given I am a new visitor to Kung Food
    When I create an account named "Casey Cook" with a password
    And I sign out
    And I ask for a link to reset my password
    Then I am told to check my email
    When I open the link in the email
    And I choose a new password
    Then I am told my password changed
    When I sign in with my new password
    Then I am signed in as "Casey Cook"
