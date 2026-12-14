Feature: Signing in with Google
  A person may reach their household with a Google account, and may link one to the account they already have.

  Scenario: A new visitor continues with Google and lands on their household's home screen
    Given I am a new visitor to Kung Food
    When I continue with Google as "Alex Baker"
    Then I am signed in as "Alex Baker"
    And I am on my household's home screen

  Scenario: A person with a passkey account links Google and then signs in with it
    Given "Casey Cook" has created an account and is signed in
    When I link my Google account
    Then my account shows Google as linked
    When I sign out
    And I continue with Google
    Then I am signed in as "Casey Cook"
    And I am on my household's home screen

  Scenario: A person with a passkey removes the Google account they linked
    Given "Casey Cook" has created an account and is signed in
    When I link my Google account
    And I remove Google from my account
    Then my account offers to link Google again
