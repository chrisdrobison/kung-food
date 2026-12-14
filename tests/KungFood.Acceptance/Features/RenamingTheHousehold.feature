Feature: Renaming the household
  An owner renames the household on their account page, and the household's other members see the new name.

  Scenario: An owner renames the household and another member sees the new name
    Given I am a new visitor to Kung Food
    When I continue with Google as "Casey Cook"
    Then I am signed in as "Casey Cook"
    Given "Alex Rivera" has joined my household on a second device
    When I open my account
    And I rename my household to "The Rivera-Cooks"
    Then my account shows the household as "The Rivera-Cooks"
    When "Alex Rivera" opens their account on the second device
    Then "Alex Rivera" on the second device is in the household "The Rivera-Cooks"
